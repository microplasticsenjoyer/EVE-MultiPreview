using EveMultiPreview.Proton;
using Xunit;

namespace EveMultiPreview.Core.Tests;

/// <summary>Builds fake home directories laid out like real Steam / Wine installs.</summary>
public sealed class ProtonPathsTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "evemp-proton-" + Guid.NewGuid().ToString("N"));
    private string Home => Path.Combine(_tmp, "home");

    private static string ProtonLogs(string library) =>
        Path.Combine(library, "steamapps", "compatdata", "8500", "pfx", "drive_c", "users", "steamuser", "Documents", "EVE", "logs");

    private static string MakeLogs(string logsDir)
    {
        Directory.CreateDirectory(Path.Combine(logsDir, "Gamelogs"));
        Directory.CreateDirectory(Path.Combine(logsDir, "Chatlogs"));
        return logsDir;
    }

    private string MakeSteam(string root, params string[] extraLibraries)
    {
        Directory.CreateDirectory(Path.Combine(root, "steamapps"));
        var vdf = "\"libraryfolders\"\n{\n";
        var all = new[] { root }.Concat(extraLibraries).ToArray();
        for (int i = 0; i < all.Length; i++)
            vdf += $"\t\"{i}\"\n\t{{\n\t\t\"path\"\t\t\"{all[i]}\"\n\t\t\"apps\"\n\t\t{{\n\t\t\t\"8500\"\t\t\"12345\"\n\t\t}}\n\t}}\n";
        File.WriteAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf"), vdf + "}\n");
        return root;
    }

    [Fact]
    public void NoInstall_ReturnsNull()
    {
        Directory.CreateDirectory(Home);
        Assert.Null(ProtonPaths.FindEveLogsDirectory(Home));
    }

    [Fact]
    public void FindsProtonPrefix_InDefaultSteamLibrary()
    {
        var steam = MakeSteam(Path.Combine(Home, ".local", "share", "Steam"));
        var logs = MakeLogs(ProtonLogs(steam));
        Assert.Equal(logs, ProtonPaths.FindEveLogsDirectory(Home));
    }

    [Fact]
    public void FindsProtonPrefix_InSecondaryLibraryFromVdf()
    {
        var library = Path.Combine(_tmp, "mnt", "games", "SteamLibrary");
        Directory.CreateDirectory(Path.Combine(library, "steamapps"));
        MakeSteam(Path.Combine(Home, ".local", "share", "Steam"), library);
        var logs = MakeLogs(ProtonLogs(library));
        Assert.Equal(logs, ProtonPaths.FindEveLogsDirectory(Home));
    }

    [Fact]
    public void FindsFlatpakSteam()
    {
        var steam = MakeSteam(Path.Combine(Home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"));
        var logs = MakeLogs(ProtonLogs(steam));
        Assert.Equal(logs, ProtonPaths.FindEveLogsDirectory(Home));
    }

    [Fact]
    public void SteamSymlink_DoesNotDuplicateCandidates()
    {
        var steam = MakeSteam(Path.Combine(Home, ".local", "share", "Steam"));
        MakeLogs(ProtonLogs(steam));
        Directory.CreateDirectory(Path.Combine(Home, ".steam"));
        Directory.CreateSymbolicLink(Path.Combine(Home, ".steam", "steam"), steam);

        Assert.Single(ProtonPaths.CandidateLogDirs(Home));
    }

    [Fact]
    public void MostRecentlyActiveInstall_Wins()
    {
        var steam = MakeSteam(Path.Combine(Home, ".local", "share", "Steam"));
        var proton = MakeLogs(ProtonLogs(steam));
        var wine = MakeLogs(Path.Combine(Home, ".wine", "drive_c", "users", "me", "Documents", "EVE", "logs"));

        var old = DateTime.UtcNow.AddDays(-3);
        foreach (var sub in new[] { "Gamelogs", "Chatlogs" })
            Directory.SetLastWriteTimeUtc(Path.Combine(proton, sub), old);

        Assert.Equal(2, ProtonPaths.CandidateLogDirs(Home).Count);
        Assert.Equal(wine, ProtonPaths.FindEveLogsDirectory(Home));
    }

    [Fact]
    public void FindsLutrisPrefix()
    {
        var logs = MakeLogs(Path.Combine(Home, "Games", "eve-online", "drive_c", "users", "me", "Documents", "EVE", "logs"));
        Assert.Equal(logs, ProtonPaths.FindEveLogsDirectory(Home));
    }

    public void Dispose()
    {
        try { Directory.Delete(_tmp, recursive: true); } catch (IOException) { }
    }
}
