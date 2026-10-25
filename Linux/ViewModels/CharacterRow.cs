using System.ComponentModel;
using System.Runtime.CompilerServices;
using EveMultiPreview.Services;

namespace EveMultiPreview.Linux.ViewModels;

/// <summary>One line of the Characters table, refreshed in place once a second.</summary>
public sealed class CharacterRow : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public CharacterRow(string name) => Name = name;

    public string Name { get; }

    private string _system = "", _lastSeen = "", _dmgIn = "", _dmgOut = "", _reps = "", _mining = "", _isk = "", _alerts = "";
    public string System { get => _system; set => Set(ref _system, value); }
    public string LastSeen { get => _lastSeen; set => Set(ref _lastSeen, value); }
    public string DmgIn { get => _dmgIn; set => Set(ref _dmgIn, value); }
    public string DmgOut { get => _dmgOut; set => Set(ref _dmgOut, value); }
    public string Reps { get => _reps; set => Set(ref _reps, value); }
    public string Mining { get => _mining; set => Set(ref _mining, value); }
    public string Isk { get => _isk; set => Set(ref _isk, value); }
    public string Alerts { get => _alerts; set => Set(ref _alerts, value); }

    /// <summary>Copy the latest state and 30-second stat windows into the row.</summary>
    public void Refresh(CharacterState state, CharacterStatSnapshot s, DateTime now)
    {
        lock (state)
        {
            System = state.System;
            LastSeen = Ago(now - state.LastActivity);
            Alerts = state.AlertCount == 0 ? "" : state.AlertCount.ToString();
        }
        DmgIn = Rate(s.IncomingDps);
        DmgOut = Rate(s.Dps);
        Reps = Rate(s.ArmorRepPerSec + s.ShieldRepPerSec);
        Mining = Rate(s.OreMiningRate + s.GasMiningRate + s.IceMiningRate);
        // Session total: the shared BountyRate needs 60 s of ticks inside a 30 s window,
        // so it always reads 0 (an upstream StatTrackerService bug).
        Isk = Rate(s.BountySession);
    }

    private static string Rate(double v) => v <= 0 ? "" : StatTrackerService.FormatNumber(v);

    private static string Ago(TimeSpan t) =>
        t.TotalSeconds < 60 ? "now"
        : t.TotalMinutes < 60 ? $"{(int)t.TotalMinutes}m ago"
        : t.TotalHours < 24 ? $"{(int)t.TotalHours}h ago"
        : $"{(int)t.TotalDays}d ago";

    private void Set(ref string field, string value, [CallerMemberName] string? name = null)
    {
        if (field == value) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
