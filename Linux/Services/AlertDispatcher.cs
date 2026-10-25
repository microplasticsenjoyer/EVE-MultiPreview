using System.Collections.Concurrent;
using EveMultiPreview.Alerts;
using EveMultiPreview.Models;

namespace EveMultiPreview.Linux.Services;

public sealed record AlertRecord(DateTime Time, string Character, string Type, string Severity, string System)
{
    public string DisplayName => AlertCatalog.DisplayName(Type);
}

/// <summary>
/// What happens once LogMonitorService decides an alert fired: record it, show a desktop
/// notification and play a sound. Mirrors the Windows App.PlayAlertSound / tray-notify
/// rules and reads the same AppSettings fields, so a config behaves the same on both.
/// </summary>
public sealed class AlertDispatcher
{
    private readonly Func<AppSettings> _settings;
    private readonly LinuxSettings _linux;
    private readonly DesktopNotifier _notifier;
    private readonly SoundPlayer _sound;
    private readonly ConcurrentDictionary<string, DateTime> _soundCooldowns = new();

    /// <summary>Raised on the thread that reported the alert (the log monitor's).</summary>
    public event Action<AlertRecord>? AlertRaised;

    public bool Paused { get; set; }

    public AlertDispatcher(Func<AppSettings> settings, LinuxSettings linux, DesktopNotifier notifier, SoundPlayer sound)
    {
        _settings = settings;
        _linux = linux;
        _notifier = notifier;
        _sound = sound;
    }

    public void Handle(string character, string type, string severity, string system)
    {
        if (Paused) return;
        var record = new AlertRecord(DateTime.Now, character, type, severity, system);
        AlertRaised?.Invoke(record);

        var s = _settings();
        if (s.SeverityTrayNotify.TryGetValue(severity, out var notify) && notify)
        {
            string summary = $"{record.DisplayName} — {character}";
            string body = string.IsNullOrEmpty(system) ? "" : $"in {system}";
            string urgency = severity switch { "critical" => "critical", "warning" => "normal", _ => "low" };
            _notifier.Show(summary, body, urgency, Math.Max(1, s.AlertToastDuration) * 1000);
        }

        PlaySound(character, type, severity, s);
    }

    private void PlaySound(string character, string type, string severity, AppSettings s)
    {
        if (!s.EnableAlertSounds) return;

        // Per-character per-event cooldown, as on Windows: five clients depleting the
        // same rock each get their sound; one client repeating itself is coalesced.
        string key = $"{character}_{type}";
        int cooldown = s.SoundCooldowns.GetValueOrDefault(type, 0);
        if (cooldown > 0 && _soundCooldowns.TryGetValue(key, out var last)
            && (DateTime.Now - last).TotalSeconds < cooldown)
            return;

        string? file = s.AlertSounds.TryGetValue(type, out var f) && !string.IsNullOrEmpty(f) ? f
                     : !string.IsNullOrEmpty(s.AlertSoundFile) ? s.AlertSoundFile
                     : _linux.UseThemeSounds ? SoundPlayer.ThemeSound(severity)
                     : null;
        if (file == null || !File.Exists(file)) return;

        _soundCooldowns[key] = DateTime.Now;
        _sound.Play(file, s.AlertSoundVolume);
    }
}
