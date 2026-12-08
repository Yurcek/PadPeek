using System;
using PadPeek.Services;

namespace PadPeek.Core;

public enum ControllerKind { DualSense, DualSenseEdge, DualShock4 }

public enum ConnectionType { Usb, Bluetooth }

public enum BatteryStatus { Unknown, Discharging, Charging, Full, NotCharging, Error }

[Flags]
public enum Buttons : uint
{
    None = 0,
    DpadUp = 1u << 0,
    DpadRight = 1u << 1,
    DpadDown = 1u << 2,
    DpadLeft = 1u << 3,
    Square = 1u << 4,
    Cross = 1u << 5,
    Circle = 1u << 6,
    Triangle = 1u << 7,
    L1 = 1u << 8,
    R1 = 1u << 9,
    L2 = 1u << 10,
    R2 = 1u << 11,
    Create = 1u << 12,
    Options = 1u << 13,
    L3 = 1u << 14,
    R3 = 1u << 15,
    PS = 1u << 16,
    Touchpad = 1u << 17,
    Mute = 1u << 18,
    FnLeft = 1u << 19,
    FnRight = 1u << 20,
    PaddleLeft = 1u << 21,
    PaddleRight = 1u << 22,
}

public readonly record struct TouchPoint(bool Active, int X, int Y);

/// <summary>Immutable snapshot of one input report.</summary>
public sealed class ControllerState
{
    public const int ButtonBitCount = 23;
    public static readonly ControllerState Empty = new();

    public byte LX { get; init; } = 128;
    public byte LY { get; init; } = 128;
    public byte RX { get; init; } = 128;
    public byte RY { get; init; } = 128;
    public byte L2 { get; init; }
    public byte R2 { get; init; }
    public Buttons Buttons { get; init; }

    public int? BatteryPercent { get; init; }
    public BatteryStatus BatteryStatus { get; init; }
    public bool HeadphonesPlugged { get; init; }
    public bool MicPlugged { get; init; }
    public bool CablePlugged { get; init; }

    public TouchPoint Touch1 { get; init; }
    public TouchPoint Touch2 { get; init; }

    /// <summary>True when the report carries battery/motion/touch data (USB or BT extended mode).</summary>
    public bool Extended { get; init; }

    public bool IsPressed(Buttons b) => (Buttons & b) != 0;
}

public static class DeviceIds
{
    public const int SonyVendorId = 0x054C;

    public static ControllerKind? KindFromProductId(int pid) => pid switch
    {
        0x0CE6 => ControllerKind.DualSense,
        0x0DF2 => ControllerKind.DualSenseEdge,
        0x05C4 or 0x09CC => ControllerKind.DualShock4,
        _ => null,
    };

    public static string DisplayName(ControllerKind kind) => kind switch
    {
        ControllerKind.DualSense => "DualSense",
        ControllerKind.DualSenseEdge => "DualSense Edge",
        ControllerKind.DualShock4 => "DualShock 4",
        _ => Loc.T("model.generic"),
    };

    public static (int W, int H) TouchpadSize(ControllerKind kind) =>
        kind == ControllerKind.DualShock4 ? (1920, 942) : (1920, 1080);

    public static string ButtonName(Buttons b, ControllerKind kind) => b switch
    {
        Buttons.DpadUp => Loc.T("button.up"),
        Buttons.DpadRight => Loc.T("button.right"),
        Buttons.DpadDown => Loc.T("button.down"),
        Buttons.DpadLeft => Loc.T("button.left"),
        Buttons.Square => Loc.T("button.square"),
        Buttons.Cross => Loc.T("button.cross"),
        Buttons.Circle => Loc.T("button.circle"),
        Buttons.Triangle => Loc.T("button.triangle"),
        Buttons.L1 => "L1",
        Buttons.R1 => "R1",
        Buttons.L2 => "L2",
        Buttons.R2 => "R2",
        Buttons.Create => kind == ControllerKind.DualShock4 ? "Share" : "Create",
        Buttons.Options => "Options",
        Buttons.L3 => "L3",
        Buttons.R3 => "R3",
        Buttons.PS => "PS",
        Buttons.Touchpad => "Touchpad",
        Buttons.Mute => Loc.T("button.mute"),
        Buttons.FnLeft => Loc.T("button.fnLeft"),
        Buttons.FnRight => Loc.T("button.fnRight"),
        Buttons.PaddleLeft => Loc.T("button.paddleLeft"),
        Buttons.PaddleRight => Loc.T("button.paddleRight"),
        _ => b.ToString(),
    };
}
