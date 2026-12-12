using System;
using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Taming.Domain;

// Size split of TamingRules (PROJECT_RULES 7): the members of TamingRules.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TamingRules
{
    /// D-059: where on the segment a..b (x / z, metres) the point p is nearest, as 0..1 (0 for a zero-length segment).
    public static float SegmentT(float ax, float az, float bx, float bz, float px, float pz)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.SegmentT(ax={ax}, az={az}, bx={bx}, bz={bz}, px={px}, pz={pz})");
        }

        float dx = bx - ax, dz = bz - az, len2 = dx * dx + dz * dz;
        if (len2 < 1e-6f)
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"TamingRules.SegmentT: returns 0f (line 205) - inputs (ax={ax}, az={az}, bx={bx}, bz={bz}, " +
                        $"px={px}, pz={pz})");
                }

                return 0f;
            }
        }

        float t = ((px - ax) * dx + (pz - az) * dz) / len2;
        {
            float segmentT = Math.Max(0f, Math.Min(1f, t));
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TamingRules.SegmentT: returns {segmentT} (line 209)");
            }

            return segmentT;
        }
    }


    /// D-044: "Steve 1", "Spencer 2", ...: the lowest number of `baseName` not used by a living troll's name in
    /// `taken`.
    public static string NextName(string baseName, IEnumerable<string> taken)
    {
        if (RuleLog.Due("TamingRules.NextName", 2d))
        {
            RuleLog.Every("TamingRules.NextName", 2d, $"TamingRules.NextName(baseName={baseName}, taken={taken})");
        }

        var used = new HashSet<string>();
        if (taken != null)
        {
            foreach (string t in taken)
            {
                if (t != null)
                {
                    used.Add(t);
                }
            }
        }

        for (int i = 1; i < 10000; i++)
        {
            string n = baseName + " " + i;
            if (!used.Contains(n))
            {
                {
                    string nextName = n;
                    if (RuleLog.Due("TamingRules.NextName:233", 2d))
                    {
                        RuleLog.Every("TamingRules.NextName:233", 2d,
                            $"TamingRules.NextName: returns {nextName} (line 233)");
                    }

                    return nextName;
                }
            }
        }

        {
            string nextNameResult = baseName;
            if (RuleLog.Due("TamingRules.NextName:237", 2d))
            {
                RuleLog.Every("TamingRules.NextName:237", 2d,
                    $"TamingRules.NextName: returns {nextNameResult} (line 237)");
            }

            return nextNameResult;
        }
    }


    /// D-050 (user: "focus the fallen trees before going for trees that are still up"): a lower tier ALWAYS wins,
    /// distance (m) only decides inside a tier. Expected outcome: the score (lower = better), or MaxValue for TierNone.
    public static float SourceScore(int tier, float distance)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.SourceScore(tier={tier}, distance={distance})");
        }

        if (tier < 0)
        {
            {
                float maxValue = float.MaxValue;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TamingRules.SourceScore: returns {maxValue} (line 247)");
                }

                return maxValue;
            }
        }

        {
            float sourceScore = tier * TierStep + (distance < 0f ? 0f : distance);
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TamingRules.SourceScore: returns {sourceScore} (line 250)");
            }

            return sourceScore;
        }
    }


    /// D-050: "other" sources (Destructible stumps, saplings, bushes) only count when at least minHeight metres tall -
    /// bushes and ground debris made the troll slap the ground (TEST-021). Logs, rocks and trees always count.
    public static int Tier(bool log, bool rock, bool tree, float height, float minHeight)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"TamingRules.Tier(log={log}, rock={rock}, tree={tree}, height={height}, minHeight={minHeight})");
        }

        if (log || rock)
        {
            {
                int tierLog = TierLog;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TamingRules.Tier: returns {tierLog} (line 260)");
                }

                return tierLog;
            }
        }

        if (tree)
        {
            {
                int tierTree = TierTree;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TamingRules.Tier: returns {tierTree} (line 265)");
                }

                return tierTree;
            }
        }

        {
            int tierResult = height >= minHeight ? TierOther : TierNone;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TamingRules.Tier: returns {tierResult} (line 268)");
            }

            return tierResult;
        }
    }


    /// D-153 (user 2026-10-31: "make them not attack young trees / bushes in meadows / black forest"): saplings and
    /// bushes by prefab name - Bush01, Bush02_en, shrub_2, Beech_small1, FirTree_small, ...sapling... A yggdrasil shoot
    /// ("YggaShoot_small1") is NOT young growth: it is the top of the default priority. Expected outcome: false for
    /// blank names.
    public static bool IsYoungGrowth(string prefabName)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.IsYoungGrowth(prefabName={prefabName})");
        }

        if (string.IsNullOrEmpty(prefabName))
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"TamingRules.IsYoungGrowth: returns false (line 278) - inputs (prefabName={prefabName})");
                }

                return false;
            }
        }

        if (prefabName.StartsWith("YggaShoot", StringComparison.OrdinalIgnoreCase))
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"TamingRules.IsYoungGrowth: returns false (line 283) - inputs (prefabName={prefabName})");
                }

                return false;
            }
        }

        return prefabName.StartsWith("Bush", StringComparison.OrdinalIgnoreCase)
               || prefabName.StartsWith("shrub", StringComparison.OrdinalIgnoreCase)
               || prefabName.IndexOf("_small", StringComparison.OrdinalIgnoreCase) >= 0
               || prefabName.IndexOf("sapling", StringComparison.OrdinalIgnoreCase) >= 0;
    }


    /// Progress 0..100 % for logs (total &lt;= 0 counts as done).
    public static int Percent(float remaining, float total)
    {
        if (RuleLog.Due("TamingRules.Percent", 2d))
        {
            RuleLog.Every("TamingRules.Percent", 2d, $"TamingRules.Percent(remaining={remaining}, total={total})");
        }

        if (total <= 0f)
        {
            {
                if (RuleLog.Due("TamingRules.Percent:298", 2d))
                {
                    RuleLog.Every("TamingRules.Percent:298", 2d,
                        $"TamingRules.Percent: returns 100 (line 298) - inputs (remaining={remaining}, total={total})");
                }

                return 100;
            }
        }

        float p = (1f - remaining / total) * 100f;
        if (p < 0f)
        {
            p = 0f;
        }

        if (p > 100f)
        {
            p = 100f;
        }

        {
            int percent = (int)p;
            if (RuleLog.Due("TamingRules.Percent:312", 2d))
            {
                RuleLog.Every("TamingRules.Percent:312", 2d,
                    $"TamingRules.Percent: returns {percent} (line 312)");
            }

            return percent;
        }
    }


    /// TEST-048 / TEST-049: adds the items of `found` to `into`, each once (`seen` is a scratch set, cleared here).
    /// Only `found` is checked - the caller keeps `found` disjoint from `into` (TrollZones: kept zones outside the
    /// game's near list). Expected outcome: how many were added (= into grew by exactly that much).
    internal static int AddDistinct<T>(List<T> into, List<T> found, HashSet<T> seen)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.AddDistinct(into={into}, found={found}, seen={seen})");
        }

        if (into == null || found == null || seen == null)
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"TamingRules.AddDistinct: returns 0 (line 323) - inputs (into={into}, found={found}, " +
                        $"seen={seen})");
                }

                return 0;
            }
        }

        seen.Clear();
        int before = into.Count;
        foreach (T x in found)
        {
            if (seen.Add(x))
            {
                into.Add(x);
            }
        }

        {
            int addDistinct = into.Count - before;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TamingRules.AddDistinct: returns {addDistinct} (line 336)");
            }

            return addDistinct;
        }
    }


    /// D-111: the animator speed of a FREE tamed troll (the game has just put it back to 1): 1 becomes the factor. A
    /// freeze frame (the hit pause, speed below 0.01) and any other speed the game set stay as they are. Expected
    /// outcome: the speed to use.
    internal static float FreeAnimSpeed(float gameSpeed, float factor)
    {
        if (RuleLog.Due("TamingRules.FreeAnimSpeed", 2d))
        {
            RuleLog.Every("TamingRules.FreeAnimSpeed", 2d,
                $"TamingRules.FreeAnimSpeed(gameSpeed={gameSpeed}, factor={factor})");
        }

        if (gameSpeed < 0.01f || factor <= 0f)
        {
            {
                float freeAnimSpeed = gameSpeed;
                if (RuleLog.Due("TamingRules.FreeAnimSpeed:346", 2d))
                {
                    RuleLog.Every("TamingRules.FreeAnimSpeed:346", 2d,
                        $"TamingRules.FreeAnimSpeed: returns {freeAnimSpeed} (line 346)");
                }

                return freeAnimSpeed;
            }
        }

        {
            float freeAnimSpeedResult = Math.Abs(gameSpeed - 1f) < 0.0001f ? factor : gameSpeed;
            if (RuleLog.Due("TamingRules.FreeAnimSpeed:349", 2d))
            {
                RuleLog.Every("TamingRules.FreeAnimSpeed:349", 2d,
                    $"TamingRules.FreeAnimSpeed: returns {freeAnimSpeedResult} (line 349)");
            }

            return freeAnimSpeedResult;
        }
    }


    /// D-111: an attack clip's speed event (scale) for a tamed troll. Expected outcome: scale x factor (factor 0 or
    /// less = the clip's own scale).
    internal static float AttackAnimSpeed(float scale, float factor)
    {
        if (RuleLog.Due("TamingRules.AttackAnimSpeed", 2d))
        {
            RuleLog.Every("TamingRules.AttackAnimSpeed", 2d,
                $"TamingRules.AttackAnimSpeed(scale={scale}, factor={factor})");
        }

        {
            float attackAnimSpeed = factor > 0f ? scale * factor : scale;
            if (RuleLog.Due("TamingRules.AttackAnimSpeed:356", 2d))
            {
                RuleLog.Every("TamingRules.AttackAnimSpeed:356", 2d,
                    $"TamingRules.AttackAnimSpeed: returns {attackAnimSpeed} (line 356)");
            }

            return attackAnimSpeed;
        }
    }


    /// What a troll does in one taming tick.
    internal enum Step
    {
        Nothing,
        CountDown,
        CallOwnTroll
    }
}
