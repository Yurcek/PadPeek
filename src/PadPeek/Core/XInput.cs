using System;
using System.Runtime.InteropServices;

namespace PadPeek.Core;

/// <summary>
/// XInput (xinput1_4.dll, Windows 8+) for Xbox controllers: state, battery and capabilities of the four slots.
/// Uses the unexported ordinals 100 (XInputGetStateEx, which also reports the Xbox button) and
/// 108 (XInputGetCapabilitiesEx, which reports vendor and product id).
/// </summary>
internal static class XInput
{
    public const int SlotCount = 4;
    private const int ErrorSuccess = 0;

    public const ushort DpadUp = 0x0001, DpadDown = 0x0002, DpadLeft = 0x0004, DpadRight = 0x0008;
    public const ushort Start = 0x0010, Back = 0x0020, LeftThumb = 0x0040, RightThumb = 0x0080;
    public const ushort LeftShoulder = 0x0100, RightShoulder = 0x0200, Guide = 0x0400;
    public const ushort A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;

    [StructLayout(LayoutKind.Sequential)]
    public struct Gamepad
    {
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short ThumbLX, ThumbLY, ThumbRX, ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct State
    {
        public uint PacketNumber;
        public Gamepad Gamepad;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Vibration { public ushort Left, Right; }

    [StructLayout(LayoutKind.Sequential)]
    public struct CapabilitiesEx
    {
        public byte Type, SubType;
        public ushort Flags;
        public Gamepad Gamepad;
        private Vibration _vibration;
        public ushort VendorId, ProductId, Revision;
        public uint Unknown;
    }

    public const ushort CapsWireless = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    public struct BatteryInformation { public byte Type, Level; }

    public const byte BatteryDisconnected = 0x00, BatteryWired = 0x01, BatteryAlkaline = 0x02, BatteryNimh = 0x03;
    public const byte LevelEmpty = 0x00, LevelLow = 0x01, LevelMedium = 0x02, LevelFull = 0x03;

    [DllImport("xinput1_4.dll", EntryPoint = "#100")]
    private static extern int XInputGetStateEx(int user, out State state);

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern int XInputGetState(int user, out State state);

    [DllImport("xinput1_4.dll", EntryPoint = "#108")]
    private static extern int XInputGetCapabilitiesEx(int one, int user, int flags, out CapabilitiesEx caps);

    [DllImport("xinput1_4.dll")]
    private static extern int XInputGetBatteryInformation(int user, byte devType, out BatteryInformation info);

    private static bool _noEx;

    /// <summary>Reads a slot (with the Xbox button when the system's XInput exposes it). False when nothing is connected.</summary>
    public static bool TryGetState(int slot, out State state)
    {
        if (!_noEx)
        {
            try { return XInputGetStateEx(slot, out state) == ErrorSuccess; }
            catch (EntryPointNotFoundException) { _noEx = true; }
        }
        try { return XInputGetState(slot, out state) == ErrorSuccess; }
        catch { state = default; return false; }
    }

    public static bool TryGetCapabilities(int slot, out CapabilitiesEx caps)
    {
        try { return XInputGetCapabilitiesEx(1, slot, 0, out caps) == ErrorSuccess; }
        catch { caps = default; return false; }
    }

    public static BatteryInformation? GetBattery(int slot)
    {
        try { return XInputGetBatteryInformation(slot, 0 /* gamepad */, out var b) == ErrorSuccess ? b : null; }
        catch { return null; }
    }
}
