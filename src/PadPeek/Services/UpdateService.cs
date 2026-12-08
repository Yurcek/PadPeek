using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PadPeek.Services;

/// <summary>A published GitHub release that carries a PadPeek installer.</summary>
public sealed record ReleaseInfo(
    Version Version, string Tag, string PageUrl, string AssetUrl, string AssetName, long AssetSize, string? Sha256);

/// <summary>
/// Checks GitHub Releases for a newer version, downloads its installer and runs it silently.
/// Anonymous and read-only: one request to the public API, no account, nothing about the user is sent.
/// </summary>
public static class UpdateService
{
    public const string Repo = "Yurcek/PadPeek";
    // PadPeek-Setup-1.2.3-x64.exe / -x86 / -arm64 (1.0.0 used an unsuffixed name for x64).
    private static readonly Regex InstallerName =
        new(@"^PadPeek-Setup-[\d.]+(?:-(?<arch>x64|x86|arm64))?\.exe$", RegexOptions.IgnoreCase);

    /// <summary>Architecture suffix of the installer this copy must update with.</summary>
    public static string Arch { get; } = RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.Arm64 => "arm64",
        Architecture.X86 => "x86",
        _ => "x64",
    };
#if DEBUG
    // Debug builds only: point the check at a local copy of a "releases/latest" JSON to test the flow.
    private static readonly string? TestFeed = Environment.GetEnvironmentVariable("PADPEEK_UPDATE_FEED");
#else
    private static readonly string? TestFeed = null;
#endif

    public static Version Current { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    // Declared after Current: static initializers run in source order and the User-Agent needs the version.
    private static readonly HttpClient Http = CreateClient();

    public static string ReleasesUrl => $"https://github.com/{Repo}/releases";

    private static HttpClient CreateClient()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd($"PadPeek/{Current.ToString(3)}");
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    /// <summary>Latest stable release with an installer attached, or null (none yet, or still uploading).</summary>
    public static async Task<ReleaseInfo?> GetLatestAsync(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync(TestFeed ?? $"https://api.github.com/repos/{Repo}/releases/latest", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound) return null; // no release published yet
        resp.EnsureSuccessStatusCode();
        await using var body = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(body, cancellationToken: ct);
        return Parse(doc.RootElement);
    }

    internal static ReleaseInfo? Parse(JsonElement r)
    {
        if (Bool(r, "draft") || Bool(r, "prerelease")) return null;
        string tag = Str(r, "tag_name") ?? "";
        if (!TryParseVersion(tag, out var version)) return null;
        if (!r.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;

        // Only the installer for our own architecture: an x64 build must never update to ARM64 or x86.
        foreach (var a in assets.EnumerateArray())
        {
            string name = Str(a, "name") ?? "";
            string? url = Str(a, "browser_download_url");
            var m = InstallerName.Match(name);
            if (!m.Success || url is null || Str(a, "state") is { } st && st != "uploaded") continue;
            string arch = m.Groups["arch"].Success ? m.Groups["arch"].Value.ToLowerInvariant() : "x64";
            if (arch != Arch) continue;
            if (TestFeed is null && !url.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase)) continue;
            long size = a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out long l) ? l : 0;
            // GitHub publishes "digest": "sha256:<hex>" for release assets.
            string? sha = Str(a, "digest") is { } d && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                ? d[7..].ToLowerInvariant()
                : null;
            return new ReleaseInfo(version, tag, Str(r, "html_url") ?? ReleasesUrl, url, name, size, sha);
        }
        return null;
    }

    public static bool IsNewer(ReleaseInfo r) => r.Version > Current;

    public static bool TryParseVersion(string tag, out Version version)
    {
        version = new Version(0, 0, 0);
        string s = tag.Trim().TrimStart('v', 'V');
        int cut = s.IndexOfAny(new[] { '-', '+' }); // "1.2.0-beta" is a pre-release: compare the core only
        if (cut >= 0) s = s[..cut];
        if (!Version.TryParse(s.Contains('.') ? s : s + ".0", out var v)) return false;
        version = Normalize(v);
        return true;
    }

    private static Version Normalize(Version v) => new(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build));

    /// <summary>Removes the installer left by the previous update (call once its setup has finished).</summary>
    public static void CleanupDownloads()
    {
        try
        {
            string dir = Path.Combine(Path.GetTempPath(), "PadPeek-update");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Downloads the installer to %TEMP%\PadPeek-update and checks size, checksum and file type.</summary>
    public static async Task<string> DownloadAsync(ReleaseInfo r, IProgress<double> progress, CancellationToken ct = default)
    {
        string dir = Path.Combine(Path.GetTempPath(), "PadPeek-update");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, Path.GetFileName(r.AssetName));

        using var resp = await Http.GetAsync(r.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? r.AssetSize;

        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long written = 0;
        await using (var src = await resp.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(path))
        {
            var buf = new byte[81920];
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                sha.AppendData(buf, 0, n);
                written += n;
                if (total > 0) progress.Report(Math.Min(1, (double)written / total));
            }
        }

        string hex = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
        string? problem =
            r.AssetSize > 0 && written != r.AssetSize ? Loc.T("update.err.size")
            : r.Sha256 is not null && hex != r.Sha256 ? Loc.T("update.err.checksum")
            : !StartsWithMz(path) ? Loc.T("update.err.notInstaller")
            : null;
        if (problem is not null)
        {
            File.Delete(path);
            throw new InvalidDataException(problem);
        }
        return path;
    }

    /// <summary>
    /// Runs the installer silently. It closes PadPeek (PadPeek.exe --exit), keeps settings and statistics,
    /// and starts the new version when done (/UPDATE=1, see installer/PadPeek.iss).
    /// </summary>
    public static void LaunchInstaller(string path) =>
        Process.Start(new ProcessStartInfo(path, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /UPDATE=1")
        {
            UseShellExecute = true,
        });

    private static bool StartsWithMz(string path)
    {
        using var f = File.OpenRead(path);
        return f.ReadByte() == 'M' && f.ReadByte() == 'Z';
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}

