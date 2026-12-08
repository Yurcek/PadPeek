using System;
using System.Threading;

namespace PadPeek.Core;

public enum NvState { Unknown, Locked, Unlocked, PendingReboot }

public sealed class CalibrationException : Exception
{
    public CalibrationException(string message) : base(message) { }
}

/// <summary>
/// Stick centre/range calibration through the pads' undocumented factory commands.
/// Protocol as reverse-engineered by the dualshock-tools project (MIT, github.com/dualshock-tools).
///
/// While the pad's non-volatile storage (NVS) is locked, which is its normal state, a calibration only lives in RAM
/// and is gone at the next power-off. Unlocking and re-locking NVS commits it to flash: that is the permanent save.
/// Every step checks the pad's acknowledgement and stops at the first unexpected answer.
/// USB only; DualSense Edge excluded (it needs a different flow and a reboot).
/// </summary>
public sealed class StickCalibrator
{
    private readonly Controller _c;
    private readonly bool _ds4;

    public StickCalibrator(Controller controller)
    {
        _c = controller;
        _ds4 = controller.Kind == ControllerKind.DualShock4;
    }

    /// <summary>Why this pad can't be calibrated, or null when it can.</summary>
    public static string? Unsupported(Controller c) => c.Kind switch
    {
        ControllerKind.DualSenseEdge => "Il DualSense Edge usa una procedura diversa e non è supportato.",
        _ when c.Connection != ConnectionType.Usb =>
            "La calibrazione funziona solo via cavo USB: collega il controller con un cavo.",
        _ => null,
    };

    /// <summary>Best-effort check against clones, which don't implement the factory commands properly.</summary>
    public bool LooksGenuine() => _ds4
        ? _c.GetFeatureReport(0x81, 1000) is not null   // genuine DS4s answer at once, clones time out
        : _c.FirmwareVersion is not null;                // DualSense firmware info (report 0x20) was readable

    public NvState QueryNv()
    {
        if (_ds4)
        {
            if (!_c.SendFeatureReport(0x08, new byte[] { 0xFF, 0x00, 12 })) return NvState.Unknown;
            var r = _c.GetFeatureReport(0x11);
            return r is null || r.Length < 2 ? NvState.Unknown : r[1] switch
            {
                1 => NvState.Locked,
                0 => NvState.Unlocked,
                _ => NvState.Unknown,
            };
        }

        if (!_c.SendFeatureReport(0x80, new byte[] { 3, 3 })) return NvState.Unknown;
        var d = _c.GetFeatureReport(0x81);
        if (d is null || d.Length < 5) return NvState.Unknown;
        return BigEndian(d, 1) switch
        {
            0x03030201 => NvState.Locked,
            0x03030200 => NvState.Unlocked,
            0x15010100 => NvState.PendingReboot,
            _ => NvState.Unknown,
        };
    }

    /// <summary>Makes sure calibrations stay temporary (NVS locked), as at power-on.</summary>
    public void EnsureTemporaryMode()
    {
        if (QueryNv() == NvState.Unlocked) Lock();
    }

    // ------------------------------------------------------------ calibration

    /// <summary>Centre calibration: the sticks must be released for the whole call (~2 s).</summary>
    public void CalibrateCenter(Action<int>? progress = null)
    {
        progress?.Invoke(5);
        Step(new byte[] { 1, 1, 1 }, 0x91010101, 0x920101FF, 0x83010101, "inizio calibrazione centro");
        const int samples = 5;
        for (int i = 0; i < samples; i++)
        {
            Thread.Sleep(100);
            Step(new byte[] { 3, 1, 1 }, 0x91010101, 0x920101FF, 0x83010101, "campionamento centro");
            progress?.Invoke(10 + 80 * (i + 1) / samples);
        }
        Step(new byte[] { 2, 1, 1 }, 0x91010102, 0x92010101, 0x83010102, "fine calibrazione centro");
        progress?.Invoke(100);
    }

    /// <summary>Starts range calibration: the user then rotates both sticks along the edge.</summary>
    public void BeginRange() =>
        Step(new byte[] { 1, 1, 2 }, 0x91010201, 0x920102FF, 0x83010201, "inizio calibrazione corsa");

    /// <summary>Ends range calibration and applies it (temporarily while NVS is locked).</summary>
    public void EndRange() =>
        Step(new byte[] { 2, 1, 2 }, 0x91010202, 0x92010201, 0x83010202, "fine calibrazione corsa");

    // ------------------------------------------------------------ storage

    /// <summary>Commits the current (temporary) calibration to the pad's flash.</summary>
    public void SaveToFlash()
    {
        Unlock();
        Lock();
        var nv = QueryNv();
        if (nv is not (NvState.Locked or NvState.PendingReboot))
            throw new CalibrationException("Il controller non ha confermato il salvataggio (stato memoria: " + nv + ").");
    }

    /// <summary>Reboots the pad: drops a temporary calibration. It disconnects and reconnects on its own.</summary>
    public void Reboot()
    {
        if (_ds4) _c.SendFeatureReport(0xA0, new byte[] { 4, 1, 0 });
        else _c.SendFeatureReport(0x80, new byte[] { 1, 1 });
    }

    private void Lock()
    {
        bool ok = _ds4
            ? _c.SendFeatureReport(0xA0, new byte[] { 10, 1, 0 })
            : _c.SendFeatureReport(0x80, new byte[] { 3, 1 }) && _c.GetFeatureReport(0x81) is not null;
        if (!ok) throw new CalibrationException("Il controller non ha accettato il blocco della memoria.");
    }

    private void Unlock()
    {
        bool ok = _ds4
            ? _c.SendFeatureReport(0xA0, new byte[] { 10, 2, 0x3E, 0x71, 0x7F, 0x89 })
            : _c.SendFeatureReport(0x80, new byte[] { 3, 2, 101, 50, 64, 12 }) && _c.GetFeatureReport(0x81) is not null;
        if (!ok) throw new CalibrationException("Il controller non ha accettato lo sblocco della memoria.");
    }

    // ------------------------------------------------------------ plumbing

    private void Step(byte[] cmd, uint ds4Status1, uint ds4Status2, uint ds5Status, string what)
    {
        if (_ds4)
        {
            if (!_c.SendFeatureReport(0x90, cmd)) throw Fail(what, "comando non inviato");
            Thread.Sleep(200);
            uint a = Read32(0x91), b = Read32(0x92);
            if (a != ds4Status1 || b != ds4Status2) throw Fail(what, $"risposta {a:X8} {b:X8}");
        }
        else
        {
            if (!_c.SendFeatureReport(0x82, cmd)) throw Fail(what, "comando non inviato");
            Thread.Sleep(50);
            uint a = Read32(0x83);
            if (a != ds5Status) throw Fail(what, $"risposta {a:X8}");
        }
    }

    private uint Read32(byte id)
    {
        var r = _c.GetFeatureReport(id);
        return r is null || r.Length < 4 ? 0 : BigEndian(r, 0);
    }

    private static uint BigEndian(byte[] b, int o) => (uint)(b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]);

    private static CalibrationException Fail(string what, string detail) =>
        new($"Il controller non ha confermato il passo \"{what}\" ({detail}). Procedura interrotta.");
}
