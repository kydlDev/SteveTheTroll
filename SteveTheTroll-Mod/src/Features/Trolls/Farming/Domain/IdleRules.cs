using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Farming.Domain;

internal enum IdleGate
{
    Skip,
    Unload,
    Continue
}

/// <summary>
///     D-144: the game-free decisions of the idle check (unit-tested; TrollIdle only reads the game and acts on the
///     answer).
/// </summary>
internal static class IdleRules
{
    internal const float WanderSeconds = 10f, WanderMetres = 6f;

    /// The busy reason a follow order gives (TrollIdle.BusyReason). A full backpack beats it (D-149).
    internal const string FollowReason = "has a follow target";

    /// D-159: an ordinary farm job. A full backpack beats it too (the logs of 2026-10-31 showed full trolls left alone
    /// for minutes: "not sent because TrollFarmer is active").
    internal const string FarmReason = "TrollFarmer is active";

    /// D-149: a target this far above / below the troll is not worth the walk (test run 011447: a tree 34 m higher, 182
    /// m away, "blocked").
    internal const float MaxHeightDiff = 12f;

    internal const string UnloadingReason = "TrollFarmer is unloading",
        NoSlippersReason = "owner does not wear the slippers",
        ArrivalReason = "still walking to its tamer (TrollArrival)",
        FightReason = "fighting";

    /// D-172 (run 151111: slippers off, a full troll walking to the bed still went to unload - the TrollFarmer that
    /// drives the walk home was asked first and answered "farm job", which a full backpack beats): the busy reason in
    /// priority order. An unload in progress first (never restarted), then NO SLIPPERS - D-149: "fighting / farming /
    /// arriving / no slippers still win" over a full backpack - then the farm job, arrival, follow, fight. Expected
    /// outcome: null = not busy.
    internal static string BusyReason(bool hasFarmer, bool farmerUnloading, bool arriving, bool ownerWears, bool follow,
        bool fighting)
    {
        if (hasFarmer && farmerUnloading)
        {
            return UnloadingReason;
        }

        if (!ownerWears)
        {
            return NoSlippersReason;
        }

        if (hasFarmer)
        {
            return FarmReason;
        }

        if (arriving)
        {
            return ArrivalReason;
        }

        if (follow)
        {
            return FollowReason;
        }

        if (fighting)
        {
            return FightReason;
        }

        return null;
    }

    /// Whether a farming target at this height difference (metres, either way) is considered reachable.
    internal static bool Reachable(float heightDiff)
    {
        if (RuleLog.Due("IdleRules.Reachable", 2d))
        {
            RuleLog.Every("IdleRules.Reachable", 2d, $"IdleRules.Reachable(heightDiff={heightDiff})");
        }

        {
            bool reachableResult = Math.Abs(heightDiff) <= MaxHeightDiff;
            if (RuleLog.Due("IdleRules.Reachable:78", 2d))
            {
                RuleLog.Every("IdleRules.Reachable:78", 2d,
                    $"IdleRules.Reachable: returns {reachableResult} (line 78)");
            }

            return reachableResult;
        }
    }

    /// A troll with a job (busyReason != null) is left alone. A full backpack is a job of its own: to the depot, unless
    /// it was sent within the retry time (a full depot must not loop). Everything else goes on to the farm decision.
    internal static IdleGate Gate(string busyReason, bool full, bool triedRecently)
    {
        if (RuleLog.Due("IdleRules.Gate", 2d))
        {
            RuleLog.Every("IdleRules.Gate", 2d,
                $"IdleRules.Gate(busyReason={busyReason}, full={full}, triedRecently={triedRecently})");
        }

        // D-149 (user: "full backpack - depot delivery takes priority over ordinary following"): only fighting /
        // farming / arriving / no slippers keep a full troll away
        if (busyReason != null && !(full && (busyReason == FollowReason || busyReason == FarmReason)))
        {
            {
                IdleGate skip = IdleGate.Skip;
                if (RuleLog.Due("IdleRules.Gate:89", 2d))
                {
                    RuleLog.Every("IdleRules.Gate:89", 2d, $"IdleRules.Gate: returns {skip} (line 89)");
                }

                return skip;
            }
        }

        if (!full)
        {
            {
                IdleGate result = IdleGate.Continue;
                if (RuleLog.Due("IdleRules.Gate:94", 2d))
                {
                    RuleLog.Every("IdleRules.Gate:94", 2d, $"IdleRules.Gate: returns {result} (line 94)");
                }

                return result;
            }
        }

        {
            IdleGate gate = triedRecently ? IdleGate.Skip : IdleGate.Unload;
            if (RuleLog.Due("IdleRules.Gate:97", 2d))
            {
                RuleLog.Every("IdleRules.Gate:97", 2d, $"IdleRules.Gate: returns {gate} (line 97)");
            }

            return gate;
        }
    }

    /// A troll that has no job and still travelled far in the watch window is wandering (the 9 minutes of Steve 1 after
    /// the logout).
    internal static bool Wanders(bool hasJob, float movedMetres, float seconds)
    {
        if (RuleLog.Due("IdleRules.Wanders", 2d))
        {
            RuleLog.Every("IdleRules.Wanders", 2d,
                $"IdleRules.Wanders(hasJob={hasJob}, movedMetres={movedMetres}, seconds={seconds})");
        }

        {
            bool wanders = !hasJob && seconds >= WanderSeconds && movedMetres > WanderMetres;
            if (RuleLog.Due("IdleRules.Wanders:104", 2d))
            {
                RuleLog.Every("IdleRules.Wanders:104", 2d, $"IdleRules.Wanders: returns {wanders} (line 104)");
            }

            return wanders;
        }
    }
}
