using System;
using System.Threading;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using PadPeek.Core;

namespace PadPeek.Services;

public enum XboxBridgeStatus { Off, Active, DriverMissing, Failed }

/// <summary>
/// "Xbox mode": mirrors one pad onto a virtual Xbox 360 controller through the ViGEmBus driver,
/// so games that only speak XInput see it, and forwards the game's rumble back to the pad.
/// The home (Mi) button is not forwarded: it keeps opening PadPeek's popup.
/// </summary>
public sealed class XboxBridge : IDisposable
{
    private static readonly object ClientLock = new();
    private static ViGEmClient? _client;

    // After this long without a rumble update the motors are stopped, so a game that
    // crashes or loses focus mid-rumble can't leave the pad buzzing.
    private static readonly TimeSpan RumbleTimeout = TimeSpan.FromSeconds(3);

    private readonly Controller _pad;
    private readonly IXbox360Controller _target;
    private readonly Thread _rumbleThread;
    private readonly AutoResetEvent _rumbleSignal = new(false);
    private volatile bool _disposed;
    private int _rumble; // small motor in byte 0, large motor in byte 1
    private ControllerState? _last;
    private int _slot = -1;

    private XboxBridge(Controller pad, IXbox360Controller target)
    {
        _pad = pad;
        _target = target;
        _rumbleThread = new Thread(RumbleLoop) { IsBackground = true, Name = "Xbox rumble " + pad.ModelName };
    }

    /// <summary>
    /// Plugs in a virtual Xbox 360 controller fed by <paramref name="pad"/>.
    /// Returns null with <paramref name="status"/> set when ViGEmBus is missing or refuses.
    /// </summary>
    public static XboxBridge? Start(Controller pad, out XboxBridgeStatus status, out string? error)
    {
        error = null;
        try
        {
            ViGEmClient client;
            lock (ClientLock) client = _client ??= new ViGEmClient();

            var target = client.CreateXbox360Controller();
            target.AutoSubmitReport = false;
            var bridge = new XboxBridge(pad, target);
            target.FeedbackReceived += bridge.OnFeedback;
            // Keep PadPeek from listing its own virtual pad as a real Xbox controller.
            VirtualPads.BeginPending();
            try
            {
                target.Connect();
                bridge.RegisterSlot();
            }
            finally
            {
                VirtualPads.EndPending();
            }
            bridge._rumbleThread.Start();
            pad.Forwarder = bridge.Forward;
            bridge.Forward(pad.State);
            status = XboxBridgeStatus.Active;
            return bridge;
        }
        catch (VigemBusNotFoundException)
        {
            status = XboxBridgeStatus.DriverMissing;
        }
        catch (Exception ex)
        {
            status = XboxBridgeStatus.Failed;
            error = ex.Message;
            // A version mismatch or a bus that went away: start over with a fresh client next time.
            lock (ClientLock)
            {
                try { _client?.Dispose(); } catch { /* ignore */ }
                _client = null;
            }
        }
        return null;
    }

    /// <summary>Waits (briefly) for the XInput slot the virtual pad got and marks it as ours.</summary>
    private void RegisterSlot()
    {
        for (int i = 0; i < 20 && _slot < 0; i++)
        {
            try
            {
                _slot = _target.UserIndex;
            }
            catch
            {
                Thread.Sleep(50); // not reported by the bus yet
            }
        }
        if (_slot >= 0) VirtualPads.Add(_slot);
    }

