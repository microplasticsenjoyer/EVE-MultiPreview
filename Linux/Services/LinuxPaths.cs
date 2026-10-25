namespace EveMultiPreview.Linux.Services;

/// <summary>XDG base directories (https://specifications.freedesktop.org/basedir-spec/).</summary>
public static class LinuxPaths
{
    public const string AppId = "eve-multipreview";

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static string Xdg(string variable, params string[] fallback)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return !string.IsNullOrEmpty(value) && Path.IsPathRooted(value)
            ? value
            : Path.Combine(new[] { Home }.Concat(fallback).ToArray());
    }

    public static string ConfigHome => Xdg("XDG_CONFIG_HOME", ".config");
    public static string ConfigDir => Path.Combine(ConfigHome, AppId);
    public static string CacheDir => Path.Combine(Xdg("XDG_CACHE_HOME", ".cache"), AppId);

    /// <summary>Per-user runtime dir for the single-instance handoff file.</summary>
    public static string RuntimeDir
    {
        get
        {
            var dir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            return !string.IsNullOrEmpty(dir) && Directory.Exists(dir) ? dir : Path.GetTempPath();
        }
    }

    /// <summary>Same file name as the Windows app, so a config can be copied across.</summary>
    public static string SettingsFile => Path.Combine(ConfigDir, "EVE MultiPreview.json");
    public static string LinuxSettingsFile => Path.Combine(ConfigDir, "linux.json");
    public static string AutostartFile => Path.Combine(ConfigHome, "autostart", AppId + ".desktop");

    /// <summary>Resolve an executable on PATH, or null.</summary>
    public static string? Which(string name)
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }
}
