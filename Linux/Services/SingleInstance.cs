namespace EveMultiPreview.Linux.Services;

/// <summary>
/// One companion per user. A second launch does not start another monitor: it touches a
/// handoff file in $XDG_RUNTIME_DIR, which the running instance watches and answers by
/// showing its window. That also recovers the window on a desktop without a tray.
///
/// The guard is an exclusive lock on a file in $XDG_RUNTIME_DIR (.NET takes flock() for
/// FileShare.None). A named Mutex does not work here: on Linux .NET scopes it to the
/// login session, and every terminal or launcher starts a new one. The kernel drops the
/// lock when the process exits, so a crash never leaves a stale guard behind.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly FileStream _lock;
    private FileSystemWatcher? _watcher;

    private static string LockFile => Path.Combine(LinuxPaths.RuntimeDir, LinuxPaths.AppId + ".lock");
    private static string ShowFile => Path.Combine(LinuxPaths.RuntimeDir, LinuxPaths.AppId + ".show");

    private SingleInstance(FileStream lockStream) => _lock = lockStream;

    /// <summary>The instance guard, or null when another instance already runs (which
    /// has then been asked to show its window).</summary>
    public static SingleInstance? TryAcquire()
    {
        try
        {
            return new SingleInstance(new FileStream(LockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException)
        {
            try { File.WriteAllText(ShowFile, DateTime.UtcNow.ToString("O")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return null;
        }
    }

    /// <summary>Raise <paramref name="onShowRequested"/> whenever another launch asks.</summary>
    public void WatchForShowRequests(Action onShowRequested)
    {
        try
        {
            _watcher = new FileSystemWatcher(LinuxPaths.RuntimeDir, Path.GetFileName(ShowFile))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
            };
            _watcher.Changed += (_, _) => onShowRequested();
            _watcher.Created += (_, _) => onShowRequested();
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Instance] cannot watch {ShowFile}: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _lock.Dispose();
    }
}
