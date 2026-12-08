using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace PadPeek.Core;

/// <summary>Drops a Bluetooth link via the local radio (turns the pad off, like holding PS for 10 s).</summary>
public static class Bluetooth
{
    private const uint IOCTL_BTH_DISCONNECT_DEVICE = 0x41000C;

    [StructLayout(LayoutKind.Sequential)]
    private struct BLUETOOTH_FIND_RADIO_PARAMS { public int dwSize; }

    [DllImport("bthprops.cpl", SetLastError = true)]
    private static extern IntPtr BluetoothFindFirstRadio(ref BLUETOOTH_FIND_RADIO_PARAMS p, out IntPtr hRadio);

    [DllImport("bthprops.cpl", SetLastError = true)]
    private static extern bool BluetoothFindNextRadio(IntPtr hFind, out IntPtr hRadio);

    [DllImport("bthprops.cpl", SetLastError = true)]
    private static extern bool BluetoothFindRadioClose(IntPtr hFind);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(IntPtr h, uint code, ref ulong inBuf, int inSize,
        IntPtr outBuf, int outSize, out int returned, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);

    /// <param name="mac">12 hex digits, separators allowed.</param>
    public static bool Disconnect(string mac)
    {
        string hex = mac.Replace(":", "").Replace("-", "");
        if (!ulong.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong addr))
            return false;

        var p = new BLUETOOTH_FIND_RADIO_PARAMS { dwSize = Marshal.SizeOf<BLUETOOTH_FIND_RADIO_PARAMS>() };
        IntPtr find = BluetoothFindFirstRadio(ref p, out IntPtr radio);
        if (find == IntPtr.Zero) return false;

        bool ok = false;
        try
        {
            do
            {
                ok |= DeviceIoControl(radio, IOCTL_BTH_DISCONNECT_DEVICE, ref addr, sizeof(ulong),
                    IntPtr.Zero, 0, out _, IntPtr.Zero);
                CloseHandle(radio);
            } while (!ok && BluetoothFindNextRadio(find, out radio));
        }
        finally
        {
            BluetoothFindRadioClose(find);
        }
        return ok;
    }
}
