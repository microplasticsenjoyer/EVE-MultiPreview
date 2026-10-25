using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using EveMultiPreview.Linux.Views;

namespace EveMultiPreview.Linux;

public partial class App : Application
{
    private AppHost? _host;
    private MainWindow? _window;
    private TrayIcon? _tray;
    private WindowIcon? _icon, _pausedIcon;
    private readonly List<PosixSignalRegistration> _signals = new();

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // The window hides to the tray; only Quit ends the app.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Alert handling runs on the UI thread, where the Settings tab edits the
            // same dictionaries it reads.
            _host = new AppHost(action => Dispatcher.UIThread.Post(action));
            _window = new MainWindow(_host);
            _window.PauseChanged += UpdatePauseState;
            _window.QuitRequested += () => Quit(desktop);
            SetupTray(desktop);

            _host.Start();
            _window.RefreshStatus();
            if (!Program.StartMinimized) ShowWindow();

            Program.Instance?.WatchForShowRequests(() => Dispatcher.UIThread.Post(ShowWindow));
            desktop.Exit += (_, _) => _host.Dispose();

            // Session logout / systemd / Ctrl+C in a terminal: quit through the normal
            // path so settings are saved, instead of the runtime's immediate exit.
            foreach (var signal in new[] { PosixSignal.SIGTERM, PosixSignal.SIGINT })
                _signals.Add(PosixSignalRegistration.Create(signal, ctx =>
                {
                    ctx.Cancel = true;
                    Dispatcher.UIThread.Post(() => Quit(desktop));
                }));
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void ShowWindow()
    {
        if (_window == null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private NativeMenuItem? _pauseItem;

    private void SetupTray(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _icon = LoadIcon("icon.png");
        _pausedIcon = LoadIcon("icon-paused.png");

        var show = new NativeMenuItem("Show window");
        show.Click += (_, _) => ShowWindow();
        _pauseItem = new NativeMenuItem("Pause alerts") { ToggleType = NativeMenuItemToggleType.CheckBox };
        _pauseItem.Click += (_, _) => UpdatePauseState(!(_host?.Alerts.Paused ?? false));
        var quit = new NativeMenuItem("Quit");
        quit.Click += (_, _) => Quit(desktop);

        var menu = new NativeMenu();
        menu.Items.Add(show);
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(quit);

        _tray = new TrayIcon { Icon = _icon, ToolTipText = "EVE MultiPreview", Menu = menu };
        _tray.Clicked += (_, _) => ShowWindow();
        TrayIcon.SetIcons(this, new TrayIcons { _tray });
    }

    /// <summary>Single place that flips pause, so tray, window and icon agree.</summary>
    private void UpdatePauseState(bool paused)
    {
        if (_host == null) return;
        _host.Alerts.Paused = paused;
        if (_pauseItem != null) _pauseItem.IsChecked = paused;
        if (_tray != null) _tray.Icon = paused ? _pausedIcon : _icon;
        _window?.SetPaused(paused);
    }

    private void Quit(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _window?.PrepareToQuit();
        desktop.Shutdown();
    }

    private static WindowIcon LoadIcon(string name) =>
        new(AssetLoader.Open(new Uri($"avares://eve-multipreview/Assets/{name}")));
}
