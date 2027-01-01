using System.Text.RegularExpressions;

namespace EveMultiPreview.Linux;

/// <summary>The Windows profile folders (drive_c/users/&lt;name&gt;) EVE may run in on Linux: Steam's Proton folder for app 8500
/// in every Steam library, and Lutris, Bottles and plain Wine prefixes. Only folders are listed here; nothing in a prefix is
/// written.</summary>
public static class WinePrefixes
{
    /// <summary>The profile Proton makes for EVE (Steam app 8500), in the Steam library the game is in.</summary>
    private const string ProtonUser = "steamapps/compatdata/8500/pfx/drive_c/users/steamuser";

    private static readonly Regex LibraryPath = new("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);

    /// <summary>Steam's own folders: the usual one, the ~/.steam link, Flatpak and Snap. Whether they exist is not asked.</summary>
    public static IEnumerable<string> SteamRoots(string home) => new[]
    {
        Path.Combine(home, ".local/share/Steam"),
        Path.Combine(home, ".steam/steam"),
        Path.Combine(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam"),
        Path.Combine(home, "snap/steam/common/.local/share/Steam"),
    };

    /// <summary>The Steam folder itself, then the libraries its libraryfolders.vdf lists (games on another drive: Proton keeps
    /// a game's Windows profile in the library the game is in).</summary>
    public static IEnumerable<string> SteamLibraries(string steam)
    {
        yield return steam;
        string text;
        try { text = File.ReadAllText(Path.Combine(steam, "steamapps/libraryfolders.vdf")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { yield break; }
        foreach (Match m in LibraryPath.Matches(text))
            yield return Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1");
    }

    /// <summary>Every profile folder EVE may use, the one whose EVE logs were written last first (an install the player left
    /// behind never hides the one they play), then those without logs, Steam's before the others. One reached by two paths
    /// (~/.steam/steam is a link) is listed once.</summary>
    public static IReadOnlyList<string> UserFolders(string home)
    {
        var users = SteamRoots(home).SelectMany(SteamLibraries)
            .Select(library => Path.Combine(library, ProtonUser)).ToList();
        // Outside Steam the profile carries the Linux user's name, or another one: every folder there is taken.
        var prefixes = SubFolders(Path.Combine(home, "Games"))   // Lutris
            .Concat(SubFolders(Path.Combine(home, ".local/share/bottles/bottles")))
            .Concat(SubFolders(Path.Combine(home, ".var/app/com.usebottles.bottles/data/bottles/bottles")))
            .Append(Path.Combine(home, ".wine"));
        users.AddRange(prefixes.SelectMany(prefix => SubFolders(Path.Combine(prefix, "drive_c/users"))));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        return users.Where(u => seen.Add(RealPath(u))).OrderByDescending(u => LastWritten(LogFolder(u))).ToList();
    }

    /// <summary>EVE's log folder in a profile folder (the one that holds Chatlogs and Gamelogs), whether it exists or not.</summary>
    public static string LogFolder(string user) => Path.Combine(user, "Documents/EVE/logs");

    /// <summary>When EVE last started a log there: a new file, one per client start, moves its folder's time on.</summary>
    private static DateTime LastWritten(string logs)
    {
        var last = DateTime.MinValue;
        foreach (var sub in new[] { "Chatlogs", "Gamelogs" })
        {
            var dir = new DirectoryInfo(Path.Combine(logs, sub));
            try { if (dir.Exists && dir.LastWriteTimeUtc > last) last = dir.LastWriteTimeUtc; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return last;
    }

    private static string[] SubFolders(string dir)
    {
        try { return Directory.Exists(dir) ? Directory.GetDirectories(dir).Order(StringComparer.Ordinal).ToArray() : Array.Empty<string>(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
    }

    /// <summary>The path with every link on the way followed (a link may be any folder of it, as ~/.steam/steam is).</summary>
    private static string RealPath(string path)
    {
        var full = Path.GetFullPath(path);
        var real = Path.GetPathRoot(full) ?? "";
        try
        {
            foreach (var part in full[real.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                real = Path.Combine(real, part);
                if (new DirectoryInfo(real).ResolveLinkTarget(returnFinalTarget: true) is { } target) real = target.FullName;
            }
            return real;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return full; }
    }
}
