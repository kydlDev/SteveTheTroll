using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Taming.Domain;

/// <summary>
///     D-160: the game-free decisions of the runtime health monitor (unit-tested; RuntimeHealth reads the game and
///     reports). Problems are only reported, never "fixed".
/// </summary>
internal static class HealthRules
{
    /// A full backpack that has not started an unload this long is a problem (the idle check sends it within seconds; a
    /// full depot retries every RetryFullSeconds).
    internal const float FullGraceSeconds = 90f;

    /// Farming further from the hub than the 1950 m leash plus this slack (a troll finishing its last swing, a target
    /// moving) is a problem.
    internal const float LeashSlack = 30f;

    /// A depot structure that is empty but still waiting to be removed this long is a problem.
    internal const float DepotWaitSeconds = 120f;

    internal static bool FullNotUnloading(bool full, bool unloading, bool fighting, float fullForSeconds)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"HealthRules.FullNotUnloading(full={full}, unloading={unloading}, fighting={fighting}, " +
                $"fullForSeconds={fullForSeconds})");
        }

        {
            bool fullNotUnloading = full && !unloading && !fighting && fullForSeconds > FullGraceSeconds;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"HealthRules.FullNotUnloading: returns {fullNotUnloading} (line 22)");
            }

            return fullNotUnloading;
        }
    }

    internal static bool FarmingBeyondLeash(bool farming, bool following, bool hasHub, float trollToHub, float leash)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"HealthRules.FarmingBeyondLeash(farming={farming}, following={following}, hasHub={hasHub}, " +
                $"trollToHub={trollToHub}, leash={leash})");
        }

        {
            bool farmingBeyondLeash = farming && !following && hasHub && trollToHub > leash + LeashSlack;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"HealthRules.FarmingBeyondLeash: returns {farmingBeyondLeash} (line 28)");
            }

            return farmingBeyondLeash;
        }
    }

    /// A troll whose saved hub number points at a hub that no longer exists (or belongs to someone else).
    internal static bool StaleAssignment(int assigned, bool hubExists)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HealthRules.StaleAssignment(assigned={assigned}, hubExists={hubExists})");
        }

        {
            bool staleAssignment = assigned > 0 && !hubExists;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"HealthRules.StaleAssignment: returns {staleAssignment} (line 35)");
            }

            return staleAssignment;
        }
    }

    internal static bool DepotStuck(float emptyWaitingSeconds)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"HealthRules.DepotStuck(emptyWaitingSeconds={emptyWaitingSeconds})");
        }

        {
            bool depotStuck = emptyWaitingSeconds > DepotWaitSeconds;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"HealthRules.DepotStuck: returns {depotStuck} (line 41)");
            }

            return depotStuck;
        }
    }
}
