using System;

namespace PadPeek.Core;

/// <summary>
/// Decodes DualSense / DualShock 4 (and Xiaomi gamepad) HID input reports.
/// Layouts follow the Linux hid-playstation driver.
///
/// DualSense  USB  0x01 (64 B)  -> common block at offset 1
///            BT   0x31 (78 B)  -> common block at offset 2
///            BT   0x01 (10 B)  -> "simple" mode, no battery
/// DualShock4 USB  0x01 (64 B)  -> common block at offset 1
///            BT   0x11 (78 B)  -> common block at offset 3
///            BT   0x01 (10 B)  -> "simple" mode, no battery
/// </summary>
public static class ReportParser
{
    public static ControllerState? Parse(byte[] d, int len, ControllerKind kind, bool bluetooth)
    {
        if (len < 10) return null;
        byte id = d[0];

        if (kind == ControllerKind.XiaomiGamepad)
            return id == 0x04 && len >= 21 ? ParseXiaomi(d) : null;

        if (kind == ControllerKind.DualShock4)
        {
            if (!bluetooth && id == 0x01 && len >= 64) return ParseDs4Full(d, 1);
            if (bluetooth && id == 0x11 && len >= 78) return ParseDs4Full(d, 3);
            if (id == 0x01) return ParseSimple(d);
            return null;
        }

        if (!bluetooth && id == 0x01 && len >= 64) return ParseDualSenseFull(d, 1, kind);
        if (bluetooth && id == 0x31 && len >= 78) return ParseDualSenseFull(d, 2, kind);
        if (bluetooth && id == 0x01) return ParseSimple(d);
        return null;
    }

    /// <summary>BT "simple" report shared by both pads: sticks, 3 button bytes, triggers.</summary>
    private static ControllerState ParseSimple(byte[] d) => new()
    {
        LX = d[1], LY = d[2], RX = d[3], RY = d[4],
        Buttons = DecodeButtons(d[5], d[6], (byte)(d[7] & 0x03), edge: false),
        L2 = d[8], R2 = d[9],
        Extended = false,
        BatteryStatus = BatteryStatus.Unknown,
    };

    private static ControllerState ParseDualSenseFull(byte[] d, int o, ControllerKind kind)
    {
        byte status = d[o + 52];
        byte flags = d[o + 53];
        int capacity = status & 0x0F;
        int charge = (status & 0xF0) >> 4;

        BatteryStatus bs;
        int? pct;
        switch (charge)
        {
            case 0x0: bs = BatteryStatus.Discharging; pct = Math.Min(capacity * 10 + 5, 100); break;
            case 0x1: bs = BatteryStatus.Charging; pct = Math.Min(capacity * 10 + 5, 100); break;
            case 0x2: bs = BatteryStatus.Full; pct = 100; break;
            case 0xA:
            case 0xB: bs = BatteryStatus.NotCharging; pct = Math.Min(capacity * 10 + 5, 100); break;
            default: bs = BatteryStatus.Error; pct = null; break;
        }

        return new ControllerState
        {
            LX = d[o + 0], LY = d[o + 1], RX = d[o + 2], RY = d[o + 3],
            L2 = d[o + 4], R2 = d[o + 5],
            Buttons = DecodeButtons(d[o + 7], d[o + 8], d[o + 9], edge: kind == ControllerKind.DualSenseEdge),
            Touch1 = DecodeTouch(d, o + 32),
            Touch2 = DecodeTouch(d, o + 36),
            BatteryPercent = pct,
            BatteryStatus = bs,
            HeadphonesPlugged = (flags & 0x01) != 0,
            MicPlugged = (flags & 0x02) != 0,
            CablePlugged = (flags & 0x10) != 0 || bs is BatteryStatus.Charging or BatteryStatus.Full,
            Extended = true,
        };
    }

    private static ControllerState ParseDs4Full(byte[] d, int o)
    {
        byte status = d[o + 29];
        int capacity = status & 0x0F;
        bool cable = (status & 0x10) != 0;

        BatteryStatus bs;
        int? pct;
        if (cable)
        {
            if (capacity < 10) { bs = BatteryStatus.Charging; pct = capacity * 10 + 5; }
            else if (capacity <= 11) { bs = BatteryStatus.Full; pct = 100; }
            else { bs = BatteryStatus.Error; pct = null; }
        }
        else
        {
            bs = BatteryStatus.Discharging;
            pct = capacity < 10 ? capacity * 10 + 5 : 100;
        }

        return new ControllerState
        {
            LX = d[o + 0], LY = d[o + 1], RX = d[o + 2], RY = d[o + 3],
            Buttons = DecodeButtons(d[o + 4], d[o + 5], (byte)(d[o + 6] & 0x03), edge: false),
            L2 = d[o + 7], R2 = d[o + 8],
            Touch1 = DecodeTouch(d, o + 34),
            Touch2 = DecodeTouch(d, o + 38),
            BatteryPercent = pct,
            BatteryStatus = bs,
            CablePlugged = cable,
            HeadphonesPlugged = (status & 0x20) != 0,
            MicPlugged = (status & 0x40) != 0,
            Extended = true,
        };
    }

