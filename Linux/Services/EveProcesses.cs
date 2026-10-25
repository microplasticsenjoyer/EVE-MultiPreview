namespace EveMultiPreview.Linux.Services;

/// <summary>Counts running EVE clients. Wine names each Windows process after its
/// executable, so a Proton EVE client shows up in /proc as "exefile.exe".</summary>
public static class EveProcesses
{
    public static int CountClients()
    {
        int count = 0;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(dir), out _)) continue;
                try
                {
                    if (File.ReadAllText(Path.Combine(dir, "comm")).Trim() == "exefile.exe") count++;
                }
                catch (IOException) { }               // process exited mid-scan
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (IOException) { }
        return count;
    }
}
