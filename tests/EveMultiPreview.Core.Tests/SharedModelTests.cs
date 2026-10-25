using System.Text.RegularExpressions;
using EveMultiPreview.Alerts;
using EveMultiPreview.Services;
using Xunit;

namespace EveMultiPreview.Core.Tests;

public sealed class SharedModelTests
{
    /// <summary>Settings round-trip through the AHK-format converter, which silently drops
    /// any field it does not map. Covers every field the Linux companion edits.</summary>
    [Fact]
    public void SettingsTheLinuxCompanionEdits_SurviveSaveAndLoad()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "evemp-settings-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            var path = Path.Combine(dir, "EVE MultiPreview.json");
            var first = new SettingsService(path);
            first.Load();
            var s = first.Settings;
            s.EnableAlertSounds = true;
            s.AlertSoundVolume = 37;
            s.PveMode = true;
            s.EnabledAlertTypes["decloak"] = false;
            s.AlertSounds["attack"] = "/home/me/sounds/attack.ogg";
            s.SeverityTrayNotify["warning"] = true;
            s.SeverityCooldowns["critical"] = 9;
            first.Save();

            var second = new SettingsService(path);
            second.Load();
            var r = second.Settings;
            Assert.True(r.EnableAlertSounds);
            Assert.Equal(37, r.AlertSoundVolume);
            Assert.True(r.PveMode);
            Assert.False(r.EnabledAlertTypes["decloak"]);
            Assert.Equal("/home/me/sounds/attack.ogg", r.AlertSounds["attack"]);
            Assert.True(r.SeverityTrayNotify["warning"]);
            Assert.Equal(9, r.SeverityCooldowns["critical"]);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    /// <summary>AlertCatalog must list exactly the events LogMonitorService raises, with
    /// the same severities, so upstream adding an event fails here instead of being
    /// missing from the Linux settings and cooldowns.</summary>
    [Fact]
    public void AlertCatalog_MatchesEveryTriggerAlertCall()
    {
        var source = File.ReadAllText(RepoFile("Services", "LogMonitorService.cs"));
        var raised = Regex.Matches(source, @"TriggerAlert\(character, ""([a-z_]+)"", ""([a-z]+)""\)")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value))
            .ToHashSet();

        Assert.NotEmpty(raised);
        Assert.Equal(raised.OrderBy(x => x), AlertCatalog.All.Select(e => (e.Type, e.Severity)).OrderBy(x => x));
    }

    /// <summary>Names match the Windows Alert Hub's English fallbacks.</summary>
    [Fact]
    public void AlertCatalog_NamesMatchWindowsAlertHub()
    {
        var source = File.ReadAllText(RepoFile("Views", "AlertHub.cs"));
        var windows = Regex.Matches(source, @"""([a-z_]+)"" => ""([^""]+)""")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

        foreach (var e in AlertCatalog.All)
            Assert.Equal(windows[e.Type], e.DisplayName);
    }

    [Fact]
    public void EventCooldowns_ExpandSeverityToEveryEvent()
    {
        var map = AlertCatalog.EventCooldowns(new Dictionary<string, int> { ["critical"] = 3, ["warning"] = 20 }, 7);
        Assert.Equal(3, map["warp_scramble"]);
        Assert.Equal(20, map["fleet_invite"]);
        Assert.Equal(7, map["system_change"]);   // info not configured → fallback
        Assert.Equal(AlertCatalog.All.Count, map.Count);
    }

    private static string RepoFile(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException(Path.Combine(parts));
    }
}
