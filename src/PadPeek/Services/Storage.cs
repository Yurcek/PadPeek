using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PadPeek.Services;

/// <summary>JSON files under %AppData%\PadPeek.</summary>
public static class Storage
{
    public static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PadPeek");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static T Load<T>(string file) where T : new()
    {
        try
        {
            string path = Path.Combine(Folder, file);
            if (File.Exists(path))
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? new T();
        }
        catch
        {
            // corrupt file: start fresh rather than crash
        }
        return new T();
    }

    public static void Save<T>(string file, T value)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, file);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // best effort; next save will retry
        }
    }
}
