// ChaseRules.cs - 2026-11-05 (run1fix-focus, attack-key-creature: a frozen Greydwarf 1.7 m below the ...

using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>
///     2026-11-05 (run1fix-focus, attack-key-creature: a frozen Greydwarf 1.7 m below the troll, 4.8 m away - just
///     inside the 4.9 m reach; the troll stood still and swung 6 times without one hit, forever): how close a chasing
///     troll walks. It stops at its reach; when swings do not hurt the target it closes in, so a still or lower
///     creature at the edge of the reach is not swung at in the air. Game-free and unit-tested; TrollChase counts the
///     swings and reads the target's health.
/// </summary>
internal static class ChaseRules
{
    /// Swings that did not hurt the target before the troll closes in.
    internal const int DrySwingsBeforeClosing = 2;

    /// The share of the reach the troll closes in to after dry swings.
    internal const float CloseFactor = 0.5f;

    /// A target at least this far below the troll's feet gets the downward swing at once (D-180: a frozen creature 4 m
    /// below was swung over, 7 swings, no damage).
    internal const float LowTargetMetres = -1.5f;

    /// A target at least this far below (but not LowTargetMetres) gets the downward swing as soon as a swing in a row
    /// did not hurt it.
    internal const float SlightlyLowTargetMetres = -0.5f;

    /// The distance the troll walks up to: its reach, or half of it once DrySwingsBeforeClosing swings in a row did not
    /// hurt the target.
    internal static float ApproachDistance(float reach, int drySwings)
    {
        if (RuleLog.Due("ChaseRules.ApproachDistance", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ChaseRules.ApproachDistance", RuleLog.StatusSeconds,
                $"ChaseRules.ApproachDistance(reach={reach}, drySwings={drySwings})");
        }

        float approachDistance = drySwings >= DrySwingsBeforeClosing ? reach * CloseFactor : reach;
        if (RuleLog.Due("ChaseRules.ApproachDistance:21", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ChaseRules.ApproachDistance:21", RuleLog.StatusSeconds,
                $"ChaseRules.ApproachDistance: returns {approachDistance}");
        }

        return approachDistance;
    }

    /// D-201 (g16b-2, guard-mob-kills-open: the troll stood 1.2 - 1.5 m above a Greydwarf, i.e. just inside the old
    /// -1.5 m limit, and swung horizontally 5 times without one hit; the chase only stepped closer): which swing the
    /// chase uses. heightDifference = target y - troll y. A clearly lower target gets the downward swing; a slightly
    /// lower one gets it after an odd number of dry swings, so a missing swing type is switched, and switched back if
    /// the other one misses too.
    internal static bool UseDownwardSwing(float heightDifference, int drySwings)
    {
        if (RuleLog.Due("ChaseRules.UseDownwardSwing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ChaseRules.UseDownwardSwing", RuleLog.StatusSeconds,
                $"ChaseRules.UseDownwardSwing(heightDifference={heightDifference}, drySwings={drySwings})");
        }

        if (heightDifference < LowTargetMetres)
        {
            if (RuleLog.Due("ChaseRules.UseDownwardSwing:38", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ChaseRules.UseDownwardSwing:38", RuleLog.StatusSeconds,
                    $"ChaseRules.UseDownwardSwing: returns true - inputs " +
                    $"(heightDifference={heightDifference}, drySwings={drySwings})");
            }

            return true;
        }

        bool useDownwardSwing = heightDifference < SlightlyLowTargetMetres && drySwings % 2 == 1;
        if (RuleLog.Due("ChaseRules.UseDownwardSwing:41", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ChaseRules.UseDownwardSwing:41", RuleLog.StatusSeconds,
                $"ChaseRules.UseDownwardSwing: returns {useDownwardSwing}");
        }

        return useDownwardSwing;
    }

    /// Whether a finished swing counts as dry: the target's health did not drop since the swing started (a hit resets
    /// the count).
    internal static bool IsDry(float healthBefore, float healthAfter)
    {
        if (RuleLog.Due("ChaseRules.IsDry", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ChaseRules.IsDry", RuleLog.StatusSeconds,
                $"ChaseRules.IsDry(healthBefore={healthBefore}, healthAfter={healthAfter})");
        }

        bool isDry = healthAfter >= healthBefore - 0.01f;
        if (RuleLog.Due("ChaseRules.IsDry:48", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ChaseRules.IsDry:48", RuleLog.StatusSeconds, $"ChaseRules.IsDry: returns {isDry}");
        }

        return isDry;
    }
}
