using System.Collections.Concurrent;
using EveMultiPreview.Alerts;
using EveMultiPreview.Linux.Services;
using EveMultiPreview.Models;
using EveMultiPreview.Proton;
using EveMultiPreview.Services;

namespace EveMultiPreview.Linux;

/// <summary>Live state for one character, built from log events.</summary>
public sealed class CharacterState
{
    public required string Name { get; init; }
    public string System { get; set; } = "";
    public DateTime LastActivity { get; set; }
    public int AlertCount { get; set; }
}

/// <summary>
/// Composition root: owns the shared settings, log monitor and stat tracker, and the
/// Linux-side alert dispatch. Wires the monitor exactly as the Windows App does, minus
/// thumbnails. UI-agnostic; events fire on the log monitor thread.
/// </summary>
public sealed class AppHost : IDisposable
{
    public SettingsService Settings { get; }
    public LinuxSettings Linux { get; }
    public StatTrackerService Stats { get; } = new();
    public AlertDispatcher Alerts { get; }
    public DesktopNotifier Notifier { get; }
    public SoundPlayer Sound { get; } = new();

    public ConcurrentDictionary<string, CharacterState> Characters { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The logs folder being watched, or null when none was found.</summary>
    public string? LogDirectory { get; private set; }
    public bool LogDirectoryAutoDetected { get; private set; }

    public event Action<CharacterState>? CharacterChanged;

    private LogMonitorService? _monitor;
    private readonly Action<Action> _post;

    /// <param name="post">Where alert handling runs (the UI thread in the app);
    /// inline when omitted.</param>
    public AppHost(Action<Action>? post = null)
    {
        _post = post ?? (action => action());
        Directory.CreateDirectory(LinuxPaths.ConfigDir);
        bool firstRun = !File.Exists(LinuxPaths.SettingsFile);
        Settings = new SettingsService(LinuxPaths.SettingsFile);
        Settings.Load();
        if (firstRun)
        {
            // Alerts are the whole point of the companion, so ship them audible: the
            // desktop sound theme covers critical/warning events until files are chosen.
            Settings.Settings.EnableAlertSounds = true;
            Settings.Save();
        }
        // LogMonitorService reads this map on its own thread. With every event present
        // up front, a toggle in Settings only overwrites a value and never resizes the
        // dictionary under a concurrent read. A missing key already meant "enabled".
        foreach (var e in AlertCatalog.All)
            Settings.Settings.EnabledAlertTypes.TryAdd(e.Type, true);

        Linux = LinuxSettings.Load(LinuxPaths.LinuxSettingsFile);
        Notifier = new DesktopNotifier(ExtractIcon());
        Alerts = new AlertDispatcher(() => Settings.Settings, Linux, Notifier, Sound);
        Autostart.RefreshPath();
    }

    public void Start()
    {
        var s = Settings.Settings;
        Stats.SetCsvLogging(s.StatLoggingEnabled, s.StatLogDirectory, s.StatLogRetentionDays);
        StartMonitor();
    }

    /// <summary>(Re)start the log monitor against the configured or detected folder.</summary>
    public void StartMonitor()
    {
        _monitor?.Dispose();
        _monitor = null;

        var overrideDir = Linux.LogDirectoryOverride;
        LogDirectoryAutoDetected = string.IsNullOrWhiteSpace(overrideDir);
        LogDirectory = LogDirectoryAutoDetected ? ProtonPaths.FindEveLogsDirectory()
                     : Directory.Exists(overrideDir) ? overrideDir : null;
        if (LogDirectory == null) return;

        var s = Settings.Settings;
        var monitor = new LogMonitorService();
        monitor.SetSettings(s);
        ApplyAlertSettings(monitor);

        monitor.DamageReceived += d => { Stats.RecordDamage(d.CharacterName, d.Amount, true, d.IsNpc, damageType: d.Type); Touch(d.CharacterName); };
        monitor.DamageDealt += d => { Stats.RecordDamage(d.CharacterName, d.Amount, false, d.IsNpc); Touch(d.CharacterName); };
        monitor.MiningYield += m => { Stats.RecordMining(m.CharacterName, m.Amount, m.MineType); Touch(m.CharacterName); };
        monitor.RepairReceived += r => { Stats.RecordRepair(r.CharacterName, r.Amount, r.IsIncoming, r.RepairType); Touch(r.CharacterName); };
        monitor.BountyReceived += b => { Stats.RecordBounty(b.CharacterName, b.Amount); Touch(b.CharacterName); };
        monitor.SystemChanged += (character, system) => Update(character, c => c.System = system);
        monitor.AlertTriggered += (character, type, severity) =>
        {
            // Lines without a parsable header resolve to "Unknown"; there is no client
            // to point at, so don't alert on them (the Windows app drops them too).
            if (character == "Unknown") return;
            var state = Update(character, c => c.AlertCount++);
            _post(() => Alerts.Handle(character, type, severity, state.System));
        };

        // Chat and game log folders inside the prefix; the shared settings' own
        // directory fields hold Windows paths and are left alone.
        monitor.Start(LogDirectory, chatEnabled: s.EnableChatLogMonitoring, gameEnabled: s.EnableGameLogMonitoring);
        _monitor = monitor;
    }

    /// <summary>Push alert settings to the running monitor after an edit.</summary>
    public void ApplyAlertSettings() { if (_monitor != null) ApplyAlertSettings(_monitor); }

    private void ApplyAlertSettings(LogMonitorService monitor)
    {
        var s = Settings.Settings;
        monitor.PveMode = s.PveMode;
        monitor.SetEnabledAlertTypes(s.EnabledAlertTypes);
        // Expanded per event: the monitor looks cooldowns up by event type, so the
        // severity-keyed values the settings store would otherwise never match.
        monitor.SetCooldown(s.AlertCooldown);
        monitor.SetEventCooldowns(AlertCatalog.EventCooldowns(s.SeverityCooldowns, s.AlertCooldown));
    }

    /// <summary>Fire a fake alert through the normal path, to check sound/notifications.</summary>
    public void TestAlert(string type)
    {
        var info = AlertCatalog.Find(type) ?? AlertCatalog.All[0];
        Alerts.Handle("Test Pilot", info.Type, info.Severity, "Jita");
    }

    private void Touch(string character) => Update(character, _ => { });

    private CharacterState Update(string character, Action<CharacterState> change)
    {
        var state = Characters.GetOrAdd(character, n => new CharacterState { Name = n });
        lock (state)
        {
            change(state);
            state.LastActivity = DateTime.Now;
        }
        CharacterChanged?.Invoke(state);
        return state;
    }

    /// <summary>notify-send wants an icon file path; the icon ships as an Avalonia
    /// resource, so copy it to the cache dir once.</summary>
    private static string ExtractIcon()
    {
        var path = Path.Combine(LinuxPaths.CacheDir, "icon.png");
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(LinuxPaths.CacheDir);
                using var src = Avalonia.Platform.AssetLoader.Open(new Uri("avares://eve-multipreview/Assets/icon.png"));
                using var dst = File.Create(path);
                src.CopyTo(dst);
            }
        }
        catch (Exception ex) { Console.Error.WriteLine($"[Icon] {ex.Message}"); }
        return path;
    }

    public void Dispose()
    {
        _monitor?.Dispose();
        Settings.Save();
        Settings.Dispose();
        Linux.Save(LinuxPaths.LinuxSettingsFile);
    }
}
