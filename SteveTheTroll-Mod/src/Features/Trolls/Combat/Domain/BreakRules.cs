// BreakRules.cs - D-120 .. D-126 (user 2026-10-28 batch, all 1.0.0): pure rules (no Unity / Valheim ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>
///     D-120 .. D-126 (user 2026-10-28 batch, all 1.0.0): pure rules (no Unity / Valheim types, unit-tested) for what
///     the Troll Club and tamed trolls may break, the boosted spawns' item set, the global taming cap, the set's
///     stagger resistance and the tamed trolls' swim speed.
/// </summary>
public static partial class BreakRules
{
    /// D-120: prefab name starts the Troll Club breaks (case-insensitive): Yggdrasil shoots, scorched (Ashlands) trees,
    /// giant remains, petrified Gammeltrolls. Timberwood trees are found by their drops (TimberDrop) because their
    /// prefab names vary. Timberwood's item prefab is "Frostwood" (user 2026-10-28: "Timberwood has prefab:
    /// Frostwood").
    internal const string TimberwoodItem = "Frostwood";

    internal const string LogSet = "Log";
    internal const string UnarmedSet = "Unarmed";

    internal const int GlobalTameCap = 15;

    internal const float SetStaggerResistance = 0.75f;

    internal const float WadeDepth = 1.5f;
    internal const float WadeFactor = 3f;
    internal const float WadeLeaveMargin = 0.3f;

    internal const float WaterKeepDistance = 15f;
    internal const float WaterKeepBand = 1.5f;
    internal const float InWaterDepth = 0.4f;

    public static readonly string[] ClubPrefixes =
    {
        "YggaShoot", "yggashoot_log", "AshlandsTree", "giant_skull", "giant_ribs", "DN_gammeltroll",
        "TrollFrost_Dead"
    }; // T-220: the Petrified Gammeltroll prefab is TrollFrost_Dead (DN_gammeltroll* are location names)

    /// D-124: Ashlands fortress wall pieces a 2-star tamed troll may break (WearNTear). The Troll Club never damages
    /// them.
    public static readonly string[] FortressWallPrefixes =
        { "Ashlands_Wall", "Ashlands_WallBlock", "Ashlands_Fortress_Wall" };

    /// D-172 (user 2026-11-02: "Protect player pieces" - run 151111: rage swings at world objects next to a
    /// player-built wall ring damaged 5 walls by 38-48 %): a tamed troll's hit never damages a piece a player built
    /// (Ashlands fortress walls are not player-built, so a 2-star troll still breaks those, D-124). Expected outcome:
    /// false = the hit is dropped.
    public static bool TrollHitDamagesPiece(bool attackerIsTamedTroll, bool placedByPlayer)
    {
        if (RuleLog.Due("BreakRules.TrollHitDamagesPiece", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.TrollHitDamagesPiece", RuleLog.StatusSeconds,
                $"BreakRules.TrollHitDamagesPiece(attackerIsTamedTroll={attackerIsTamedTroll}, " +
                $"placedByPlayer={placedByPlayer})");
        }

        bool trollHitDamagesPiece = !(attackerIsTamedTroll && placedByPlayer);
        if (RuleLog.Due("BreakRules.TrollHitDamagesPiece:42", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.TrollHitDamagesPiece:42", RuleLog.StatusSeconds,
                $"BreakRules.TrollHitDamagesPiece: returns {trollHitDamagesPiece}");
        }

        return trollHitDamagesPiece;
    }

