using System.Diagnostics;
using System.Globalization;

namespace EveMultiPreview.Linux.Services;

/// <summary>
/// Plays alert sounds with whichever command-line player is installed: pw-play
/// (PipeWire, the CachyOS default), paplay (PulseAudio) or aplay (ALSA, WAV only).
/// Each play is its own short-lived process, so overlapping alerts never block.
/// </summary>
public sealed class SoundPlayer
{
    private readonly (string Path, string Kind)? _player = FindPlayer();

    public bool Available => _player != null;
    public string PlayerName => _player is { } p ? System.IO.Path.GetFileName(p.Path) : "none";

    private static (string, string)? FindPlayer()
    {
        foreach (var name in new[] { "pw-play", "paplay", "aplay" })
            if (LinuxPaths.Which(name) is { } path) return (path, name);
        return null;
    }

    /// <param name="volumePercent">0-100, the shared AlertSoundVolume setting.</param>
    public void Play(string file, int volumePercent)
    {
        if (_player is not { } player || !File.Exists(file)) return;
        double v = Math.Clamp(volumePercent, 0, 100) / 100.0;

        var psi = new ProcessStartInfo(player.Path) { UseShellExecute = false };
        switch (player.Kind)
        {
            case "pw-play":
                psi.ArgumentList.Add("--volume=" + v.ToString("0.00", CultureInfo.InvariantCulture));
                break;
            case "paplay":
                psi.ArgumentList.Add("--volume=" + (int)(v * 65536));
                break;
        }
        psi.ArgumentList.Add(file);
        try { Process.Start(psi)?.Dispose(); }
        catch (Exception ex) { Console.Error.WriteLine($"[Sound] {player.Kind} failed: {ex.Message}"); }
    }

    /// <summary>A sound from the installed desktop sound theme for this severity, or null.
    /// Info-level events (system change, asteroid depleted) get none: they fire too often.</summary>
    public static string? ThemeSound(string severity)
    {
        string[] names = severity switch
        {
            "critical" => new[] { "alarm-clock-elapsed.oga", "dialog-warning.oga" },
            "warning" => new[] { "message-new-instant.oga", "dialog-information.oga" },
            _ => Array.Empty<string>(),
        };
        foreach (var theme in new[] { "ocean", "freedesktop" })
            foreach (var name in names)
            {
                var path = System.IO.Path.Combine("/usr/share/sounds", theme, "stereo", name);
                if (File.Exists(path)) return path;
            }
        return null;
    }
}
