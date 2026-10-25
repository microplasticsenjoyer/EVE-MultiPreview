using System.Collections.Concurrent;
using System.Text;
using EveMultiPreview.Alerts;
using EveMultiPreview.Services;
using Xunit;

namespace EveMultiPreview.Core.Tests;

/// <summary>
/// Runs the shared LogMonitorService against real files on this OS: a game log and a
/// Local chat log in the formats EVE writes (UTF-8 and UTF-16 respectively), appended to
/// while the monitor runs, the way a Proton client appends to them.
/// </summary>
public sealed class LogMonitorTests : IDisposable
{
    private const string Pilot = "Test Pilot";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "evemp-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _gameLog, _chatLog;
    private readonly LogMonitorService _monitor = new();
    private readonly ConcurrentQueue<(string Character, string Type, string Severity)> _alerts = new();
    private readonly ConcurrentQueue<(string Character, string System)> _systems = new();
    private readonly ConcurrentQueue<DamageEvent> _damage = new();

    public LogMonitorTests()
    {
        var game = Directory.CreateDirectory(Path.Combine(_root, "Gamelogs")).FullName;
        var chat = Directory.CreateDirectory(Path.Combine(_root, "Chatlogs")).FullName;

        _gameLog = Path.Combine(game, "20261025_120000_90000001.txt");
        File.WriteAllText(_gameLog,
            "------------------------------------------------------------\r\n" +
            "  Gamelog\r\n" +
            $"  Listener: {Pilot}\r\n" +
            "  Session Started: 2026.10.25 12:00:00\r\n" +
            "------------------------------------------------------------\r\n",
            new UTF8Encoding(false));

        _chatLog = Path.Combine(chat, "Local_20261025_120000_90000001.txt");
        File.WriteAllText(_chatLog,
            "\r\n---------------------------------------------------------------\r\n\r\n" +
            "  Channel ID:      local\r\n" +
            "  Channel Name:    Local\r\n" +
            $"  Listener:        {Pilot}\r\n" +
            "  Session started: 2026.10.25 12:00:00\r\n" +
            "---------------------------------------------------------------\r\n\r\n" +
            "[ 2026.10.25 12:00:01 ] EVE System > Channel changed to Local : Jita\r\n",
            Encoding.Unicode);

        _monitor.AlertTriggered += (c, t, s) => _alerts.Enqueue((c, t, s));
        _monitor.SystemChanged += (c, s) => _systems.Enqueue((c, s));
        _monitor.DamageReceived += d => _damage.Enqueue(d);
    }

    /// <summary>Start, then wait for the startup backfill (Jita, from the chat log), which
    /// fires after every tracked file has had its first read, so appends from here on are
    /// treated as live lines.</summary>
    private void Start(bool pveMode = false, Dictionary<string, int>? eventCooldowns = null, int defaultCooldown = 5)
    {
        _monitor.PveMode = pveMode;
        _monitor.SetCooldown(defaultCooldown);
        if (eventCooldowns != null) _monitor.SetEventCooldowns(eventCooldowns);
        _monitor.Start(_root);
        Assert.True(WaitFor(() => _systems.Contains((Pilot, "Jita"))), "startup system backfill never arrived");
        while (_alerts.TryDequeue(out _)) { }
    }

    private void AppendGame(string body) =>
        File.AppendAllText(_gameLog, $"[ 2026.10.25 12:00:05 ] {body}\r\n", new UTF8Encoding(false));

    private void AppendChat(string body) =>
        File.AppendAllText(_chatLog, $"[ 2026.10.25 12:00:06 ] {body}\r\n", Encoding.Unicode);

    private const string PlayerHit =
        "(combat) <color=0xffcc0000><b>152</b> <color=0x77ffffff><font size=10>from</font> " +
        "<b><color=0xffffffff>Hostile Pilot[CORP](Rifter)</b><font size=10><color=0x77ffffff> - 200mm AutoCannon II - Hits";

