using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using EveMultiPreview.Alerts;
using EveMultiPreview.Linux.Services;
using EveMultiPreview.Linux.ViewModels;

namespace EveMultiPreview.Linux.Views;

public partial class MainWindow : Window
{
    private readonly AppHost _host;
    private readonly ObservableCollection<CharacterRow> _rows = new();
    private readonly Dictionary<string, CharacterRow> _rowsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly ObservableCollection<AlertRecord> _alerts = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _clientCount, _tick;
    private bool _quitting, _syncingPause;
    private TextBlock? _logStatus;

    private const int MaxHistory = 500;

    // Column widths shared by the Characters header and every row.
    private static readonly (string Header, double Width)[] Columns =
    {
        ("Character", 190), ("System", 130), ("Last seen", 80), ("Dmg in/s", 80), ("Dmg out/s", 80),
        ("Reps/s", 75), ("Mined/h", 80), ("Bounties", 90), ("Alerts", 55),
    };

    public event Action<bool>? PauseChanged;
    public event Action? QuitRequested;

    // Parameterless constructor for the XAML previewer only.
    public MainWindow() : this(null!) { }

    public MainWindow(AppHost host)
    {
        _host = host;
        InitializeComponent();
        Title = $"EVE MultiPreview {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)} — Linux companion";
        if (host == null) return;

        BuildCharactersTab();
        BuildAlertsTab();
        BuildSettingsTab();

        _host.Alerts.AlertRaised += a => Dispatcher.UIThread.Post(() => AddAlert(a));
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();

        Closing += (_, e) =>
        {
            // Quit (tray or window) and logout must close for real, never hide.
            if (_quitting || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown) return;
            if (_host.Linux.CloseToTray) { e.Cancel = true; Hide(); }
            else { _quitting = true; QuitRequested?.Invoke(); }
        };
    }

    /// <summary>Called before the app shuts down so closing the window is not turned
    /// into hide-to-tray.</summary>
    public void PrepareToQuit() => _quitting = true;

    // ── Characters ───────────────────────────────────────────────────

    private void BuildCharactersTab()
    {
        ApplyColumns(CharacterHeader);
        for (int i = 0; i < Columns.Length; i++)
            CharacterHeader.Children.Add(Cell(new TextBlock { Text = Columns[i].Header, FontWeight = FontWeight.SemiBold, Opacity = 0.75 }, i));

        CharacterList.ItemsSource = _rows;
        CharacterList.ItemTemplate = new FuncDataTemplate<CharacterRow>((_, _) =>
        {
            var grid = new Grid { Margin = new Thickness(0, 3) };
            ApplyColumns(grid);
            string[] props =
            {
                nameof(CharacterRow.Name), nameof(CharacterRow.System), nameof(CharacterRow.LastSeen),
                nameof(CharacterRow.DmgIn), nameof(CharacterRow.DmgOut), nameof(CharacterRow.Reps),
                nameof(CharacterRow.Mining), nameof(CharacterRow.Isk), nameof(CharacterRow.Alerts),
            };
            for (int i = 0; i < props.Length; i++)
            {
                var tb = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
                tb.Bind(TextBlock.TextProperty, new Binding(props[i]));
                if (i == 0) tb.FontWeight = FontWeight.SemiBold;
                grid.Children.Add(Cell(tb, i));
            }
            return grid;
        });
    }

    private static void ApplyColumns(Grid grid)
    {
        foreach (var (_, width) in Columns)
            grid.ColumnDefinitions.Add(new ColumnDefinition(width, GridUnitType.Pixel));
    }

    private static Control Cell(Control c, int column)
    {
        Grid.SetColumn(c, column);
        return c;
    }

