using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using EveMultiPreview.Linux;
using EveMultiPreview.Linux.Views;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(EveMultiPreview.Linux.Tests.TestApp))]

namespace EveMultiPreview.Linux.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>
/// The real MainWindow and AppHost, with config, cache and runtime dirs redirected to
/// a temp folder. The log monitor is not started; alerts go through TestAlert, which
/// takes the same dispatch path as a log-triggered alert.
/// </summary>
public sealed class MainWindowTests : IDisposable
{
    private readonly string _tmp = Directory.CreateTempSubdirectory("evemp-ui-").FullName;
    private readonly AppHost _host;

    public MainWindowTests()
    {
        foreach (var (name, sub) in new[] { ("XDG_CONFIG_HOME", "config"), ("XDG_CACHE_HOME", "cache"), ("XDG_RUNTIME_DIR", "run") })
            Environment.SetEnvironmentVariable(name, Directory.CreateDirectory(Path.Combine(_tmp, sub)).FullName);
        _host = new AppHost();
    }

    private MainWindow ShowWindow()
    {
        var window = new MainWindow(_host);
        window.Show();
        return window;
    }

    [AvaloniaFact]
    public void Window_BuildsAllTabs()
    {
        var window = ShowWindow();
        Assert.NotNull(window.FindControl<ItemsControl>("CharacterList"));
        Assert.NotNull(window.FindControl<ListBox>("AlertList"));
        Assert.True(window.FindControl<StackPanel>("SettingsPanel")!.Children.Count > 20);
    }

    [AvaloniaFact]
    public void Close_WithCloseToTray_HidesInsteadOfClosing()
    {
        _host.Linux.CloseToTray = true;
        var window = ShowWindow();
        bool closed = false;
        window.Closed += (_, _) => closed = true;

        window.Close();

        Assert.False(closed);
        Assert.False(window.IsVisible);
        window.Show();                       // what the tray / relaunch handoff does
        Assert.True(window.IsVisible);
    }

    [AvaloniaFact]
    public void Close_AfterPrepareToQuit_ReallyCloses()
    {
        _host.Linux.CloseToTray = true;
        var window = ShowWindow();
        bool closed = false;
        window.Closed += (_, _) => closed = true;

        window.PrepareToQuit();              // what tray Quit does before Shutdown()
        window.Close();

        Assert.True(closed);
    }

    [AvaloniaFact]
    public void Close_WithTrayOff_RequestsQuit()
    {
        _host.Linux.CloseToTray = false;
        var window = ShowWindow();
        bool quit = false;
        window.QuitRequested += () => quit = true;

        window.Close();

        Assert.True(quit);
    }

    [AvaloniaFact]
    public void TestAlert_AppearsInHistory_AndPauseBlocksIt()
    {
        var window = ShowWindow();
        var list = window.FindControl<ListBox>("AlertList")!;

        _host.TestAlert("warp_scramble");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, list.ItemCount);

        window.SetPaused(true);
        _host.Alerts.Paused = true;
        _host.TestAlert("attack");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, list.ItemCount);
    }

    public void Dispose()
    {
        _host.Dispose();
        try { Directory.Delete(_tmp, recursive: true); } catch (IOException) { }
    }
}
