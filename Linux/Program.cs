using Avalonia;
using EveMultiPreview.Linux.Services;

namespace EveMultiPreview.Linux;

internal static class Program
{
    /// <summary>Started from the autostart entry: stay in the tray.</summary>
    public static bool StartMinimized { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        StartMinimized = args.Contains("--minimized");

        using var instance = SingleInstance.TryAcquire();
        if (instance == null)
        {
            Console.WriteLine("EVE MultiPreview is already running - showing its window.");
            return 0;
        }
        Instance = instance;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static SingleInstance? Instance { get; private set; }

    // Also used by the Avalonia previewer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
