using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace PadPeek.Services;

public sealed record LanguageInfo(string Code, string NativeName);

/// <summary>
/// UI strings. Each language is a flat JSON file in <c>Lang/</c> (embedded); a missing key falls back
/// to English, then to the key itself. XAML binds through <c>{l:Tr key}</c>, code calls <see cref="T(string)"/>.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public const string ContributeUrl = "https://github.com/Yurcek/PadPeek/blob/main/TRANSLATING.md";
    public const string DonateUrl = "https://ko-fi.com/yurcek";
    public const string ViGEmBusUrl = "https://github.com/nefarius/ViGEmBus/releases/latest";
    public const string HidHideUrl = "https://github.com/nefarius/HidHide/releases/latest";
    public const string Ds4ModelUrl = "https://sketchfab.com/3d-models/dualshock-4-playstation-controller-e3c2f0dc16524fc19cdde45bad1de1a9";
    public const string DualSenseModelUrl = "https://sketchfab.com/3d-models/playstation-5-dualsense-878c1f882808477ab81c2fe86d5a3936";
    public const string XboxModelUrl = "https://sketchfab.com/3d-models/xbox-inalambric-controller-black-29cc9624894a4f2cae7d2a675044db45";

    public static readonly IReadOnlyList<LanguageInfo> Languages = new[]
    {
        new LanguageInfo("en", "English"),
        new LanguageInfo("it", "Italiano"),
        new LanguageInfo("fr", "Français"),
        new LanguageInfo("es", "Español"),
        new LanguageInfo("de", "Deutsch"),
        new LanguageInfo("zh-Hans", "简体中文"),
        new LanguageInfo("ja", "日本語"),
        new LanguageInfo("ru", "Русский"),
    };

    public static Loc I { get; } = new();

    // Captured before Apply() overrides the thread cultures.
    private static readonly CultureInfo SystemUiCulture = CultureInfo.CurrentUICulture;
    private static readonly CultureInfo SystemCulture = CultureInfo.CurrentCulture;

    private readonly Dictionary<string, string> _english;
    private Dictionary<string, string> _strings;

    private Loc()
    {
        _english = Load("en");
        _strings = _english;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Active language code, e.g. "it" or "zh-Hans".</summary>
    public string Code { get; private set; } = "en";

    /// <summary>Culture used for numbers and dates.</summary>
    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en-US");

    public string this[string key] =>
        _strings.TryGetValue(key, out var s) || _english.TryGetValue(key, out s) ? s : key;

    public static string T(string key) => I[key];

    public static string T(string key, params object?[] args) => Format(I[key], key, args);

    /// <summary>Picks <c>key.one / .few / .many / .other</c> for <paramref name="n"/>; {0} is n unless args are given.</summary>
    public static string Plural(string key, long n, params object?[] args)
    {
        string full = key + "." + Category(I.Code, n);
        string other = key + ".other";
        string pattern = I._strings.TryGetValue(full, out var s) || I._strings.TryGetValue(other, out s)
                         || I._english.TryGetValue(key + "." + Category("en", n), out s) || I._english.TryGetValue(other, out s)
            ? s
            : key;
        return Format(pattern, full, args.Length == 0 ? new object?[] { n } : args);
    }

    /// <summary>Language code for a setting value ("" = follow Windows).</summary>
    public static string Resolve(string? setting)
    {
        if (!string.IsNullOrEmpty(setting) && Languages.Any(l => l.Code == setting)) return setting;
        string two = SystemUiCulture.TwoLetterISOLanguageName;
        if (two == "zh") return "zh-Hans";
        return Languages.FirstOrDefault(l => l.Code == two)?.Code ?? "en";
    }

    /// <summary>Switches language; every <c>{l:Tr}</c> binding and every follower refreshes.</summary>
    public void Apply(string? setting)
    {
        string code = Resolve(setting);
        _strings = code == "en" ? _english : Load(code);
        Code = code;

        // Keep the user's regional format when it is the same language (en-GB stays en-GB).
        var lang = CultureInfo.GetCultureInfo(code);
        Culture = SystemCulture.TwoLetterISOLanguageName == lang.TwoLetterISOLanguageName
            ? SystemCulture
            : CultureInfo.CreateSpecificCulture(code);
        CultureInfo.DefaultThreadCurrentCulture = Culture;
        CultureInfo.DefaultThreadCurrentUICulture = lang;
        Thread.CurrentThread.CurrentCulture = Culture;
        Thread.CurrentThread.CurrentUICulture = lang;

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private static string Format(string pattern, string key, object?[] args)
    {
        try
        {
            return string.Format(I.Culture, pattern, args);
        }
        catch (FormatException)
        {
            // A broken translation must not crash the app: fall back to English.
            string en = I._english.TryGetValue(key, out var s) ? s : key;
            try { return string.Format(I.Culture, en, args); }
            catch (FormatException) { return pattern; }
        }
    }

    /// <summary>CLDR plural category (only the languages we ship).</summary>
    private static string Category(string code, long n)
    {
        long a = Math.Abs(n);
        switch (code)
        {
            case "ru":
                if (a % 10 == 1 && a % 100 != 11) return "one";
                if (a % 10 is >= 2 and <= 4 && a % 100 is < 12 or > 14) return "few";
                return "many";
            case "fr":
                return a is 0 or 1 ? "one" : "other";
            case "ja":
            case "zh-Hans":
                return "other";
            default:
                return a == 1 ? "one" : "other";
        }
    }

    private static Dictionary<string, string> Load(string code)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        using Stream? s = typeof(Loc).Assembly.GetManifestResourceStream($"PadPeek.Lang.{code}.json");
        if (s is null) return result;
        try
        {
            using var doc = JsonDocument.Parse(s, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
            foreach (var p in doc.RootElement.EnumerateObject())
                if (!p.Name.StartsWith('_') && p.Value.ValueKind == JsonValueKind.String)
                    result[p.Name] = p.Value.GetString()!;
        }
        catch (JsonException)
        {
            // Unreadable file: English fallback for everything.
        }
        return result;
    }
}
