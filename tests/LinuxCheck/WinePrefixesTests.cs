using EveMultiPreview.Linux;
using EveMultiPreview.Models;

namespace EveMultiPreview.LinuxChecks;

/// <summary>Linux/WinePrefixes.cs over home folders laid out as Steam, Lutris, Bottles and Wine lay them out.</summary>
public sealed class WinePrefixesTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "evemp-prefixes-" + Guid.NewGuid().ToString("N"));
    private string Home => Path.Combine(_tmp, "home");
    private string Steam => Path.Combine(Home, ".local/share/Steam");

    public WinePrefixesTests() => Directory.CreateDirectory(Home);

    public void Dispose()
    {
        try { Directory.Delete(_tmp, recursive: true); } catch (IOException) { }
    }

    private static string ProtonUser(string library) => Path.Combine(library, "steamapps/compatdata/8500/pfx/drive_c/users/steamuser");

    /// <summary>A profile folder with EVE's logs, last written <paramref name="daysAgo"/> days ago.</summary>
    private static string MakeLogs(string user, int daysAgo = 0)
    {
        foreach (var sub in new[] { "Chatlogs", "Gamelogs" })
        {
            var dir = Directory.CreateDirectory(Path.Combine(WinePrefixes.LogFolder(user), sub));
            dir.LastWriteTimeUtc = DateTime.UtcNow.AddDays(-daysAgo);
        }
        return WinePrefixes.LogFolder(user);
    }

    private void MakeLibraries(params string[] libraries)
    {
        Directory.CreateDirectory(Path.Combine(Steam, "steamapps"));
        var entries = libraries.Prepend(Steam).Select((l, i) =>
            $"\t\"{i}\"\n\t{{\n\t\t\"path\"\t\t\"{l.Replace("\\", "\\\\")}\"\n\t\t\"apps\"\n\t\t{{\n\t\t\t\"8500\"\t\t\"1\"\n\t\t}}\n\t}}\n");
        File.WriteAllText(Path.Combine(Steam, "steamapps/libraryfolders.vdf"), "\"libraryfolders\"\n{\n" + string.Concat(entries) + "}\n");
    }

    // GetFullPath on both sides: CI runs these on Windows, where the same folder can be written with / or \.
    private (string Chat, string Game) Found(AppSettings? s = null)
    {
        var (chat, game) = EveLogs.Folders(s ?? new AppSettings(), Home);
        return (chat.Length > 0 ? Path.GetFullPath(chat) : "", game.Length > 0 ? Path.GetFullPath(game) : "");
    }

    private static (string, string) In(string logs) => (Path.GetFullPath(Path.Combine(logs, "Chatlogs")), Path.GetFullPath(Path.Combine(logs, "Gamelogs")));

    [Fact]
    public void NothingInstalled_FindsNothing() => Assert.Equal(("", ""), Found());

    [Theory]
    [InlineData(".local/share/Steam/steamapps/compatdata/8500/pfx/drive_c/users/steamuser")]
    [InlineData(".var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/compatdata/8500/pfx/drive_c/users/steamuser")]
    [InlineData("snap/steam/common/.local/share/Steam/steamapps/compatdata/8500/pfx/drive_c/users/steamuser")]
    [InlineData("Games/eve-online/drive_c/users/me")]
    [InlineData(".local/share/bottles/bottles/EVE/drive_c/users/me")]
    [InlineData(".var/app/com.usebottles.bottles/data/bottles/bottles/EVE/drive_c/users/me")]
    [InlineData(".wine/drive_c/users/me")]
    public void EachKindOfInstallIsFound(string user) => Assert.Equal(In(MakeLogs(Path.Combine(Home, user))), Found());

    [Fact]
    public void ASteamLibraryOnAnotherDriveIsFound()
    {
        var library = Path.Combine(_tmp, "mnt", "My Games", "SteamLibrary");
        MakeLibraries(library);
        Assert.Equal(In(MakeLogs(ProtonUser(library))), Found());
    }

    [Fact]
    public void TheInstallPlayedLastWins_ForTheLogsAndForEvesSettings()
    {
        MakeLogs(ProtonUser(Steam), daysAgo: 30);
        var lutris = Path.Combine(Home, "Games/eve-online/drive_c/users/me");
        Assert.Equal(In(MakeLogs(lutris)), Found());
        Assert.StartsWith(Path.GetFullPath(lutris), Path.GetFullPath(EveLogs.ProtonSettingsRoots(Home).First()));
    }

    [Fact]
    public void AFolderChosenInTheSettingsWins()
    {
        MakeLogs(ProtonUser(Steam));
        var (chat, game) = In(MakeLogs(Path.Combine(_tmp, "elsewhere"), daysAgo: 90));
        Assert.Equal((chat, game), Found(new AppSettings { ChatLogDirectory = chat, GameLogDirectory = game }));
    }

    [Fact]
    public void TheSteamLinkDoesNotListAProfileTwice()
    {
        if (OperatingSystem.IsWindows()) return;   // making a link needs a right there
        MakeLogs(ProtonUser(Steam));
        Directory.CreateDirectory(Path.Combine(Home, ".steam"));
        Directory.CreateSymbolicLink(Path.Combine(Home, ".steam/steam"), Steam);
        Assert.Single(EveLogs.LogRoots(Home), Directory.Exists);
    }
}
