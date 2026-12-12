using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using HidSharp;

namespace PadPeek.Core;

/// <summary>One connected pad: owns the HID stream, the reader thread and output reports.</summary>
public sealed class Controller : IDisposable
{
    private const string BtHidServiceGuid = "00001124-0000-1000-8000-00805f9b34fb";

    private readonly HidDevice _device;
    private readonly bool _requestExtended;
    private readonly object _writeLock = new();
    private readonly long[] _pressCounts = new long[ControllerState.ButtonBitCount];
    private HidStream? _stream;
    private Thread? _thread;
    private volatile bool _disposed;
    private volatile ControllerState _state = ControllerState.Empty;
    private byte _btSeq;
    private bool _lightbarReleased;

    // activity tracking (reader thread only)
    private ControllerState _activityRef = ControllerState.Empty;
    private long _lastActivityTicks = DateTime.UtcNow.Ticks;

    public Controller(HidDevice device, ControllerKind kind, bool requestExtendedBluetooth)
    {
        _device = device;
        Kind = kind;
        _requestExtended = requestExtendedBluetooth;
        DevicePath = device.DevicePath;
        Connection = DevicePath.Contains(BtHidServiceGuid, StringComparison.OrdinalIgnoreCase)
                     || SafeMaxInput(device) > 64
            ? ConnectionType.Bluetooth
            : ConnectionType.Usb;
    }

    /// <summary>An Xbox controller read through XInput slot <paramref name="slot"/> (0..3) instead of HID.</summary>
    public Controller(int slot, ushort vendorId, ushort productId, bool wireless)
    {
        _device = null!; // never touched: every HID path is skipped for XInput pads
        _xinputSlot = slot;
        Kind = ControllerKind.Xbox;
        DevicePath = "xinput:" + slot;
        Connection = wireless ? ConnectionType.Wireless : ConnectionType.Usb;
        _idOverride = $"xbox-{vendorId:x4}{productId:x4}";
        _modelName = DeviceIds.XboxModelName(productId);
    }

    private readonly int _xinputSlot = -1;
    private readonly string? _idOverride;
    private readonly string? _modelName;

    public bool IsXInput => _xinputSlot >= 0;

    public string DevicePath { get; }
    public ControllerKind Kind { get; }
    public ConnectionType Connection { get; }
    public string? Mac { get; private set; }
    public string? FirmwareVersion { get; private set; }
    public string? HardwareVersion { get; private set; }
    public DateTime ConnectedAt { get; } = DateTime.Now;
    public double ReportRate { get; private set; }
    public ControllerState State => _state;
    public DateTime LastActivityUtc => new(Interlocked.Read(ref _lastActivityTicks), DateTimeKind.Utc);

    /// <summary>Stable id used for profiles/stats: MAC if known, else a hash of the path.</summary>
    /// <remarks>XInput exposes no serial number, so Xbox pads are told apart by model only.</remarks>
    public string Id => _idOverride ?? Mac ?? "path-" + (uint)DevicePath.GetHashCode();

    public string ModelName => _modelName ?? DeviceIds.DisplayName(Kind);
    public bool IsSony => DeviceIds.IsSony(Kind);
    public bool SupportsLightbar => IsSony;
    public bool SupportsPlayerLeds => Kind is ControllerKind.DualSense or ControllerKind.DualSenseEdge;
    public bool SupportsRumble => Kind == ControllerKind.XiaomiGamepad;

    /// <summary>Optional hook called on the reader thread for every parsed report (Xbox mode).</summary>
    public volatile Action<ControllerState>? Forwarder;

    /// <summary>Raised on the reader thread when PS goes down (true) or up (false).</summary>
    public event Action<Controller, bool>? PsButtonChanged;

    /// <summary>Raised on the reader thread when the device goes away.</summary>
    public event Action<Controller>? Lost;

    /// <summary>Raised once, on the reader thread, when the first valid report arrives.</summary>
    public event Action<Controller>? Ready;

