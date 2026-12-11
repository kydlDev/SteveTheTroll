using SteveTheTroll.Core;
namespace SteveTheTroll.Features.Trolls.Taming.Domain;

/// <summary>
///     D-160: the game-free decisions of the runtime health monitor (unit-tested; RuntimeHealth reads the game and
///     reports). Problems are only reported, never "fixed".
/// </summary>
internal static class HealthRules
{
    /// A full backpack that has not started an unload this long is a problem (the idle check sends it within seconds; a full depot retries every RetryFullSeconds).
    internal const float FullGraceSeconds = 90f;

    /// Farming further from the hub than the 1950 m leash plus this slack (a troll finishing its last swing, a target moving) is a problem.
    internal const float LeashSlack = 30f;

    /// A depot structure that is empty but still waiting to be removed this long is a problem.
    internal const float DepotWaitSeconds = 120f;

    internal static bool FullNotUnloading(bool full, bool unloading, bool fighting, float fullForSeconds)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.FullNotUnloading(full={full}, unloading={unloading}, fighting={fighting}, fullForSeconds={fullForSeconds})");
        { var returnedAt22 = full && !unloading && !fighting && fullForSeconds > FullGraceSeconds; if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.FullNotUnloading: returns {returnedAt22} (line 22)"); return returnedAt22; }
    }

    internal static bool FarmingBeyondLeash(bool farming, bool following, bool hasHub, float trollToHub, float leash)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.FarmingBeyondLeash(farming={farming}, following={following}, hasHub={hasHub}, trollToHub={trollToHub}, leash={leash})");
        { var returnedAt28 = farming && !following && hasHub && trollToHub > leash + LeashSlack; if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.FarmingBeyondLeash: returns {returnedAt28} (line 28)"); return returnedAt28; }
    }

    /// A troll whose saved hub number points at a hub that no longer exists (or belongs to someone else).
    internal static bool StaleAssignment(int assigned, bool hubExists)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.StaleAssignment(assigned={assigned}, hubExists={hubExists})");
        { var returnedAt35 = assigned > 0 && !hubExists; if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.StaleAssignment: returns {returnedAt35} (line 35)"); return returnedAt35; }
    }

    internal static bool DepotStuck(float emptyWaitingSeconds)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.DepotStuck(emptyWaitingSeconds={emptyWaitingSeconds})");
        { var returnedAt41 = emptyWaitingSeconds > DepotWaitSeconds; if (RuleLog.IsOn()) RuleLog.Verbose($"HealthRules.DepotStuck: returns {returnedAt41} (line 41)"); return returnedAt41; }
    }
}
