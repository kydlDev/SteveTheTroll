using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Recovery.Domain;

/// <summary>
///     Item 5 (user 2026-11-06: "very very important: also in their farming paths (anywhere), and allow them to go down
///     / up cliffs that are in meadows after a tree, not just when pathfinding the way home"): the game-free rules of
///     the LEDGE WALK - the last rung of the recovery ladder. When the game's path search finds no way (the navmesh has
///     no link over a steep step) the troll walks the straight line to its goal itself, one short step at a time with
///     its feet on the ground under it, so it can go down or up a
///     cliff instead of giving its tree up. Flat metres / metres / seconds. TrollRecovery reads the ground and moves;
///     nothing here knows Unity or Valheim.
/// </summary>
internal static class LedgeRules
{
    /// The ground jumps this much within CliffProbeMetres along the line to the goal: a step the troll cannot simply
    /// walk up / down (StuckRules.StepMaxRise is 0.9 m per metre). 2026-11-06 (user: trolls did not walk down a steep
    /// mountain path): CliffRise 2.5 -> 1.8 m in 3 m (about 31 degrees) - a steep path is a cliff for a troll that is
    /// already stuck (this is only asked after StuckTrigger seconds).
    internal const float CliffRise = 1.8f, CliffProbeMetres = 3f;

    /// A goal farther than MaxFlatMetres gets a ledge walk to a point this far ahead (the game's path takes over from
    /// there) instead of none.
    internal const float FarWalkMetres = 25f;

    /// A ledge walk is only started for a goal at most this far (flat) and this much higher / lower: meadow cliffs, not
    /// mountain faces.
    internal const float MaxFlatMetres = 80f, MaxHeightDifference = 40f;

    /// Walking speed of the assisted steps (m/s) and the longest one ledge walk may take.
    internal const float Speed = 3.2f, MaxSeconds = 40f;

    /// The walk is over when the troll is this close to the goal (flat), or moved less than StallMetres per second for
    /// StallSeconds (something solid is in the way).
    internal const float ArriveMetres = 1.5f, StallSeconds = 2f, StallMetres = 0.3f;

    /// Is the goal too far for one ledge walk (a waypoint walk)? Expected outcome: true beyond MaxFlatMetres.
    internal static bool IsFar(float flatDistance)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LedgeRules.IsFar(flatDistance={flatDistance})");
        }

        {
            bool isFar = flatDistance > MaxFlatMetres;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"LedgeRules.IsFar: returns {isFar} (line 25)");
            }

            return isFar;
        }
    }

    /// Is this height change over the probe distance a cliff? Expected outcome: true for a rise or fall of CliffRise or
    /// more.
    internal static bool IsCliff(float heightChange)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LedgeRules.IsCliff(heightChange={heightChange})");
        }

        {
            bool isCliff = Math.Abs(heightChange) >= CliffRise;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"LedgeRules.IsCliff: returns {isCliff} (line 41)");
            }

            return isCliff;
        }
    }

    /// May a ledge walk to this goal start? Expected outcome: true for a goal within MaxFlatMetres and
    /// MaxHeightDifference.
    internal static bool Possible(float flatDistance, float heightDifference)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LedgeRules.Possible(flatDistance={flatDistance}, heightDifference={heightDifference})");
        }

        {
            bool possible = flatDistance > 0f && flatDistance <= MaxFlatMetres &&
                            Math.Abs(heightDifference) <= MaxHeightDifference;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"LedgeRules.Possible: returns {possible} (line 48)");
            }

            return possible;
        }
    }

    /// The length of the next assisted step: the speed times dt, never past the goal. Expected outcome: 0 .. Speed *
    /// dt.
    internal static float StepMetres(float dt, float flatDistanceToGoal)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"LedgeRules.StepMetres(dt={dt}, flatDistanceToGoal={flatDistanceToGoal})");
        }

        {
            float max = Math.Max(0f, Math.Min(Speed * Math.Max(dt, 0f), flatDistanceToGoal));
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"LedgeRules.StepMetres: returns {max} (line 55)");
            }

            return max;
        }
    }

    /// The ledge walk ends: the troll arrived, it ran out of time, or it stalled. Expected outcome: true when any of
    /// the three holds.
    internal static bool Done(float flatDistanceToGoal, float elapsedSeconds, float stalledSeconds)
    {
        if (RuleLog.Due("LedgeRules.Done", 2d))
        {
            RuleLog.Every("LedgeRules.Done", 2d,
                $"LedgeRules.Done(flatDistanceToGoal={flatDistanceToGoal}, elapsedSeconds={elapsedSeconds}, " +
                $"stalledSeconds={stalledSeconds})");
        }

        {
            bool done = flatDistanceToGoal <= ArriveMetres || elapsedSeconds >= MaxSeconds ||
                        stalledSeconds >= StallSeconds;
            if (RuleLog.Due("LedgeRules.Done:62", 2d))
            {
                RuleLog.Every("LedgeRules.Done:62", 2d, $"LedgeRules.Done: returns {done} (line 62)");
            }

            return done;
        }
    }

    /// How a ledge walk ended, for the log and the test counters. Expected outcome: "arrived" within ArriveMetres of
    /// the goal, else "timeout" at MaxSeconds, else "stalled" at StallSeconds, else "running".
    internal static string Outcome(float flatDistanceToGoal, float elapsedSeconds, float stalledSeconds)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"LedgeRules.Outcome(flatDistanceToGoal={flatDistanceToGoal}, elapsedSeconds={elapsedSeconds}, " +
                $"stalledSeconds={stalledSeconds})");
        }

        if (flatDistanceToGoal <= ArriveMetres)
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"LedgeRules.Outcome: returns \"arrived\" (line 71) - inputs " +
                        $"(flatDistanceToGoal={flatDistanceToGoal}, elapsedSeconds={elapsedSeconds}, " +
                        $"stalledSeconds={stalledSeconds})");
                }

                return "arrived";
            }
        }

        if (elapsedSeconds >= MaxSeconds)
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"LedgeRules.Outcome: returns \"timeout\" (line 76) - inputs " +
                        $"(flatDistanceToGoal={flatDistanceToGoal}, elapsedSeconds={elapsedSeconds}, " +
                        $"stalledSeconds={stalledSeconds})");
                }

                return "timeout";
            }
        }

        {
            string outcomeResult = stalledSeconds >= StallSeconds ? "stalled" : "running";
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"LedgeRules.Outcome: returns {outcomeResult} (line 79)");
            }

            return outcomeResult;
        }
    }
}
