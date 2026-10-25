using System.Text.Json;

namespace EveMultiPreview.Linux.Services;

/// <summary>
/// Settings only the Linux companion has. Kept out of AppSettings so the shared model
/// (and the Windows config file format) stays untouched.
/// </summary>
public sealed class LinuxSettings
{
    /// <summary>EVE logs folder (the one holding Gamelogs/Chatlogs). Empty = auto-detect.</summary>
    public string LogDirectoryOverride { get; set; } = "";

    /// <summary>Play the desktop sound theme for critical/warning alerts that have no
    /// sound file of their own.</summary>
    public bool UseThemeSounds { get; set; } = true;

    public bool CloseToTray { get; set; } = true;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static LinuxSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<LinuxSettings>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Settings] {path} unreadable, using defaults: {ex.Message}");
        }
        return new();
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Settings] could not save {path}: {ex.Message}");
        }
    }
}