    public bool IsReady { get; private set; }

    /// <summary>Optional hook called on the reader thread for every parsed report (stick analysis).</summary>
    public volatile Action<ControllerState>? Sampler;

    public void Start()
    {
        if (IsXInput)
        {
            _thread = new Thread(XInputLoop) { IsBackground = true, Name = "XInput " + _xinputSlot };
            _thread.Start();
            return;
        }

        if (!_device.TryOpen(out var stream))
            throw new IOException("Could not open the HID device.");
        _stream = stream;
        // A powered-off BT pad leaves its HID node in place and reads just block, so read
        // with a timeout and check the link whenever the pad goes quiet.
        _stream.ReadTimeout = 1000;
        _stream.WriteTimeout = 1000;

        Mac = ReadMac();
        if (LinkIsDown())
        {
            try { _stream.Dispose(); } catch { /* ignore */ }
            _stream = null;
            throw new LinkDownException();
        }
        // Only Sony pads get feature reads: on the Xiaomi pad some feature reports
        // stop input or rewrite its calibration, so it's never sent any of them here.
        if (!IsSony)
        {
            StartReader();
            // The Xiaomi pad sends nothing until a control moves, so don't wait for a report to show it:
            // the radio already confirmed the link (a powered-off pad threw LinkDownException above).
            if (Mac is not null) MarkReady(ControllerState.Empty);
            return;
        }

        ReadFirmware();

        if (Connection == ConnectionType.Bluetooth && _requestExtended)
        {
            // Reading the calibration feature report switches the pad from the
            // 10-byte "simple" report to the full one (battery, touch, motion).
            TryGetFeature(0x05);
            if (Kind == ControllerKind.DualShock4) TryGetFeature(0x02);
        }

        StartReader();
    }

    private void StartReader()
    {
        _thread = new Thread(ReadLoop) { IsBackground = true, Name = "HID " + ModelName };
        _thread.Start();
    }

    /// <summary>Takes and resets the press counters accumulated since the last call.</summary>
    public long[] DrainPressCounts()
    {
        var result = new long[_pressCounts.Length];
        for (int i = 0; i < result.Length; i++) result[i] = Interlocked.Exchange(ref _pressCounts[i], 0);
        return result;
    }

    private void ReadLoop()
    {
        var stream = _stream!;
        var buf = new byte[Math.Max(SafeMaxInput(_device), 64)];
        bool bt = Connection == ConnectionType.Bluetooth;
        var sw = Stopwatch.StartNew();
        int reportsThisWindow = 0;
        Buttons prev = Buttons.None;
        var silence = Stopwatch.StartNew();

        while (!_disposed)
        {
            int n;
            try
            {
                n = stream.Read(buf, 0, buf.Length);
            }
            catch (TimeoutException)
            {
                n = 0;
            }
            catch (Exception)
            {
                break; // unplugged / powered off / disposed
            }
            if (n <= 0)
            {
                // No input for a while: on Bluetooth the pad may be gone without the node
                // disappearing. (In simple BT mode pads only report on change, so ask the radio.)
                if (silence.ElapsedMilliseconds >= 1500 && LinkIsDown(silence.ElapsedMilliseconds)) break;
                continue;
            }
            silence.Restart();

            reportsThisWindow++;
            if (sw.ElapsedMilliseconds >= 1000)
            {
                ReportRate = reportsThisWindow * 1000.0 / sw.ElapsedMilliseconds;
                reportsThisWindow = 0;
                sw.Restart();
            }

            var s = ReportParser.Parse(buf, n, Kind, bt);
            if (s is null) continue;
            if (!IsReady) prev = s.Buttons; // don't count buttons held while connecting
            Deliver(s, ref prev);
            MarkReady(s);
        }

        if (!_disposed) Lost?.Invoke(this);
    }

