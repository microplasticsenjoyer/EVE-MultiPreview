namespace EveMultiPreview.Linux.Services;

/// <summary>"Start on login" via an XDG autostart entry (~/.config/autostart), which
/// KDE Plasma, GNOME and most other desktops honour. The file itself is the source of
/// truth, mirroring how the Windows app treats its Run-key entry.</summary>
public static class Autostart
{
    public static bool IsEnabled() => File.Exists(LinuxPaths.AutostartFile);

    public static void Set(bool enabled)
    {
        try
        {
            if (!enabled)
            {
                File.Delete(LinuxPaths.AutostartFile);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(LinuxPaths.AutostartFile)!);
            File.WriteAllText(LinuxPaths.AutostartFile,
                "[Desktop Entry]\n" +
                "Type=Application\n" +
                "Name=EVE MultiPreview\n" +
                "Comment=EVE Online alerts and stats from your game logs\n" +
                $"Exec=\"{Environment.ProcessPath}\" --minimized\n" +
                $"Icon={LinuxPaths.AppId}\n" +
                "Terminal=false\n" +
                "X-GNOME-Autostart-enabled=true\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Autostart] {ex.Message}");
        }
    }

    /// <summary>Point an existing entry at THIS binary (it may have moved).</summary>
    public static void RefreshPath()
    {
        if (IsEnabled() && !File.ReadAllText(LinuxPaths.AutostartFile).Contains($"\"{Environment.ProcessPath}\""))
            Set(true);
    }
}
