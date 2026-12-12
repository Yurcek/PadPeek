using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HidSharp;

namespace PadPeek.Core;

/// <summary>Watches the HID device list and keeps one <see cref="Controller"/> per supported pad.</summary>
public sealed class ControllerManager : IDisposable
{
    private readonly Dictionary<string, Controller> _controllers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _failed = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();
    private readonly Func<bool> _extendedBluetooth;
    private Timer? _pollTimer;
    private int _refreshing;

    public ControllerManager(Func<bool> extendedBluetooth) => _extendedBluetooth = extendedBluetooth;

    /// <summary>Raised on a worker thread.</summary>
    public event Action<Controller>? ControllerAdded;

    /// <summary>Raised on a worker thread.</summary>
    public event Action<Controller>? ControllerRemoved;

    /// <summary>Pads that have delivered at least one report.</summary>
    public IReadOnlyList<Controller> Controllers
    {
        get { lock (_lock) return _controllers.Values.Where(c => c.IsReady).ToList(); }
    }

    public void Start()
    {
        DeviceList.Local.Changed += (_, _) => Refresh();
        // Fallback: some BT stacks are slow to fire change notifications.
        // It also picks up a paired pad that powers back on, since its node never went away.
        _pollTimer = new Timer(_ => Refresh(), null, 0, 2000);
    }

    public void Refresh()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            var present = DeviceList.Local.GetHidDevices()
                .Where(d => DeviceIds.KindFromIds(d.VendorID, d.ProductID) is not null)
                .ToList();
            var xinput = ScanXInput();
            var presentPaths = new HashSet<string>(present.Select(d => d.DevicePath), StringComparer.OrdinalIgnoreCase);
            foreach (var x in xinput) presentPaths.Add("xinput:" + x.Slot);

            List<Controller> removed;
            lock (_lock)
            {
                removed = _controllers.Where(kv => !presentPaths.Contains(kv.Key)).Select(kv => kv.Value).ToList();
                foreach (var c in removed) _controllers.Remove(c.DevicePath);
                foreach (var p in _failed.Keys.Where(p => !presentPaths.Contains(p) || _failed[p] < DateTime.UtcNow).ToList())
                    _failed.Remove(p);
            }
            foreach (var c in removed) Remove(c);

            foreach (var dev in present)
            {
                lock (_lock)
                {
                    if (_controllers.ContainsKey(dev.DevicePath) || _failed.ContainsKey(dev.DevicePath)) continue;
                }

                var kind = DeviceIds.KindFromIds(dev.VendorID, dev.ProductID)!.Value;
                Open(new Controller(dev, kind, _extendedBluetooth()));
            }

            // Xbox controllers come through XInput, not HID.
            if (!VirtualPads.Pending)
            {
                foreach (var x in xinput)
                {
                    string key = "xinput:" + x.Slot;
                    lock (_lock)
                    {
                        if (_controllers.ContainsKey(key) || _failed.ContainsKey(key)) continue;
                    }
                    Open(new Controller(x.Slot, x.Caps.VendorId, x.Caps.ProductId, (x.Caps.Flags & XInput.CapsWireless) != 0));
                }
            }
        }
        catch
        {
            // enumeration hiccup: try again on the next tick
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
        }
    }

    private void Open(Controller c)
    {
        c.Lost += OnLost;
        c.Ready += OnReady;
        lock (_lock) _controllers[c.DevicePath] = c;
        try
        {
            c.Start();
        }
        catch (Exception ex)
        {
            lock (_lock)
            {
                _controllers.Remove(c.DevicePath);
                // A paired-but-off pad just needs a quick re-check; real open errors back off longer.
                _failed[c.DevicePath] = DateTime.UtcNow.AddSeconds(ex is LinkDownException ? 2 : 10);
            }
            c.Lost -= OnLost;
            c.Ready -= OnReady;
            c.Dispose();
        }
    }

    private const ushort ValveVendorId = 0x28DE;

    /// <summary>Connected XInput slots, minus PadPeek's own virtual pads and Steam Input's.</summary>
    private static List<(int Slot, XInput.CapabilitiesEx Caps)> ScanXInput()
    {
        var list = new List<(int, XInput.CapabilitiesEx)>();
        for (int slot = 0; slot < XInput.SlotCount; slot++)
        {
            if (VirtualPads.Contains(slot)) continue;
            if (!XInput.TryGetCapabilities(slot, out var caps)) continue;
            // Steam Input exposes PlayStation pads as virtual Xbox pads: PadPeek already reads the real one.
            if (caps.VendorId == ValveVendorId) continue;
            list.Add((slot, caps));
        }
        return list;
    }

    private void OnReady(Controller c) => ControllerAdded?.Invoke(c);

    private void OnLost(Controller c)
    {
        bool had;
        lock (_lock)
        {
            had = _controllers.Remove(c.DevicePath);
            // A stale BT node can open fine and then fail at once: back off briefly before retrying.
            _failed[c.DevicePath] = DateTime.UtcNow.AddSeconds(2);
        }
        if (had) Remove(c);
    }

    private void Remove(Controller c)
    {
        c.Lost -= OnLost;
        c.Ready -= OnReady;
        c.Dispose();
        if (c.IsReady) ControllerRemoved?.Invoke(c);
    }

    /// <summary>Drops and re-opens every pad (e.g. after toggling extended BT mode).</summary>
    public void Reconnect()
    {
        List<Controller> all;
        lock (_lock)
        {
            all = _controllers.Values.ToList();
            _controllers.Clear();
            _failed.Clear();
        }
        foreach (var c in all) Remove(c);
        Refresh();
    }

    public void Dispose()
    {
        _pollTimer?.Dispose();
        lock (_lock)
        {
            foreach (var c in _controllers.Values) c.Dispose();
            _controllers.Clear();
        }
    }
}
