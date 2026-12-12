using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace PadPeek.Services;

/// <summary>
/// Optional HidHide integration (github.com/nefarius/HidHide): hides the real pad from games, so
/// those that read raw input don't see it twice next to the virtual Xbox controller, and puts
/// PadPeek on HidHide's allow list so it keeps reading the pad. HidHide's settings need admin
/// rights, so every change runs HidHideCLI.exe elevated (one UAC prompt per change).
/// </summary>
public static class HidHide
{
    private const string Vendor = "Nefarius Software Solutions";

    /// <summary>Path of HidHideCLI.exe, or null when HidHide isn't installed.</summary>
    public static string? CliPath
    {
        get
        {
            foreach (var root in new[] { RegistryPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Vendor, "HidHide") })
            {
                if (string.IsNullOrEmpty(root)) continue;
                foreach (var sub in new[] { "x64", "" })
                {
                    var p = Path.Combine(root, sub, "HidHideCLI.exe");
                    if (File.Exists(p)) return p;
                }
            }
            return null;
        }
    }

    public static bool IsInstalled => CliPath is not null;

    private static string? RegistryPath()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\{Vendor} e.U.\HidHide");
            return k?.GetValue("Path") as string;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Allows PadPeek, hides the device and turns hiding on. False if the user declined the UAC prompt or it failed.</summary>
    public static bool Hide(string instanceId) =>
        Run($"--app-reg \"{Environment.ProcessPath}\" --dev-hide \"{instanceId}\" --cloak-on");

    /// <summary>Makes the device visible to every app again.</summary>
    public static bool Unhide(string instanceId) => Run($"--dev-unhide \"{instanceId}\"");

    private static bool Run(string args)
    {
        var cli = CliPath;
        if (cli is null) return false;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(cli, args)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            if (p is null) return false;
            if (!p.WaitForExit(15000)) return false;
            return p.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false; // UAC prompt cancelled
        }
    }

    // ------------------------------------------------------------ device instance id

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_PropertyW(string pszDeviceInterface, ref DEVPROPKEY key,
        out uint propertyType, byte[]? buffer, ref uint bufferSize, uint flags);

    /// <summary>The PnP instance id (what HidHide's block list holds) behind a HID interface path.</summary>
    public static string? InstanceIdFromPath(string devicePath)
    {
        try
        {
            // DEVPKEY_Device_InstanceId
            var key = new DEVPROPKEY { fmtid = new Guid("78c34fc8-104a-4aca-9ea4-524d52996e57"), pid = 256 };
            uint size = 0;
            CM_Get_Device_Interface_PropertyW(devicePath, ref key, out _, null, ref size, 0);
            if (size > 2)
            {
                var buf = new byte[size];
                if (CM_Get_Device_Interface_PropertyW(devicePath, ref key, out _, buf, ref size, 0) == 0)
                    return System.Text.Encoding.Unicode.GetString(buf, 0, (int)size).TrimEnd('\0');
            }
        }
        catch { /* fall back to parsing */ }

        // \\?\hid#{...}_vid&..._pid&...#8&abc&0&0000#{interface guid} -> HID\{...}_VID&..._PID&...\8&abc&0&0000
        var s = devicePath;
        if (s.StartsWith(@"\\?\")) s = s[4..];
        int last = s.LastIndexOf('#');
        if (last <= 0) return null;
        return s[..last].Replace('#', '\\').ToUpperInvariant();
    }
}