    /// <summary>Publishes a new state: hooks, press counters, home-button edges, activity.</summary>
    private void Deliver(ControllerState s, ref Buttons prev)
    {
        _state = s;
        Forwarder?.Invoke(s);
        Sampler?.Invoke(s);

        Buttons cur = s.Buttons;
        Buttons down = cur & ~prev;
        if (down != Buttons.None)
        {
            uint bits = (uint)down;
            for (int i = 0; i < ControllerState.ButtonBitCount; i++)
                if ((bits & (1u << i)) != 0) Interlocked.Increment(ref _pressCounts[i]);
        }
        if (((cur ^ prev) & Buttons.PS) != 0)
            PsButtonChanged?.Invoke(this, (cur & Buttons.PS) != 0);
        prev = cur;

        TrackActivity(s);
    }

    /// <summary>Polls an XInput slot (~120 Hz) and its battery (every 10 s) until the pad goes away.</summary>
    private void XInputLoop()
    {
        uint lastPacket = uint.MaxValue;
        Buttons prev = Buttons.None;
        XInput.BatteryInformation? battery = null;
        var batteryAge = Stopwatch.StartNew();
        bool batteryDue = true;
        var connected = Stopwatch.StartNew();
        var sw = Stopwatch.StartNew();
        int packets = 0;

        while (!_disposed)
        {
            if (VirtualPads.Contains(_xinputSlot) || !XInput.TryGetState(_xinputSlot, out var x)) break;

            if (batteryDue || batteryAge.ElapsedMilliseconds >= 10_000)
            {
                var b = XInput.GetBattery(_xinputSlot);
                if (!Nullable.Equals(b, battery)) lastPacket = uint.MaxValue; // republish with the new battery
                battery = b;
                batteryAge.Restart();
                batteryDue = false;
            }

            if (x.PacketNumber != lastPacket)
            {
                if (lastPacket != uint.MaxValue) packets++;
                lastPacket = x.PacketNumber;
                var s = FromXInput(x.Gamepad, battery);
                if (!IsReady) prev = s.Buttons;
                Deliver(s, ref prev);
            }

            if (sw.ElapsedMilliseconds >= 1000)
            {
                ReportRate = packets * 1000.0 / sw.ElapsedMilliseconds;
                packets = 0;
                sw.Restart();
            }

            // Wait a moment before showing it: Xbox mode's own virtual pad also lands in an XInput
            // slot, and it is recognised (and skipped) only once ViGEm reports its slot number.
            if (!IsReady && connected.ElapsedMilliseconds >= 1500) MarkReady(_state);

            Thread.Sleep(8);
        }

        if (!_disposed) Lost?.Invoke(this);
    }

    private static ControllerState FromXInput(XInput.Gamepad g, XInput.BatteryInformation? battery)
    {
        static byte Axis(short v) => (byte)((v + 32768) >> 8);
        ushort w = g.Buttons;
        Buttons b = Buttons.None;
        void Map(ushort bit, Buttons to)
        {
            if ((w & bit) != 0) b |= to;
        }
        Map(XInput.DpadUp, Buttons.DpadUp);
        Map(XInput.DpadDown, Buttons.DpadDown);
        Map(XInput.DpadLeft, Buttons.DpadLeft);
        Map(XInput.DpadRight, Buttons.DpadRight);
        Map(XInput.A, Buttons.Cross);
        Map(XInput.B, Buttons.Circle);
        Map(XInput.X, Buttons.Square);
        Map(XInput.Y, Buttons.Triangle);
        Map(XInput.LeftShoulder, Buttons.L1);
        Map(XInput.RightShoulder, Buttons.R1);
        Map(XInput.Back, Buttons.Create);
        Map(XInput.Start, Buttons.Options);
        Map(XInput.LeftThumb, Buttons.L3);
        Map(XInput.RightThumb, Buttons.R3);
        Map(XInput.Guide, Buttons.PS);
        const byte triggerThreshold = 30; // XINPUT_GAMEPAD_TRIGGER_THRESHOLD
        if (g.LeftTrigger > triggerThreshold) b |= Buttons.L2;
        if (g.RightTrigger > triggerThreshold) b |= Buttons.R2;

        // XInput only reports four battery levels: show a value inside each band.
        int? pct = null;
        var status = BatteryStatus.Unknown;
        bool cable = false, disposable = false;
        if (battery is { } bi)
        {
            switch (bi.Type)
            {
                case XInput.BatteryWired:
                    cable = true;
                    break;
                case XInput.BatteryAlkaline:
                case XInput.BatteryNimh:
                    pct = bi.Level switch
                    {
                        XInput.LevelEmpty => 5,
                        XInput.LevelLow => 25,
                        XInput.LevelMedium => 60,
                        _ => 100,
                    };
                    status = BatteryStatus.Discharging;
                    disposable = bi.Type == XInput.BatteryAlkaline;
                    break;
            }
        }

        return new ControllerState
        {
            LX = Axis(g.ThumbLX), LY = (byte)(255 - Axis(g.ThumbLY)),
            RX = Axis(g.ThumbRX), RY = (byte)(255 - Axis(g.ThumbRY)),
            L2 = g.LeftTrigger, R2 = g.RightTrigger,
            Buttons = b,
            BatteryPercent = pct,
            BatteryStatus = status,
            CablePlugged = cable,
            DisposableBatteries = disposable,
            Extended = true,
        };
    }