    /// The prefab part of an instance name ("YggaShoot1(Clone)" -> "YggaShoot1"). Expected outcome: never null.
    public static string PrefabName(string name)
    {
        if (RuleLog.Due("BreakRules.PrefabName", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.PrefabName", RuleLog.StatusSeconds, $"BreakRules.PrefabName(name={name})");
        }

        if (string.IsNullOrEmpty(name))
        {
            if (RuleLog.Due("BreakRules.PrefabName:51", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BreakRules.PrefabName:51", RuleLog.StatusSeconds,
                    $"BreakRules.PrefabName: returns \"\" - inputs (name={name})");
            }

            return "";
        }

        int i = name.IndexOf('(');
        string prefabName = (i >= 0 ? name.Substring(0, i) : name).Trim();
        if (RuleLog.Due("BreakRules.PrefabName:55", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.PrefabName:55", RuleLog.StatusSeconds,
                $"BreakRules.PrefabName: returns {prefabName}");
        }

        return prefabName;
    }

    private static bool StartsWithAny(string name, string[] prefixes)
    {
        if (RuleLog.Due("BreakRules.StartsWithAny", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.StartsWithAny", RuleLog.StatusSeconds,
                $"BreakRules.StartsWithAny(name={name}, prefixes={prefixes})");
        }

        string n = PrefabName(name);
        if (n.Length == 0)
        {
            if (RuleLog.Due("BreakRules.StartsWithAny:64", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BreakRules.StartsWithAny:64", RuleLog.StatusSeconds,
                    $"BreakRules.StartsWithAny: returns false - inputs (name={name}, " +
                    $"prefixes={prefixes})");
            }

            return false;
        }

        foreach (string p in prefixes)
        {
            if (n.StartsWith(p, StringComparison.OrdinalIgnoreCase))
            {
                if (RuleLog.Due("BreakRules.StartsWithAny:71", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("BreakRules.StartsWithAny:71", RuleLog.StatusSeconds,
                        $"BreakRules.StartsWithAny: returns true - inputs (name={name}, " +
                        $"prefixes={prefixes})");
                }

                return true;
            }
        }

        if (RuleLog.Due("BreakRules.StartsWithAny:75", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.StartsWithAny:75", RuleLog.StatusSeconds,
                $"BreakRules.StartsWithAny: returns false - inputs (name={name}, prefixes={prefixes})");
        }

        return false;
    }

    /// A drop item name that is Timberwood: the prefab "Frostwood" (or a "timber" material). Expected outcome: true for
    /// "Frostwood", false for "Wood".
    public static bool TimberDrop(string item)
    {
        if (RuleLog.Due("BreakRules.TimberDrop", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.TimberDrop", RuleLog.StatusSeconds, $"BreakRules.TimberDrop(item={item})");
        }

        if (string.IsNullOrEmpty(item))
        {
            if (RuleLog.Due("BreakRules.TimberDrop:84", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BreakRules.TimberDrop:84", RuleLog.StatusSeconds,
                    $"BreakRules.TimberDrop: returns false - inputs (item={item})");
            }

            return false;
        }

        return string.Equals(item, TimberwoodItem, StringComparison.OrdinalIgnoreCase) ||
               item.IndexOf("timber", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// D-120: the Troll Club hit on this object gets its full chop / pickaxe at any tool tier. Expected outcome: true
    /// for the listed prefabs and for a tree / log that drops timber.
    public static bool ClubTarget(string name, bool dropsTimber)
    {
        if (RuleLog.Due("BreakRules.ClubTarget", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.ClubTarget", RuleLog.StatusSeconds,
                $"BreakRules.ClubTarget(name={name}, dropsTimber={dropsTimber})");
        }

        bool clubTarget = dropsTimber || StartsWithAny(name, ClubPrefixes);
        if (RuleLog.Due("BreakRules.ClubTarget:96", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.ClubTarget:96", RuleLog.StatusSeconds,
                $"BreakRules.ClubTarget: returns {clubTarget}");
        }

        return clubTarget;
    }

    /// D-124: an Ashlands fortress wall piece. Expected outcome: true for "Ashlands_Wall_2x2(Clone)", false for
    /// "Ashlands_Ruins_Wall".
    public static bool FortressWall(string name)
    {
        if (RuleLog.Due("BreakRules.FortressWall", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.FortressWall", RuleLog.StatusSeconds, $"BreakRules.FortressWall(name={name})");
        }

        bool startsWithAny = StartsWithAny(name, FortressWallPrefixes);
        if (RuleLog.Due("BreakRules.FortressWall:103", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.FortressWall:103", RuleLog.StatusSeconds,
                $"BreakRules.FortressWall: returns {startsWithAny}");
        }

        return startsWithAny;
    }

    /// User 2026-11-15 ("Trolls mine Petrified Gammeltroll" switch): the object is a Petrified Gammeltroll. Expected
    /// outcome: true for "TrollFrost_Dead(Clone)" (the real prefab) and the older "DN_gammeltroll(Clone)".
    public static bool PetrifiedGammeltroll(string name)
    {
        if (RuleLog.Due("BreakRules.PetrifiedGammeltroll", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.PetrifiedGammeltroll", RuleLog.StatusSeconds, $"BreakRules.PetrifiedGammeltroll(name={name})");
        }

        bool startsWithAny = StartsWithAny(name, new[] { "DN_gammeltroll", "TrollFrost_Dead", "TrollFrost_Frac" });
        if (RuleLog.Due("BreakRules.PetrifiedGammeltroll:110", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.PetrifiedGammeltroll:110", RuleLog.StatusSeconds,
                $"BreakRules.PetrifiedGammeltroll: returns {startsWithAny}");
        }

        return startsWithAny;
    }

    /// D-124: tamed trolls with 2 stars (level 3) break fortress walls. Expected outcome: level 3 or more.
    public static bool BreaksWalls(int level)
    {
        if (RuleLog.Due("BreakRules.BreaksWalls", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BreaksWalls", RuleLog.StatusSeconds, $"BreakRules.BreaksWalls(level={level})");
        }

        bool breaksWalls = level >= 3;
        if (RuleLog.Due("BreakRules.BreaksWalls:117", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BreaksWalls:117", RuleLog.StatusSeconds,
                $"BreakRules.BreaksWalls: returns {breaksWalls}");
        }

        return breaksWalls;
    }

    /// The hit damage used for chop and pickaxe on a special target: the highest of the given damages. Expected
    /// outcome: >= 0.
    public static float BreakDamage(float a, float b, float c)
    {
        if (RuleLog.Due("BreakRules.BreakDamage", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BreakDamage", RuleLog.StatusSeconds, $"BreakRules.BreakDamage(a={a}, b={b}, c={c})");
        }

        float m = a > b ? a : b;
        m = m > c ? m : c;
        float breakDamage = m > 0f ? m : 0f;
        if (RuleLog.Due("BreakRules.BreakDamage:126", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BreakDamage:126", RuleLog.StatusSeconds,
                $"BreakRules.BreakDamage: returns {breakDamage}");
        }

        return breakDamage;
    }

    /// D-121 (user: with 0-1 tamed trolls and no set power every mod-spawned troll has a club; with the set power 50 %
    /// unarmed / 50 % club): the item set of a boosted spawn from a roll 0 ..&lt; 1. Expected outcome: "Log" or
    /// "Unarmed".
    public static string BoostedSet(bool setActive, float roll)
    {
        if (RuleLog.Due("BreakRules.BoostedSet", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BoostedSet", RuleLog.StatusSeconds, $"BreakRules.BoostedSet(setActive={setActive}, roll={roll})");
        }

        if (!setActive)
        {
            const string logSet = LogSet;
            if (RuleLog.Due("BreakRules.BoostedSet:136", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BreakRules.BoostedSet:136", RuleLog.StatusSeconds,
                    $"BreakRules.BoostedSet: returns {logSet}");
            }

            return logSet;
        }

        string boostedSet = roll < 0.5f ? UnarmedSet : LogSet;
        if (RuleLog.Due("BreakRules.BoostedSet:139", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BoostedSet:139", RuleLog.StatusSeconds,
                $"BreakRules.BoostedSet: returns {boostedSet}");
        }

        return boostedSet;
    }

    /// D-123 (user: "no more than 15 trolls tamed globally per player"): another troll may be tamed. Expected outcome:
    /// living &lt; cap.
    public static bool MayTameMore(int living, int cap)
    {
        if (RuleLog.Due("BreakRules.MayTameMore", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.MayTameMore", RuleLog.StatusSeconds, $"BreakRules.MayTameMore(living={living}, cap={cap})");
        }

        bool mayTameMore = living < (cap < 1 ? 1 : cap);
        if (RuleLog.Due("BreakRules.MayTameMore:146", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.MayTameMore:146", RuleLog.StatusSeconds,
                $"BreakRules.MayTameMore: returns {mayTameMore}");
        }

        return mayTameMore;
    }

    /// D-125: stagger damage the set wearer takes (resistance 0 .. 1). Expected outcome: damage x (1 - resistance),
    /// never negative.
    public static float StaggerTaken(float damage, float resistance)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"BreakRules.StaggerTaken(damage={damage}, resistance={resistance})");
        }

        if (resistance < 0f)
        {
            resistance = 0f;
        }

        if (resistance > 1f)
        {
            resistance = 1f;
        }

        float d = damage * (1f - resistance);
        float staggerTaken = d > 0f ? d : 0f;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"BreakRules.StaggerTaken: returns {staggerTaken}");
        }

        return staggerTaken;
    }

    /// D-131 (user: "when they enter water, they are to keep 15m away from the player at all times"): the troll counts
    /// as in water while the game has it swimming or the water at its feet is deeper than InWaterDepth (knee deep).
    /// Expected outcome: true in water.
    public static bool InWater(float depth, bool swimming)
    {
        if (RuleLog.Due("BreakRules.InWater", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.InWater", RuleLog.StatusSeconds, $"BreakRules.InWater(depth={depth}, swimming={swimming})");
        }

        bool inWater = swimming || depth > InWaterDepth;
        if (RuleLog.Due("BreakRules.InWater:172", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.InWater:172", RuleLog.StatusSeconds, $"BreakRules.InWater: returns {inWater}");
        }

        return inWater;
    }

    /// D-131: the troll stands still on the ring when it is within WaterKeepBand of the keep distance (no
    /// back-and-forth);
    /// otherwise it moves to the ring point (away when closer, after the player when farther). Expected outcome: true =
    /// hold.
    public static bool HoldsRing(float distance, float keep)
    {
        if (RuleLog.Due("BreakRules.HoldsRing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.HoldsRing", RuleLog.StatusSeconds, $"BreakRules.HoldsRing(distance={distance}, keep={keep})");
        }

        bool holdsRing = distance >= keep - WaterKeepBand && distance <= keep + WaterKeepBand;
        if (RuleLog.Due("BreakRules.HoldsRing:180", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.HoldsRing:180", RuleLog.StatusSeconds,
                $"BreakRules.HoldsRing: returns {holdsRing}");
        }

        return holdsRing;
    }

    /// D-131: how far the troll is behind the ring (for the D-130 swim catch-up). Expected outcome: distance - keep,
    /// never below 0.
    public static float BehindRing(float distance, float keep)
    {
        if (RuleLog.Due("BreakRules.BehindRing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BehindRing", RuleLog.StatusSeconds, $"BreakRules.BehindRing(distance={distance}, keep={keep})");
        }

        float d = distance - (keep > 0f ? keep : 0f);
        float behindRing = d > 0f ? d : 0f;
        if (RuleLog.Due("BreakRules.BehindRing:188", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.BehindRing:188", RuleLog.StatusSeconds,
                $"BreakRules.BehindRing: returns {behindRing}");
        }

        return behindRing;
    }

    /// D-129 (user: "make them walk at 3x speed when they are in 1.5m into the water"): the troll wades now. Starts at
    /// `wadeDepth` of water, stops below wadeDepth - WadeLeaveMargin (no flapping at the edge); never while the game
    /// has it swimming. Expected outcome: wading or not.
    public static bool Wading(bool wasWading, float depth, float wadeDepth, bool swimming)
    {
        if (RuleLog.Due("BreakRules.Wading", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.Wading", RuleLog.StatusSeconds,
                $"BreakRules.Wading(wasWading={wasWading}, depth={depth}, wadeDepth={wadeDepth}, swimming={swimming})");
        }

        if (swimming)
        {
            if (RuleLog.Due("BreakRules.Wading:198", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BreakRules.Wading:198", RuleLog.StatusSeconds,
                    $"BreakRules.Wading: returns false - inputs (wasWading={wasWading}, " +
                    $"depth={depth}, wadeDepth={wadeDepth}, swimming={swimming})");
            }

            return false;
        }

        bool wadingResult = depth >= (wasWading ? wadeDepth - WadeLeaveMargin : wadeDepth);
        if (RuleLog.Due("BreakRules.Wading:201", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BreakRules.Wading:201", RuleLog.StatusSeconds, $"BreakRules.Wading: returns {wadingResult}");
        }

        return wadingResult;
    }
}
