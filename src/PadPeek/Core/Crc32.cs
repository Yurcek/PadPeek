namespace PadPeek.Core;

/// <summary>Standard CRC-32 (IEEE, reflected) used by Bluetooth output reports.</summary>
public static class Crc32
{
    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    /// <summary>CRC of [seed] followed by data[0..count).</summary>
    public static uint Compute(byte seed, byte[] data, int count)
    {
        uint crc = 0xFFFFFFFFu;
        crc = Table[(crc ^ seed) & 0xFF] ^ (crc >> 8);
        for (int i = 0; i < count; i++) crc = Table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }

    /// <summary>Writes the CRC (seed 0xA2 = "HID output") into the last 4 bytes of the report.</summary>
    public static void SealBluetoothOutput(byte[] report)
    {
        int n = report.Length - 4;
        uint crc = Compute(0xA2, report, n);
        report[n] = (byte)crc;
        report[n + 1] = (byte)(crc >> 8);
        report[n + 2] = (byte)(crc >> 16);
        report[n + 3] = (byte)(crc >> 24);
    }
}