    private readonly object _readyLock = new();

    private void MarkReady(ControllerState s)
    {
        lock (_readyLock)
        {
            if (IsReady) return;
            IsReady = true;
        }
        Ready?.Invoke(this);
    }

    /// <summary>True only when we're confident a Bluetooth pad is no longer linked.</summary>
    private bool LinkIsDown(long silentMs = 0)
    {
        if (Connection != ConnectionType.Bluetooth) return false; // USB unplug makes Read throw
        if (Mac is not null && Bluetooth.IsConnected(Mac) is bool up) return !up;
        // No radio answer: in extended mode a Sony pad streams hundreds of reports a second,
        // so a long silence means it's gone. (The Xiaomi pad reports only now and then;
        // when it powers off, reads fail on their own.)
        return IsSony && _requestExtended && silentMs >= 4000;
    }

    private void TrackActivity(ControllerState s)
    {
        var r = _activityRef;
        const int axis = 14, trig = 24;
        if (s.Buttons != r.Buttons
            || Math.Abs(s.LX - r.LX) > axis || Math.Abs(s.LY - r.LY) > axis
            || Math.Abs(s.RX - r.RX) > axis || Math.Abs(s.RY - r.RY) > axis
            || Math.Abs(s.L2 - r.L2) > trig || Math.Abs(s.R2 - r.R2) > trig
            || s.Touch1.Active != r.Touch1.Active)
        {
            _activityRef = s;
            Interlocked.Exchange(ref _lastActivityTicks, DateTime.UtcNow.Ticks);
        }
    }

    // ---------------------------------------------------------------- output

    /// <summary>Sets the lightbar colour (and optionally the DualSense player LEDs).</summary>
    public bool SetLightbar(byte r, byte g, byte b) => SendLeds(r, g, b, null);

    /// <summary>0 = off, 1..4 = player number (DualSense only).</summary>
    public bool SetPlayerLeds(int player) => SendLeds(null, null, null, player);

