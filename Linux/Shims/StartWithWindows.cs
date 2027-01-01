using System.Text;

// Linux's own version of Services/StartWithWindows.cs, under its name so the shared settings pages use it unchanged.
namespace EveMultiPreview.Services;

/// <summary>"Start when you log in": an entry in the desktop's autostart folder (~/.config/autostart), which KDE Plasma, GNOME
/// and the other freedesktop desktops run at login. As on Windows the entry itself is the source of truth, so the switch
/// stays right when the player removes it or turns it off in the desktop's own settings.</summary>
public static class StartWithWindows
{
    public const string FileName = "eve-multipreview.desktop";

    private static string EntryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "autostart", FileName);

    public static bool IsEnabled() => IsEnabled(EntryPath);

    public static void Set(bool enabled) => Set(EntryPath, enabled, Environment.ProcessPath);

    /// <summary>Points an entry that is on at this program: a new version may be in another folder (as on Windows).</summary>
    public static void RefreshPath() => RefreshPath(EntryPath, Environment.ProcessPath);

    internal static bool IsEnabled(string entry)
    {
        try
        {
            // A desktop turns an entry off by writing one of these in it instead of deleting it.
            return File.Exists(entry) && !File.ReadLines(entry).Select(l => l.Replace(" ", "")).Any(l =>
                l.Equals("Hidden=true", StringComparison.OrdinalIgnoreCase) || l.Equals("X-GNOME-Autostart-enabled=false", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Failed("read", e); }
    }

    internal static void Set(string entry, bool enabled, string? program)
    {
        try
        {
            if (!enabled) { if (File.Exists(entry)) File.Delete(entry); return; }
            if (string.IsNullOrEmpty(program)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(entry)!);
            File.WriteAllText(entry, Entry(program));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Failed("write", e); }
    }

    internal static void RefreshPath(string entry, string? program)
    {
        if (string.IsNullOrEmpty(program) || !IsEnabled(entry)) return;
        try { if (!File.ReadLines(entry).Contains(ExecLine(program))) Set(entry, true, program); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Failed("refresh", e); }
    }

    private static string Entry(string program) =>
        "[Desktop Entry]\nType=Application\nName=EVE MultiPreview\nComment=Live thumbnails and switching for EVE Online clients\n"
        + ExecLine(program) + "\nIcon=eve-multipreview\nTerminal=false\n";

    /// <summary>The program's path as the Desktop Entry Specification wants it in Exec: in double quotes with \ before " ` $ \,
    /// every \ doubled once more (the value is a string, which has escapes of its own), and % doubled.</summary>
    internal static string ExecLine(string program)
    {
        var quoted = new StringBuilder("Exec=\"");
        foreach (char c in program)
            quoted.Append(c switch { '"' or '`' or '$' => "\\\\" + c, '\\' => @"\\\\", '%' => "%%", _ => c.ToString() });
        return quoted.Append('"').ToString();
    }

    private static bool Failed(string what, Exception e)
    {
        Console.Error.WriteLine($"[Autostart] {what} failed: {e.Message}");
        return false;
    }
}
