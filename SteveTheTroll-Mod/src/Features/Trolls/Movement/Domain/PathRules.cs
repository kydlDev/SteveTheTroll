// PathRules.cs - D-179 (user 2026-11-05: pathing in cluttered spots, "do 1-2 and 4 now"): the pure ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Movement.Domain;

/// <summary>
///     D-179 (user 2026-11-05: pathing in cluttered spots, "do 1-2 and 4 now"): the pure rules of the troll's own path
///     finding in clutter - which blocker a troll simply pushes through (1), how a feeler heading is scored (2) and how
///     long a remembered bad spot counts (4). Game-free and unit-tested; TrollPath reads the world.
/// </summary>
internal static class PathRules
{
    internal const float FeelerLength = 10f,
        MinUsefulRun = 3f,
        BadSpotRadius = 4f,
        BadSpotPenalty = 6f,
        BadSpotSeconds = 120f;

    internal const int MaxBadSpots = 64;

    /// Feeler headings, degrees left (-) / right (+) of the straight line to the goal.
    internal static readonly float[] FeelerAngles = { 0f, -20f, 20f, -40f, 40f, -60f, 60f, -90f, 90f };

    private static readonly string[] SmallWords =
        { "small", "bush", "sapling", "shrub", "stub", "log", "branch", "fern", "vines" };

    /// 1: a blocker the troll breaks with a swing and walks on - natural (no piece, no creature, no rock) and small:
    /// any log, stump, bush, sapling, or a tree whose prefab name says small. Big trees and rocks are not pushed
    /// through (a detour is cheaper). Expected outcome: true only for small natural things.
    internal static bool PushThrough(string prefab, bool destructible, bool isPiece, bool isCreature, bool isRock,
        bool isTreeLog)
    {
        if (RuleLog.Due("PathRules.PushThrough", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PathRules.PushThrough", RuleLog.StatusSeconds,
                $"PathRules.PushThrough(prefab={prefab}, destructible={destructible}, isPiece={isPiece}, " +
                $"isCreature={isCreature}, isRock={isRock}, isTreeLog={isTreeLog})");
        }

        bool stays = isPiece || isCreature || isRock;
        if (!destructible || stays || string.IsNullOrEmpty(prefab))
        {
            if (RuleLog.Due("PathRules.PushThrough:28", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PathRules.PushThrough:28", RuleLog.StatusSeconds,
                    $"PathRules.PushThrough: returns false - inputs (prefab={prefab}, " +
                    $"destructible={destructible}, isPiece={isPiece}, isCreature={isCreature}, " +
                    $"isRock={isRock}, isTreeLog={isTreeLog})");
            }

            return false;
        }

        if (isTreeLog)
        {
            if (RuleLog.Due("PathRules.PushThrough:33", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PathRules.PushThrough:33", RuleLog.StatusSeconds,
                    $"PathRules.PushThrough: returns true - inputs (prefab={prefab}, " +
                    $"destructible={destructible}, isPiece={isPiece}, isCreature={isCreature}, " +
                    $"isRock={isRock}, isTreeLog={isTreeLog})");
            }

            return true;
        }

        // 2026-11-27 (advanced benchmark: 9 B allocated per call): ToLowerInvariant made a new string on every call;
        // the case-insensitive search needs none
        foreach (string w in SmallWords)
        {
            if (prefab.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (RuleLog.Due("PathRules.PushThrough:41", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("PathRules.PushThrough:41", RuleLog.StatusSeconds,
                        $"PathRules.PushThrough: returns true - inputs (prefab={prefab}, " +
                        $"destructible={destructible}, isPiece={isPiece}, isCreature={isCreature}, " +
                        $"isRock={isRock}, isTreeLog={isTreeLog})");
                }

                return true;
            }
        }

        if (RuleLog.Due("PathRules.PushThrough:45", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PathRules.PushThrough:45", RuleLog.StatusSeconds,
                $"PathRules.PushThrough: returns false - inputs (prefab={prefab}, " +
                $"destructible={destructible}, isPiece={isPiece}, isCreature={isCreature}, isRock={isRock}, " +
                $"isTreeLog={isTreeLog})");
        }

        return false;
    }

    /// 2: the score of one feeler heading - how far the troll can walk that way (capped at FeelerLength) times how much
    /// of it leads to the goal (cosine of the angle, at least 0.15 so a free side heading still beats a blocked
    /// straight one), minus the cost of a bad spot on the way. A heading shorter than MinUsefulRun scores nothing.
    /// Expected outcome: higher = better; float.MinValue = useless.
    internal static float FeelerScore(float freeMetres, float angleDegrees, bool passesBadSpot)
    {
        if (RuleLog.Due("PathRules.FeelerScore", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PathRules.FeelerScore", RuleLog.StatusSeconds,
                $"PathRules.FeelerScore(freeMetres={freeMetres}, angleDegrees={angleDegrees}, " +
                $"passesBadSpot={passesBadSpot})");
        }

        float free = Math.Min(Math.Max(freeMetres, 0f), FeelerLength);
        if (free < MinUsefulRun)
        {
            const float minValue = float.MinValue;
            if (RuleLog.Due("PathRules.FeelerScore:57", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PathRules.FeelerScore:57", RuleLog.StatusSeconds,
                    $"PathRules.FeelerScore: returns {minValue}");
            }

            return minValue;
        }

        double progress = Math.Cos(angleDegrees * Math.PI / 180.0);
        float feelerScore = (float)(free * Math.Max(progress, 0.15)) - (passesBadSpot ? BadSpotPenalty : 0f);
        if (RuleLog.Due("PathRules.FeelerScore:61", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PathRules.FeelerScore:61", RuleLog.StatusSeconds,
                $"PathRules.FeelerScore: returns {feelerScore}");
        }

        return feelerScore;
    }

    /// 4: a remembered bad spot still counts. Expected outcome: true for BadSpotSeconds after it was recorded.
    internal static bool StillBad(float recordedAt, float now)
    {
        if (RuleLog.Due("PathRules.StillBad", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PathRules.StillBad", RuleLog.StatusSeconds, $"PathRules.StillBad(recordedAt={recordedAt}, now={now})");
        }

        bool stillBad = now - recordedAt < BadSpotSeconds;
        if (RuleLog.Due("PathRules.StillBad:68", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PathRules.StillBad:68", RuleLog.StatusSeconds, $"PathRules.StillBad: returns {stillBad}");
        }

        return stillBad;
    }
}