    /// <summary>
    /// Xiaomi Mi gamepad, Bluetooth report 0x04 (21 B): buttons, hat, sticks, analog triggers,
    /// battery in percent at byte 19 and the Mi button at byte 20.
    /// </summary>
    private static ControllerState ParseXiaomi(byte[] d)
    {
        byte b1 = d[1], b2 = d[2];
        Buttons b = Hat(d[4]);
        if ((b1 & 0x01) != 0) b |= Buttons.Cross;    // A
        if ((b1 & 0x02) != 0) b |= Buttons.Circle;   // B
        if ((b1 & 0x08) != 0) b |= Buttons.Square;   // X
        if ((b1 & 0x10) != 0) b |= Buttons.Triangle; // Y
        if ((b1 & 0x40) != 0) b |= Buttons.L1;
        if ((b1 & 0x80) != 0) b |= Buttons.R1;
        if ((b2 & 0x01) != 0) b |= Buttons.L2;
        if ((b2 & 0x02) != 0) b |= Buttons.R2;
        if ((b2 & 0x04) != 0) b |= Buttons.Create;   // Back
        if ((b2 & 0x08) != 0) b |= Buttons.Options;  // Start
        if ((b2 & 0x20) != 0) b |= Buttons.L3;
        if ((b2 & 0x40) != 0) b |= Buttons.R3;
        if ((d[20] & 0x01) != 0) b |= Buttons.PS;    // Mi

        // The pad only reports a level: no charging flag. 0 means "not measured yet".
        int level = d[19];
        return new ControllerState
        {
            LX = d[5], LY = d[6], RX = d[7], RY = d[8],
            L2 = d[11], R2 = d[12],
            Buttons = b,
            BatteryPercent = level > 0 ? Math.Min(level, 100) : null,
            BatteryStatus = level > 0 ? BatteryStatus.Discharging : BatteryStatus.Unknown,
            Extended = true,
        };
    }

    private static Buttons Hat(int v) => v switch
    {
        0 => Buttons.DpadUp,
        1 => Buttons.DpadUp | Buttons.DpadRight,
        2 => Buttons.DpadRight,
        3 => Buttons.DpadDown | Buttons.DpadRight,
        4 => Buttons.DpadDown,
        5 => Buttons.DpadDown | Buttons.DpadLeft,
        6 => Buttons.DpadLeft,
        7 => Buttons.DpadUp | Buttons.DpadLeft,
        _ => Buttons.None,
    };

    private static Buttons DecodeButtons(byte b0, byte b1, byte b2, bool edge)
    {
        Buttons b = Hat(b0 & 0x0F);
        if ((b0 & 0x10) != 0) b |= Buttons.Square;
        if ((b0 & 0x20) != 0) b |= Buttons.Cross;
        if ((b0 & 0x40) != 0) b |= Buttons.Circle;
        if ((b0 & 0x80) != 0) b |= Buttons.Triangle;

        if ((b1 & 0x01) != 0) b |= Buttons.L1;
        if ((b1 & 0x02) != 0) b |= Buttons.R1;
        if ((b1 & 0x04) != 0) b |= Buttons.L2;
        if ((b1 & 0x08) != 0) b |= Buttons.R2;
        if ((b1 & 0x10) != 0) b |= Buttons.Create;
        if ((b1 & 0x20) != 0) b |= Buttons.Options;
        if ((b1 & 0x40) != 0) b |= Buttons.L3;
        if ((b1 & 0x80) != 0) b |= Buttons.R3;

        if ((b2 & 0x01) != 0) b |= Buttons.PS;
        if ((b2 & 0x02) != 0) b |= Buttons.Touchpad;
        if ((b2 & 0x04) != 0) b |= Buttons.Mute;
        if (edge)
        {
            if ((b2 & 0x10) != 0) b |= Buttons.FnLeft;
            if ((b2 & 0x20) != 0) b |= Buttons.FnRight;
            if ((b2 & 0x40) != 0) b |= Buttons.PaddleLeft;
            if ((b2 & 0x80) != 0) b |= Buttons.PaddleRight;
        }
        return b;
    }

    private static TouchPoint DecodeTouch(byte[] d, int i)
    {
        bool active = (d[i] & 0x80) == 0;
        int x = d[i + 1] | ((d[i + 2] & 0x0F) << 8);
        int y = (d[i + 2] >> 4) | (d[i + 3] << 4);
        return new TouchPoint(active, x, y);
    }
}
