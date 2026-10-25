using System.Diagnostics;

namespace EveMultiPreview.Linux.Services;

/// <summary>
/// Desktop notifications through notify-send (libnotify), which talks to the
/// org.freedesktop.Notifications service KDE Plasma and every other desktop provide.
/// Arguments go through ArgumentList, never a shell, so names cannot inject anything.
/// </summary>
public sealed class DesktopNotifier
{
    private readonly string? _notifySend = LinuxPaths.Which("notify-send");
    private readonly string _iconPath;

    public DesktopNotifier(string iconPath) => _iconPath = iconPath;

    public bool Available => _notifySend != null;

    /// <param name="urgency">low, normal or critical (Plasma keeps critical ones until dismissed).</param>
    public void Show(string summary, string body, string urgency, int timeoutMs)
    {
        if (_notifySend == null) return;
        var psi = new ProcessStartInfo(_notifySend) { UseShellExecute = false };
        psi.ArgumentList.Add("--app-name=EVE MultiPreview");
        psi.ArgumentList.Add("--urgency=" + urgency);
        psi.ArgumentList.Add("--expire-time=" + timeoutMs);
        psi.ArgumentList.Add("--icon=" + _iconPath);
        // Lets Plasma group these under the app and offer per-app notification settings.
        psi.ArgumentList.Add("--hint=string:desktop-entry:" + LinuxPaths.AppId);
        psi.ArgumentList.Add(summary);
        psi.ArgumentList.Add(body);
        try { Process.Start(psi)?.Dispose(); }
        catch (Exception ex) { Console.Error.WriteLine($"[Notify] notify-send failed: {ex.Message}"); }
    }
}
