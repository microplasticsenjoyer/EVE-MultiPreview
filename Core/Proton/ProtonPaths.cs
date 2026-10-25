using System.Text.RegularExpressions;

namespace EveMultiPreview.Proton;

/// <summary>
/// Finds the EVE log folder of a Wine/Proton install on Linux. EVE writes its logs to
/// Documents\EVE\logs inside the Wine prefix, which for Steam's Proton is
/// steamapps/compatdata/8500/pfx/drive_c/users/steamuser/Documents/EVE/logs in whichever
/// Steam library holds the game. Lutris, Bottles and plain Wine prefixes are checked too.
/// When several installs are found, the one whose logs were written most recently wins.
/// </summary>
public static class ProtonPaths
{
    public const string EveSteamAppId = "8500";

    private static readonly Regex LibraryPath = new(@"""path""\s+""([^""]+)""", RegexOptions.Compiled);

    /// <summary>Steam installs: native, the ~/.steam links, Flatpak and Snap.</summary>
    public static IReadOnlyList<string> SteamRoots(string home)
    {
        var candidates = new[]
        {
            Path.Combine(home, ".local", "share", "Steam"),
            Path.Combine(home, ".steam", "steam"),
            Path.Combine(home, ".steam", "root"),
            Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"),
            Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"),
        };
        return Distinct(candidates.Where(d => Directory.Exists(Path.Combine(d, "steamapps"))));
    }

    /// <summary>The root itself plus every library listed in its libraryfolders.vdf.</summary>
    public static IReadOnlyList<string> SteamLibraries(string steamRoot)
    {
        var libraries = new List<string> { steamRoot };
        var vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        try
        {
            if (File.Exists(vdf))
                foreach (Match m in LibraryPath.Matches(File.ReadAllText(vdf)))
                    libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return Distinct(libraries.Where(Directory.Exists));
    }

    /// <summary>Every existing EVE logs folder (the one holding Gamelogs/Chatlogs).</summary>
    public static IReadOnlyList<string> CandidateLogDirs(string home)
    {
        var prefixUsers = new List<string>();

        foreach (var root in SteamRoots(home))
            foreach (var lib in SteamLibraries(root))
                prefixUsers.Add(Path.Combine(lib, "steamapps", "compatdata", EveSteamAppId, "pfx", "drive_c", "users", "steamuser"));

        // Non-Steam prefixes: ~/.wine, Lutris (~/Games/<game>) and Bottles. Their Wine
        // user folder is named after the Linux user, so take every user folder present.
        var prefixes = new List<string> { Path.Combine(home, ".wine") };
        prefixes.AddRange(SafeSubdirs(Path.Combine(home, "Games")));
        prefixes.AddRange(SafeSubdirs(Path.Combine(home, ".local", "share", "bottles", "bottles")));
        foreach (var prefix in prefixes)
            prefixUsers.AddRange(SafeSubdirs(Path.Combine(prefix, "drive_c", "users")));

        var logDirs = new List<string>();
        foreach (var user in prefixUsers)
            foreach (var docs in new[] { "Documents", "My Documents" })
            {
                var logs = Path.Combine(user, docs, "EVE", "logs");
                if (Directory.Exists(Path.Combine(logs, "Gamelogs")) || Directory.Exists(Path.Combine(logs, "Chatlogs")))
                    logDirs.Add(logs);
            }
        return Distinct(logDirs);
    }

    /// <summary>The most recently active EVE logs folder, or null if none exists.</summary>
    public static string? FindEveLogsDirectory(string? home = null)
    {
        home ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return CandidateLogDirs(home)
            .OrderByDescending(LastActivity)
            .FirstOrDefault();
    }

    /// <summary>EVE creates a new log file per session, which bumps the folder's mtime.</summary>
    public static DateTime LastActivity(string logsDir)
    {
        var latest = DateTime.MinValue;
        foreach (var sub in new[] { "Gamelogs", "Chatlogs" })
        {
            var dir = Path.Combine(logsDir, sub);
            if (Directory.Exists(dir))
            {
                var t = Directory.GetLastWriteTimeUtc(dir);
                if (t > latest) latest = t;
            }
        }
        return latest;
    }

    private static IEnumerable<string> SafeSubdirs(string dir)
    {
        try { return Directory.Exists(dir) ? Directory.GetDirectories(dir) : Array.Empty<string>(); }
        catch (IOException) { return Array.Empty<string>(); }
        catch (UnauthorizedAccessException) { return Array.Empty<string>(); }
    }

    // ~/.steam/steam is usually a symlink to ~/.local/share/Steam, so compare real paths.
    private static IReadOnlyList<string> Distinct(IEnumerable<string> paths)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var p in paths)
            if (seen.Add(RealPath(p))) result.Add(p);
        return result;
    }

    private static string RealPath(string path)
    {
        try
        {
            var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
            var resolved = new DirectoryInfo(full).ResolveLinkTarget(returnFinalTarget: true);
            return resolved?.FullName ?? full;
        }
        catch (IOException) { return path; }
        catch (UnauthorizedAccessException) { return path; }
    }
}
