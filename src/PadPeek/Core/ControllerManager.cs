using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HidSharp;

namespace PadPeek.Core;

/// <summary>Watches the HID device list and keeps one <see cref="Controller"/> per Sony pad.</summary>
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
            var present = DeviceList.Local.GetHidDevices(DeviceIds.SonyVendorId)
                .Where(d => DeviceIds.KindFromProductId(d.ProductID) is not null)
                .ToList();
            var presentPaths = new HashSet<string>(present.Select(d => d.DevicePath), StringComparer.OrdinalIgnoreCase);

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

                var kind = DeviceIds.KindFromProductId(dev.ProductID)!.Value;
                var c = new Controller(dev, kind, _extendedBluetooth());
                c.Lost += OnLost;
                c.Ready += OnReady;
                lock (_lock) _controllers[dev.DevicePath] = c;
                try
                {
                    c.Start();
                }
                catch (Exception ex)
                {
                    lock (_lock)
                    {
                        _controllers.Remove(dev.DevicePath);
                        // A paired-but-off pad just needs a quick re-check; real open errors back off longer.
                        _failed[dev.DevicePath] = DateTime.UtcNow.AddSeconds(ex is LinkDownException ? 2 : 10);
                    }
                    c.Lost -= OnLost;
                    c.Ready -= OnReady;
                    c.Dispose();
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