    private void OnTick()
    {
        var now = DateTime.Now;
        foreach (var state in _host.Characters.Values)
        {
            if (!_rowsByName.TryGetValue(state.Name, out var row))
            {
                row = new CharacterRow(state.Name);
                _rowsByName[state.Name] = row;
                int at = 0;
                while (at < _rows.Count && string.Compare(_rows[at].Name, row.Name, StringComparison.OrdinalIgnoreCase) < 0) at++;
                _rows.Insert(at, row);
            }
            row.Refresh(state, _host.Stats.GetSnapshot(state.Name), now);
        }
        CharactersEmpty.IsVisible = _rows.Count == 0;

        if (_tick++ % 5 == 0)
        {
            _clientCount = EveProcesses.CountClients();
            RefreshStatus();
        }
    }

    // ── Alerts ───────────────────────────────────────────────────────

    private void BuildAlertsTab()
    {
        AlertList.ItemsSource = _alerts;
        AlertList.ItemTemplate = new FuncDataTemplate<AlertRecord>((a, _) =>
        {
            if (a == null) return new TextBlock();
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("5,90,160,200,*") };
            grid.Children.Add(Cell(new Border { Background = new SolidColorBrush(SeverityColor(a.Severity)), CornerRadius = new CornerRadius(2) }, 0));
            grid.Children.Add(Cell(new TextBlock { Text = a.Time.ToString("HH:mm:ss"), Opacity = 0.75, Margin = new Thickness(10, 0, 0, 0) }, 1));
            grid.Children.Add(Cell(new TextBlock { Text = a.DisplayName, FontWeight = FontWeight.SemiBold }, 2));
            grid.Children.Add(Cell(new TextBlock { Text = a.Character, TextTrimming = TextTrimming.CharacterEllipsis }, 3));
            grid.Children.Add(Cell(new TextBlock { Text = a.System, Opacity = 0.75 }, 4));
            return grid;
        });

        PauseButton.IsCheckedChanged += (_, _) =>
        {
            if (_syncingPause) return;
            PauseChanged?.Invoke(PauseButton.IsChecked == true);
        };
        ClearButton.Click += (_, _) => _alerts.Clear();