    /// <summary>True when the ViGEmBus driver answers (used to refresh the UI without plugging anything in).</summary>
    public static bool DriverPresent()
    {
        lock (ClientLock)
        {
            if (_client is not null) return true;
            try
            {
                _client = new ViGEmClient();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    // ------------------------------------------------------------ input

    /// <summary>Called on the pad's reader thread for every report.</summary>
    private void Forward(ControllerState s)
    {
        if (_disposed) return;
        var p = _last;
        if (p is not null && p.Buttons == s.Buttons && p.LX == s.LX && p.LY == s.LY && p.RX == s.RX
            && p.RY == s.RY && p.L2 == s.L2 && p.R2 == s.R2)
            return;
        _last = s;

        try
        {
            ushort b = 0;
            void Map(Buttons from, Xbox360Button to)
            {
                if (s.IsPressed(from)) b |= to.Value;
            }
            Map(Buttons.DpadUp, Xbox360Button.Up);
            Map(Buttons.DpadDown, Xbox360Button.Down);
            Map(Buttons.DpadLeft, Xbox360Button.Left);
            Map(Buttons.DpadRight, Xbox360Button.Right);
            Map(Buttons.Cross, Xbox360Button.A);
            Map(Buttons.Circle, Xbox360Button.B);
            Map(Buttons.Square, Xbox360Button.X);
            Map(Buttons.Triangle, Xbox360Button.Y);
            Map(Buttons.L1, Xbox360Button.LeftShoulder);
            Map(Buttons.R1, Xbox360Button.RightShoulder);
            Map(Buttons.Create, Xbox360Button.Back);
            Map(Buttons.Options, Xbox360Button.Start);
            Map(Buttons.L3, Xbox360Button.LeftThumb);
            Map(Buttons.R3, Xbox360Button.RightThumb);
            // Buttons.PS (Mi) deliberately left out.

            _target.SetButtonsFull(b);
            _target.SetAxisValue(Xbox360Axis.LeftThumbX, Axis(s.LX));
            _target.SetAxisValue(Xbox360Axis.LeftThumbY, Axis((byte)(255 - s.LY)));
            _target.SetAxisValue(Xbox360Axis.RightThumbX, Axis(s.RX));
            _target.SetAxisValue(Xbox360Axis.RightThumbY, Axis((byte)(255 - s.RY)));
            _target.SetSliderValue(Xbox360Slider.LeftTrigger, s.L2);
            _target.SetSliderValue(Xbox360Slider.RightTrigger, s.R2);
            _target.SubmitReport();
        }
        catch
        {
            // the bus went away (driver uninstalled, sleep): the next report tries again
        }
    }

    /// <summary>0..255 (centre 128) to the full XInput range: 0 → -32768, 255 → 32767.</summary>
    private static short Axis(byte v) => (short)(short.MinValue + v * 257);

    // ------------------------------------------------------------ rumble

    private void OnFeedback(object sender, Xbox360FeedbackReceivedEventArgs e)
    {
        Interlocked.Exchange(ref _rumble, e.SmallMotor | (e.LargeMotor << 8));
        _rumbleSignal.Set();
    }

    private void RumbleLoop()
    {
        int sent = 0;
        var lastUpdate = DateTime.UtcNow;
        while (!_disposed)
        {
            bool signalled = _rumbleSignal.WaitOne(500);
            if (_disposed) break;
            int want = Volatile.Read(ref _rumble);
            if (signalled) lastUpdate = DateTime.UtcNow;
            else if (want != 0 && DateTime.UtcNow - lastUpdate > RumbleTimeout)
            {
                Interlocked.CompareExchange(ref _rumble, 0, want);
                want = 0;
            }
            if (want == sent) continue;
            if (_pad.SetRumble((byte)(want & 0xFF), (byte)(want >> 8))) sent = want;
        }
        if (sent != 0) _pad.SetRumble(0, 0);
    }

    // ------------------------------------------------------------ teardown

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_pad.Forwarder == Forward) _pad.Forwarder = null;
        _rumbleSignal.Set();
        try { _target.FeedbackReceived -= OnFeedback; } catch { /* ignore */ }
        try { _target.Disconnect(); } catch { /* already gone */ }
        if (_slot >= 0) VirtualPads.Remove(_slot);
        _rumbleThread.Join(1500);
    }
}
