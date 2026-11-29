using System.Text.Json;
using System.Text.Json.Serialization;

namespace WahedMirror.Core;

/// <summary>Loads/saves settings.json. A missing or unreadable file never throws: defaults are returned.</summary>
public static class SettingsStore
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static MirrorSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new MirrorSettings();
            var s = JsonSerializer.Deserialize<MirrorSettings>(File.ReadAllText(path), Options);
            return (s ?? new MirrorSettings()).Normalize();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or NotSupportedException)
        {
            return new MirrorSettings();
        }
    }

    public static void Save(string path, MirrorSettings s) =>
        File.WriteAllText(path, JsonSerializer.Serialize(s.Normalize(), Options), new System.Text.UTF8Encoding(false));
}