    private const string NpcHit =
        "(combat) <color=0xffcc0000><b>87</b> <color=0x77ffffff><font size=10>from</font> " +
        "<b><color=0xffffffff>Guristas Eliminator</b><font size=10><color=0x77ffffff> - Hits";

    [Fact]
    public void PlayerDamage_RaisesCriticalAttackAlert_AndRecordsDamage()
    {
        Start();
        AppendGame(PlayerHit);

        Assert.True(WaitFor(() => _alerts.Contains((Pilot, "attack", "critical"))));
        Assert.True(WaitFor(() => _damage.Any(d => d.Amount == 152 && d.CharacterName == Pilot && !d.IsNpc)));
    }

    [Fact]
    public void PveMode_IgnoresNpcDamage_ButStillRecordsIt()
    {
        Start(pveMode: true);
        AppendGame(NpcHit);

        Assert.True(WaitFor(() => _damage.Any(d => d.Amount == 87 && d.IsNpc)));
        Thread.Sleep(500);
        Assert.DoesNotContain(_alerts, a => a.Type == "attack");
    }

    [Fact]
    public void WarpDisruptionBubble_RaisesWarpScramble()
    {
        Start();
        AppendGame("(notify) You are within a warp disruption zone. Get 5000 meters from Hostile Pilot's Rifter to warp.");

        Assert.True(WaitFor(() => _alerts.Contains((Pilot, "warp_scramble", "critical"))));
    }

    [Fact]
    public void LocalChannelChange_UpdatesSystem()
    {
        Start();
        AppendChat("EVE System > Channel changed to Local : Perimeter");

        Assert.True(WaitFor(() => _systems.Contains((Pilot, "Perimeter"))));
        Assert.True(WaitFor(() => _alerts.Contains((Pilot, "system_change", "info"))));
    }

    [Fact]
    public void OtherPlayersCannotMoveTheSystem()
    {
        Start();
        AppendChat("Some Troll > Channel changed to Local : Amarr");
        AppendChat("EVE System > Channel changed to Local : Perimeter");

        Assert.True(WaitFor(() => _systems.Contains((Pilot, "Perimeter"))));
        Assert.DoesNotContain((Pilot, "Amarr"), _systems);
    }

    /// <summary>The monitor looks cooldowns up by EVENT type. Severity-keyed settings must
    /// be expanded first (AlertCatalog.EventCooldowns), or they silently never apply.</summary>
    [Fact]
    public void ExpandedSeverityCooldowns_AreHonoured()
    {
        // Critical events: no cooldown. Fallback (anything unmatched): a full minute.
        var perEvent = AlertCatalog.EventCooldowns(new Dictionary<string, int> { ["critical"] = 0 }, 60);
        Start(eventCooldowns: perEvent, defaultCooldown: 60);

        AppendGame(PlayerHit);
        Assert.True(WaitFor(() => _alerts.Count(a => a.Type == "attack") >= 1));
        AppendGame(PlayerHit);
        Assert.True(WaitFor(() => _alerts.Count(a => a.Type == "attack") >= 2), "second hit was swallowed by a cooldown");
    }

    [Fact]
    public void SeverityKeyedCooldowns_PassedDirectly_FallBackToDefault()
    {
        // Documents the trap the Windows App falls into: these keys never match an event.
        Start(eventCooldowns: new Dictionary<string, int> { ["critical"] = 0 }, defaultCooldown: 60);

        AppendGame(PlayerHit);
        Assert.True(WaitFor(() => _alerts.Count(a => a.Type == "attack") >= 1));
        AppendGame(PlayerHit);
        Thread.Sleep(800);
        Assert.Equal(1, _alerts.Count(a => a.Type == "attack"));
    }

    private static bool WaitFor(Func<bool> condition, int timeoutMs = 10_000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition()) return true;
            Thread.Sleep(25);
        }
        return condition();
    }

    public void Dispose()
    {
        _monitor.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }
}
