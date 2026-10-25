namespace EveMultiPreview.Alerts;

/// <summary>One alert event LogMonitorService can raise.</summary>
public sealed record AlertEventInfo(string Type, string Severity, string DisplayName);

/// <summary>
/// The alert events LogMonitorService raises, with the severity each TriggerAlert call
/// passes and the English name the Windows Alert Hub shows. The Windows app keeps its own
/// copy of these names in AlertHub; the test suite checks this list against the
/// TriggerAlert calls so a new upstream event cannot slip past the Linux companion.
/// </summary>
public static class AlertCatalog
{
    public static readonly IReadOnlyList<AlertEventInfo> All = new[]
    {
        new AlertEventInfo("attack", "critical", "Under attack"),
        new AlertEventInfo("warp_scramble", "critical", "Warp scrambled"),
        new AlertEventInfo("decloak", "critical", "Decloaked"),
        new AlertEventInfo("fleet_invite", "warning", "Fleet invite"),
        new AlertEventInfo("convo_request", "warning", "Convo request"),
        new AlertEventInfo("follow_warp", "warning", "Fleet warp"),
        new AlertEventInfo("regroup", "warning", "Regrouping"),
        new AlertEventInfo("mine_cargo_full", "warning", "Cargo full"),
        new AlertEventInfo("mine_crystal_broken", "warning", "Crystal broken"),
        new AlertEventInfo("mine_asteroid_depleted", "info", "Asteroid depleted"),
        new AlertEventInfo("mine_module_stopped", "info", "Miner stopped"),
        new AlertEventInfo("system_change", "info", "System changed"),
    };

    public static readonly IReadOnlyList<string> Severities = new[] { "critical", "warning", "info" };

    private static readonly Dictionary<string, AlertEventInfo> ByType =
        All.ToDictionary(e => e.Type, StringComparer.OrdinalIgnoreCase);

    public static AlertEventInfo? Find(string type) => ByType.GetValueOrDefault(type);

    public static string DisplayName(string type) => Find(type)?.DisplayName ?? type;

    /// <summary>Per-event cooldowns derived from the per-severity cooldowns the settings
    /// store. LogMonitorService looks cooldowns up by event type, so severity-keyed values
    /// have to be expanded before they are handed to SetEventCooldowns.</summary>
    public static Dictionary<string, int> EventCooldowns(IReadOnlyDictionary<string, int> severityCooldowns, int fallbackSeconds)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in All)
            result[e.Type] = severityCooldowns.TryGetValue(e.Severity, out var s) ? s : fallbackSeconds;
        return result;
    }
}