    private bool SendLeds(byte? r, byte? g, byte? b, int? player)
    {
        if (!IsSony) return false;
        if (player is not null && !SupportsPlayerLeds) return false;
        try
        {
            lock (_writeLock)
            {
                if (Kind == ControllerKind.DualShock4)
                    return r is null || WriteDs4Lightbar(r.Value, g!.Value, b!.Value);

                if (r is not null && !_lightbarReleased)
                {
                    // Release the firmware's default lightbar animation once.
                    WriteDualSense(c =>
                    {
                        c[38] = 0x02; // valid_flag2: lightbar setup control
                        c[41] = 0x02; // lightbar_setup: light out
                    });
                    _lightbarReleased = true;
                    Thread.Sleep(20);
                }

                return WriteDualSense(c =>
                {
                    if (r is not null)
                    {
                        c[1] |= 0x04; // valid_flag1: lightbar
                        c[44] = r.Value;
                        c[45] = g!.Value;
                        c[46] = b!.Value;
                    }
                    if (player is not null)
                    {
                        c[1] |= 0x10; // valid_flag1: player indicator
                        c[43] = (byte)(0x20 | player.Value switch
                        {
                            1 => 0x04,
                            2 => 0x0A,
                            3 => 0x15,
                            4 => 0x1B,
                            _ => 0x00,
                        });
                    }
                });
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Builds a DualSense output report; <paramref name="fill"/> edits the 47-byte common block.</summary>
    private bool WriteDualSense(Action<byte[]> fill)
    {
        var common = new byte[47];
        fill(common);

        byte[] report;
        if (Connection == ConnectionType.Bluetooth)
        {
            report = new byte[78];
            report[0] = 0x31;
            report[1] = (byte)(_btSeq << 4);
            _btSeq = (byte)((_btSeq + 1) & 0x0F);
            report[2] = 0x10; // DS_OUTPUT_TAG
            Buffer.BlockCopy(common, 0, report, 3, common.Length);
            Crc32.SealBluetoothOutput(report);
        }
        else
        {
            report = new byte[48];
            report[0] = 0x02;
            Buffer.BlockCopy(common, 0, report, 1, common.Length);
        }
        return Write(report);
    }

    private bool WriteDs4Lightbar(byte r, byte g, byte b)
    {
        byte[] report;
        int o;
        if (Connection == ConnectionType.Bluetooth)
        {
            report = new byte[78];
            report[0] = 0x11;
            report[1] = 0xC0; // HID + CRC32
            o = 3;
        }
        else
        {
            report = new byte[32];
            report[0] = 0x05;
            o = 1;
        }
        report[o + 0] = 0x02; // valid_flag0: LED
        report[o + 5] = r;
        report[o + 6] = g;
        report[o + 7] = b;
        if (Connection == ConnectionType.Bluetooth) Crc32.SealBluetoothOutput(report);
        return Write(report);
    }

    private bool Write(byte[] report)
    {
        var s = _stream;
        if (s is null) return false;
        int max = SafeMaxOutput(_device);
        byte[] buf = report;
        if (max > report.Length)
        {
            buf = new byte[max];
            Buffer.BlockCopy(report, 0, buf, 0, report.Length);
        }
        s.Write(buf, 0, buf.Length);
        return true;
    }

    /// <summary>
    /// Xiaomi gamepad rumble: feature report 0x20 = small (right) motor, large (left) motor.
    /// This is the only report PadPeek ever sends to that pad.
    /// </summary>
    public bool SetRumble(byte small, byte large)
    {
        if (Kind != ControllerKind.XiaomiGamepad) return false;
        lock (_writeLock) return TrySetFeature(0x20, new[] { small, large });
    }

    /// <summary>Turns a Bluetooth pad off by dropping the link.</summary>
    public bool DisconnectBluetooth() =>
        Connection == ConnectionType.Bluetooth && Mac is not null && Bluetooth.Disconnect(Mac);

    // --------------------------------------------------------------- features

    /// <summary>Reads a feature report (byte 0 = id). Null on error or when the pad doesn't answer in time.</summary>
    /// <remarks>Sony pads only: never used on the Xiaomi pad, where feature reports can corrupt its calibration.</remarks>
    public byte[]? GetFeatureReport(byte id, int timeoutMs = 1500) =>
        IsSony ? WithTimeout(() => TryGetFeature(id), timeoutMs) : null;

    /// <summary>Sends a feature report: <paramref name="id"/> followed by <paramref name="payload"/>, zero-padded.</summary>
    /// <remarks>Sony pads only, like <see cref="GetFeatureReport"/>.</remarks>
    public bool SendFeatureReport(byte id, byte[] payload, int timeoutMs = 1500) =>
        IsSony && WithTimeout(() => TrySetFeature(id, payload) ? (object)true : null, timeoutMs) is not null;

    private bool TrySetFeature(byte id, byte[] payload)
    {
        var s = _stream;
        if (s is null) return false;
        try
        {
            int len = _device.GetMaxFeatureReportLength();
            if (len < payload.Length + 1) return false;
            var buf = new byte[len];
            buf[0] = id;
            Buffer.BlockCopy(payload, 0, buf, 1, payload.Length);
            s.SetFeature(buf);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // Clones may never answer some reports; don't let a hung call block the caller forever.
    private static T? WithTimeout<T>(Func<T?> f, int ms) where T : class
    {
        var t = System.Threading.Tasks.Task.Run(f);
        return t.Wait(ms) ? t.Result : null;
    }

    private byte[]? TryGetFeature(byte id)
    {
        var s = _stream;
        if (s is null) return null;
        try
        {
            int len = _device.GetMaxFeatureReportLength();
            if (len <= 1) return null;
            var buf = new byte[len];
            buf[0] = id;
            s.GetFeature(buf);
            return buf;
        }
        catch
        {
            return null;
        }
    }

    private string? ReadMac()
    {
        try
        {
            string sn = _device.GetSerialNumber();
            string hex = new(sn.Where(Uri.IsHexDigit).ToArray());
            if (hex.Length == 12 && hex.Any(c => c != '0')) return FormatMac(hex);
        }
        catch { /* not exposed on this transport */ }

        // USB: pairing-info feature report carries the MAC little-endian at bytes 1..6.
        if (Connection == ConnectionType.Usb && IsSony)
        {
            var f = TryGetFeature(Kind == ControllerKind.DualShock4 ? (byte)0x12 : (byte)0x09);
            if (f is { Length: >= 7 })
            {
                var sb = new StringBuilder(12);
                for (int i = 6; i >= 1; i--) sb.Append(f[i].ToString("X2"));
                string hex = sb.ToString();
                if (hex.Any(c => c != '0')) return FormatMac(hex);
            }
        }
        return null;
    }

    private static string FormatMac(string hex)
    {
        hex = hex.ToUpperInvariant();
        return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2)));
    }

    private void ReadFirmware()
    {
        // On Bluetooth any feature read flips the pad into extended mode, so honour the setting.
        if (Connection == ConnectionType.Bluetooth && !_requestExtended) return;

        if (Kind == ControllerKind.DualShock4)
        {
            var f = TryGetFeature(0xA3);
            if (f is { Length: >= 43 })
            {
                HardwareVersion = "0x" + BitConverter.ToUInt16(f, 35).ToString("X4");
                FirmwareVersion = "0x" + BitConverter.ToUInt16(f, 41).ToString("X4");
            }
        }
        else
        {
            var f = TryGetFeature(0x20);
            if (f is { Length: >= 46 })
            {
                HardwareVersion = "0x" + BitConverter.ToUInt32(f, 24).ToString("X8");
                ushort update = BitConverter.ToUInt16(f, 44);
                FirmwareVersion = $"{update >> 8:X2}.{update & 0xFF:X2}  (0x{BitConverter.ToUInt32(f, 28):X8})";
            }
        }
    }

    private static int SafeMaxInput(HidDevice d)
    {
        try { return d.GetMaxInputReportLength(); } catch { return 64; }
    }

    private static int SafeMaxOutput(HidDevice d)
    {
        try { return d.GetMaxOutputReportLength(); } catch { return 0; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _stream?.Dispose(); } catch { /* already gone */ }
    }
}

/// <summary>The HID node exists but the Bluetooth pad behind it is not connected.</summary>
public sealed class LinkDownException : IOException
{
    public LinkDownException() : base("The Bluetooth controller is not connected.") { }
}
