using EveMultiPreview.Linux;
using EveMultiPreview.Services;

namespace EveMultiPreview.LinuxChecks;

/// <summary>Linux/Shims/StartWithWindows.cs: the autostart entry behind "Start when you log in".</summary>
public sealed class StartAtLoginTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "evemp-autostart-" + Guid.NewGuid().ToString("N"));
    private string Entry => Path.Combine(_dir, "autostart", StartWithWindows.FileName);

    public void Dispose()
    {
        LocalizationService.SetLanguage("en");
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void TheSwitchWritesAndRemovesTheEntry()
    {
        Assert.False(StartWithWindows.IsEnabled(Entry));
        StartWithWindows.Set(Entry, true, "/opt/eve-multipreview/eve-multipreview");
        Assert.True(StartWithWindows.IsEnabled(Entry));
        var lines = File.ReadAllLines(Entry);
        Assert.Equal("[Desktop Entry]", lines[0]);
        Assert.Contains("Exec=\"/opt/eve-multipreview/eve-multipreview\"", lines);
        StartWithWindows.Set(Entry, false, null);
        Assert.False(File.Exists(Entry));
        StartWithWindows.Set(Entry, false, null);   // off twice is no error
    }

    [Theory]
    [InlineData("Hidden=true")]
    [InlineData("X-GNOME-Autostart-enabled=false")]
    public void AnEntryTheDesktopTurnedOffReadsOff_AndStaysOff(string line)
    {
        StartWithWindows.Set(Entry, true, "/old/eve-multipreview");
        File.AppendAllText(Entry, line + "\n");
        Assert.False(StartWithWindows.IsEnabled(Entry));
        StartWithWindows.RefreshPath(Entry, "/new/eve-multipreview");
        Assert.Contains("/old/", File.ReadAllText(Entry));
    }

    [Fact]
    public void AMovedProgramIsFollowed_AndNoEntryIsMadeForOneThatIsOff()
    {
        StartWithWindows.RefreshPath(Entry, "/new/eve-multipreview");
        Assert.False(File.Exists(Entry));
        StartWithWindows.Set(Entry, true, "/old/eve-multipreview");
        StartWithWindows.RefreshPath(Entry, "/new/eve-multipreview");
        Assert.Contains("Exec=\"/new/eve-multipreview\"", File.ReadAllLines(Entry));
    }

    [Fact]
    public void ThePathIsQuotedAsTheDesktopEntrySpecificationSays() =>
        Assert.Equal("Exec=\"/home/me/My Games/100%%/\\\\$a\\\\\\\\b/eve\"", StartWithWindows.ExecLine("/home/me/My Games/100%/$a\\b/eve"));

    [Fact]
    public void TheCardIsShown_InLinuxWordsInEveryLanguage()
    {
        foreach (var id in new[] { "home.startWithWindows", "app.general.startWithWindows" })
        {
            Assert.True(LinuxSupport.Shows(id));
            foreach (var key in new[] { "L.S." + id, "L.S." + id + ".Desc" })
                foreach (var code in new[] { "en", "de", "fr", "es", "it", "ru", "zh", "ja", "ko" })
                {
                    LocalizationService.SetLanguage(code);
                    var text = LocalizationService.Str(LinuxSupport.Key(key), "");
                    Assert.NotEqual("", text);
                    Assert.DoesNotContain("Windows", text);
                }
        }
    }
}