        TestAlertType.ItemsSource = AlertCatalog.All.Select(e => e.DisplayName).ToList();
        TestAlertType.SelectedIndex = 0;
        TestAlertButton.Click += (_, _) =>
        {
            int i = Math.Max(0, TestAlertType.SelectedIndex);
            _host.TestAlert(AlertCatalog.All[i].Type);
        };
    }

    private void AddAlert(AlertRecord a)
    {
        _alerts.Insert(0, a);
        while (_alerts.Count > MaxHistory) _alerts.RemoveAt(_alerts.Count - 1);
    }

    /// <summary>Called by App so tray, button and icon always agree.</summary>
    public void SetPaused(bool paused)
    {
        _syncingPause = true;
        PauseButton.IsChecked = paused;
        PauseButton.Content = paused ? "Alerts paused" : "Pause alerts";
        _syncingPause = false;
        RefreshStatus();
    }

    private Color SeverityColor(string severity)
    {
        var hex = _host.Settings.Settings.SeverityColors.GetValueOrDefault(severity, "#888888").Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = "#" + hex[2..];
        if (!hex.StartsWith('#')) hex = "#" + hex;
        return Color.TryParse(hex, out var c) ? c : Colors.Gray;
    }

    // ── Status bar ───────────────────────────────────────────────────

    public void RefreshStatus()
    {
        var parts = new List<string>
        {
            _host.LogDirectory is { } dir ? $"Watching {Tilde(dir)}" : "No EVE logs folder found (see Settings)",
            $"EVE clients: {_clientCount}",
            _host.Sound.Available ? $"Sound: {_host.Sound.PlayerName}" : "Sound: no player found",
            _host.Notifier.Available ? "Notifications: on" : "Notifications: notify-send missing",
        };
        if (_host.Alerts.Paused) parts.Insert(0, "ALERTS PAUSED");
        StatusText.Text = string.Join("   ·   ", parts);
        if (_logStatus != null) _logStatus.Text = LogStatusText();
    }

    private string LogStatusText() => _host.LogDirectory switch
    {
        null when _host.LogDirectoryAutoDetected =>
            "No EVE logs found. Checked Steam (native, Flatpak, Snap) compatdata/8500, ~/.wine, ~/Games and Bottles prefixes. Launch EVE once, or pick the folder below.",
        null => "The folder below does not exist.",
        var dir => (_host.LogDirectoryAutoDetected ? "Auto-detected: " : "Using: ") + Tilde(dir),
    };

    private static string Tilde(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return path.StartsWith(home + "/", StringComparison.Ordinal) ? "~" + path[home.Length..] : path;
    }

    // ── Settings ─────────────────────────────────────────────────────

    private void BuildSettingsTab()
    {
        var s = _host.Settings.Settings;
        var p = SettingsPanel;

        // EVE logs folder
        p.Children.Add(Heading("EVE logs folder"));
        _logStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
        p.Children.Add(_logStatus);
        var dirBox = new TextBox
        {
            Text = _host.Linux.LogDirectoryOverride,
            Watermark = "Auto-detect (leave empty)",
            MinWidth = 520,
        };
        var browse = new Button { Content = "Browse…" };
        browse.Click += async (_, _) =>
        {
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Pick the EVE logs folder (the one containing Gamelogs and Chatlogs)",
            });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path) dirBox.Text = path;
        };
        var apply = new Button { Content = "Apply" };
        apply.Click += (_, _) =>
        {
            _host.Linux.LogDirectoryOverride = (dirBox.Text ?? "").Trim();
            _host.Linux.Save(LinuxPaths.LinuxSettingsFile);
            _host.StartMonitor();
            RefreshStatus();
        };
        p.Children.Add(HRow(dirBox, browse, apply));

        // Per-event alerts
        p.Children.Add(Heading("Alerts"));
        p.Children.Add(Note("Sound files: WAV, OGG or FLAC (MP3 if your libsndfile supports it). Empty uses the desktop sound theme for critical and warning events."));
        foreach (var e in AlertCatalog.All)
            p.Children.Add(AlertRow(e));

        // Per-severity notification + cooldown
        p.Children.Add(Heading("Per severity"));
        if (!_host.Notifier.Available)
            p.Children.Add(Note("notify-send was not found, so desktop notifications are off. Install it with: sudo pacman -S libnotify"));
        foreach (var sev in AlertCatalog.Severities)
        {
            var notify = new CheckBox
            {
                Content = "Desktop notification",
                IsChecked = s.SeverityTrayNotify.GetValueOrDefault(sev),
            };
            notify.IsCheckedChanged += (_, _) => { s.SeverityTrayNotify[sev] = notify.IsChecked == true; _host.Settings.SaveDelayed(); };
            var cooldown = new NumericUpDown
            {
                Minimum = 0, Maximum = 600, Increment = 1, FormatString = "0", Width = 130,
                Value = s.SeverityCooldowns.GetValueOrDefault(sev, 5),
            };
            cooldown.ValueChanged += (_, _) =>
            {
                s.SeverityCooldowns[sev] = (int)(cooldown.Value ?? 0);
                _host.Settings.SaveDelayed();
                _host.ApplyAlertSettings();
            };
            p.Children.Add(HRow(
                new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(SeverityColor(sev)) },
                new TextBlock { Text = Capitalize(sev), Width = 80, VerticalAlignment = VerticalAlignment.Center },
                notify,
                new TextBlock { Text = "Repeat at most every", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) },
                cooldown,
                new TextBlock { Text = "s per character", VerticalAlignment = VerticalAlignment.Center }));
        }

        // Sound
        p.Children.Add(Heading("Sound"));
        if (!_host.Sound.Available)
            p.Children.Add(Note("No sound player found (pw-play, paplay or aplay). Install pipewire or libpulse."));
        p.Children.Add(Toggle("Play alert sounds", s.EnableAlertSounds, v => { s.EnableAlertSounds = v; _host.Settings.SaveDelayed(); }));
        p.Children.Add(Toggle("Use the desktop sound theme when an event has no sound file", _host.Linux.UseThemeSounds,
            v => { _host.Linux.UseThemeSounds = v; _host.Linux.Save(LinuxPaths.LinuxSettingsFile); }));
        var volume = new Slider { Minimum = 0, Maximum = 100, Value = s.AlertSoundVolume, Width = 260 };
        var volumeLabel = new TextBlock { Text = $"{s.AlertSoundVolume}%", Width = 50, VerticalAlignment = VerticalAlignment.Center };
        volume.ValueChanged += (_, _) =>
        {
            s.AlertSoundVolume = (int)volume.Value;
            volumeLabel.Text = $"{s.AlertSoundVolume}%";
            _host.Settings.SaveDelayed();
        };
        p.Children.Add(HRow(new TextBlock { Text = "Volume", Width = 80, VerticalAlignment = VerticalAlignment.Center }, volume, volumeLabel));

        // General
        p.Children.Add(Heading("General"));
        p.Children.Add(Toggle("PvE mode: ignore damage and tackle from NPCs", s.PveMode,
            v => { s.PveMode = v; _host.Settings.SaveDelayed(); _host.ApplyAlertSettings(); }));
        p.Children.Add(Toggle("Start on login (in the tray)", Autostart.IsEnabled(), Autostart.Set));
        p.Children.Add(Toggle("Closing the window keeps running in the tray", _host.Linux.CloseToTray,
            v => { _host.Linux.CloseToTray = v; _host.Linux.Save(LinuxPaths.LinuxSettingsFile); }));
        p.Children.Add(Note($"Settings: {LinuxPaths.ConfigDir}"));
    }

    private Control AlertRow(AlertEventInfo e)
    {
        var s = _host.Settings.Settings;
        // A missing key means enabled: LogMonitorService only suppresses explicit false.
        var enabled = new CheckBox
        {
            Content = e.DisplayName, Width = 190,
            IsChecked = s.EnabledAlertTypes.GetValueOrDefault(e.Type, true),
        };
        enabled.IsCheckedChanged += (_, _) =>
        {
            s.EnabledAlertTypes[e.Type] = enabled.IsChecked == true;
            _host.Settings.SaveDelayed();
            _host.ApplyAlertSettings();
        };

        var themeSound = SoundPlayer.ThemeSound(e.Severity);
        var file = new TextBox
        {
            Text = s.AlertSounds.GetValueOrDefault(e.Type, ""),
            Watermark = themeSound != null ? "Theme sound" : "No sound",
            Width = 330,
        };
        file.TextChanged += (_, _) =>
        {
            var text = (file.Text ?? "").Trim();
            if (text.Length == 0) s.AlertSounds.Remove(e.Type); else s.AlertSounds[e.Type] = text;
            _host.Settings.SaveDelayed();
        };
        var browse = new Button { Content = "…" };
        browse.Click += async (_, _) =>
        {
            var picked = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = $"Sound for “{e.DisplayName}”",
                FileTypeFilter = new[] { new FilePickerFileType("Audio") { Patterns = new[] { "*.wav", "*.ogg", "*.oga", "*.flac", "*.mp3" } } },
            });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path) file.Text = path;
        };
        var play = new Button { Content = "▶" };
        play.Click += (_, _) =>
        {
            var path = string.IsNullOrWhiteSpace(file.Text) ? (_host.Linux.UseThemeSounds ? themeSound : null) : file.Text.Trim();
            if (path != null) _host.Sound.Play(path, s.AlertSoundVolume);
        };

        return HRow(
            enabled,
            new TextBlock { Text = Capitalize(e.Severity), Width = 70, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center },
            file, browse, play);
    }

    private static TextBlock Heading(string text) =>
        new() { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 14, 0, 2) };

    private static TextBlock Note(string text) =>
        new() { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12 };

    private static StackPanel HRow(params Control[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var c in children)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(c);
        }
        return row;
    }

    private static CheckBox Toggle(string label, bool value, Action<bool> onChange)
    {
        var cb = new CheckBox { Content = label, IsChecked = value };
        cb.IsCheckedChanged += (_, _) => onChange(cb.IsChecked == true);
        return cb;
    }

    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
