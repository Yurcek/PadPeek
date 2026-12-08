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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SYSTEMTIME { public ushort Y, M, Dow, D, H, Min, S, Ms; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BLUETOOTH_DEVICE_INFO
    {
        public int dwSize;
        public ulong Address;
        public uint ulClassofDevice;
        public int fConnected;
        public int fRemembered;
        public int fAuthenticated;
        public SYSTEMTIME stLastSeen;
        public SYSTEMTIME stLastUsed;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string szName;
    }

    [DllImport("bthprops.cpl", SetLastError = true)]
    private static extern int BluetoothGetDeviceInfo(IntPtr hRadio, ref BLUETOOTH_DEVICE_INFO info);

    private static bool TryParse(string mac, out ulong addr) =>
        ulong.TryParse(mac.Replace(":", "").Replace("-", ""), NumberStyles.HexNumber,
            CultureInfo.InvariantCulture, out addr);

    /// <summary>
    /// Whether the radio currently holds a link to <paramref name="mac"/>; null when it can't tell.
    /// Windows keeps a paired pad's HID node around after it powers off, so this is the
    /// reliable way to notice a Bluetooth disconnect.
    /// </summary>
    public static bool? IsConnected(string mac)
    {
        if (!TryParse(mac, out ulong addr)) return null;
        try
        {
            var p = new BLUETOOTH_FIND_RADIO_PARAMS { dwSize = Marshal.SizeOf<BLUETOOTH_FIND_RADIO_PARAMS>() };
            IntPtr find = BluetoothFindFirstRadio(ref p, out IntPtr radio);
            if (find == IntPtr.Zero) return null;

            bool? result = null;
            try
            {
                do
                {
                    var info = new BLUETOOTH_DEVICE_INFO
                    {
                        dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>(),
                        Address = addr,
                        szName = "",
                    };
                    if (BluetoothGetDeviceInfo(radio, ref info) == 0)
                        result = (result ?? false) | info.fConnected != 0;
                    CloseHandle(radio);
                } while (result != true && BluetoothFindNextRadio(find, out radio));
            }
            finally
            {
                BluetoothFindRadioClose(find);
            }
            return result;
        }
        catch
        {
            return null;
        }
    }

    /// <param name="mac">12 hex digits, separators allowed.</param>
    public static bool Disconnect(string mac)
    {
        if (!TryParse(mac, out ulong addr)) return false;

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
