// TrollFarming.cs - T-008d step 1 (D-038 / D-044, "Go farm"): a tamed troll gathers its focus item. It ...

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     T-008d step 1 (D-038 / D-044, "Go farm"): a tamed troll gathers its focus item. It looks for the nearest source
///     within FarmRange of where it was sent (then of the owner's bed): standing trees / logs (TreeBase -> m_logPrefab
///     -> TreeLog -> m_subLogPrefab ... drops), rocks (MineRock5 / MineRock) and other destructibles (DropOnDestroyed)
///     whose drop tables contain the item. No focus
///     = the D-038
///     priority (D-058: TrollFocus.DefaultOrder - Yggdrasil wood, ancient bark, iron scrap, birch, silver, copper,
///     pine, oak, tin, wood). Steering: postfix on MonsterAI.UpdateAI (the last MoveTo of the frame wins -> since D-048
///     a prefix that replaces the AI step while farming); a fight (target creature) or a follow order ends / pauses
///     farming. Drops stay on the ground until the backpack (T-008c) exists.
/// </summary>
internal static partial class TrollFarming
{
    internal const int VerdictTaken = 2;
    private const int MaxDepth = 4;

    private const float MinOtherHeight = 1.2f;

    private static readonly Func<BaseAI, float, Vector3, float, bool, bool>
        MoveTo = ValheimTrollMovement.MoveToFn; // D-171 (P9): one definition

    private static readonly Action<BaseAI, Vector3> LookAt = ValheimTrollMovement.LookAtFn;

    private static readonly Dictionary<int, FarmSourceCache> Known = new();

    internal static readonly Dictionary<int, FarInfo> FarKnown = new();
    internal static readonly Dictionary<long, bool> FarYields = new();
    internal static readonly List<ZDO> FarZdos = new();

    // ZDOMan.FindObjects(sector, list, visitedSectorIndices) is private in the game: the ZDOs of ONE zone (loaded or
    // not), whatever this session knows of it
    internal static readonly MethodInfo FindObjectsMethod = AccessTools.Method(typeof(ZDOMan), "FindObjects");

    internal static bool _farWarned;

    private static readonly FieldInfo HitAreas = AccessTools.Field(typeof(MineRock5), "m_hitAreas");

    /// Nearest source of `item` within range of `center` the troll's weapon tier can damage. Expected outcome: the
    /// source or null. The last search, for the in-game test World_FarmScan.
    internal static string LastScan { get; set; } = "";

    internal static bool LastScanFull { get; set; }

    internal static string LastFar { get; set; } = "";

    /// In-game test Startup_TamingReflection. Expected outcome: whether both delegates were found.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarming.SelfCheck: entered (tick {Environment.TickCount})");
        }

        bool selfCheck = MoveTo != null && LookAt != null;
        if (RuleLog.Due("TrollFarming.SelfCheck:86", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.SelfCheck:86", RuleLog.StatusSeconds,
                $"TrollFarming.SelfCheck: returns {selfCheck}");
        }

        return selfCheck;
    }

    /// The item the troll farms now ("" = not farming).
    internal static string Farming(Character troll)
    {
        if (RuleLog.Due("TrollFarming.Farming", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Farming", RuleLog.StatusSeconds, $"TrollFarming.Farming(troll={troll})");
        }

        TrollFarmer f = troll != null ? troll.GetComponent<TrollFarmer>() : null;
        string farmingResult = f != null ? f.CurrentItem : "";
        if (RuleLog.Due("TrollFarming.Farming:107", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Farming:107", RuleLog.StatusSeconds,
                $"TrollFarming.Farming: returns {farmingResult}");
        }

        return farmingResult;
    }

    /// The source's drop table contains `item` (through felled trees and their log pieces and what a destructible turns
    /// into, 4 levels deep).
    internal static bool Yields(GameObject source, string item, int depth = 0)
    {
        bool yields = false;
        if (source != null && depth <= MaxDepth)
        {
            TreeBase tree = source.GetComponent<TreeBase>();
            TreeLog log = tree != null ? null : source.GetComponent<TreeLog>();
            if (tree != null)
            {
                yields = Has(tree.m_dropWhenDestroyed, item) || Yields(tree.m_logPrefab, item, depth + 1);
            }
            else if (log != null)
            {
                yields = Has(log.m_dropWhenDestroyed, item) || Yields(log.m_subLogPrefab, item, depth + 1);
            }
            else
            {
                yields = YieldsRock(source, item, depth);
            }
        }

        if (RuleLog.Due("TrollFarming.Yields:140", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Yields:140", RuleLog.StatusSeconds,
                $"TrollFarming.Yields: returns {yields} - inputs (source={source}, item={item}, " +
                $"depth={depth})");
        }

        return yields;
    }

    // Not a tree or a log: a mine rock, an object that drops items when destroyed, or one that turns into another
    // object (D-126: giant_skull -> giant_skull_frac -> BlackMarble).
    private static bool YieldsRock(GameObject source, string item, int depth)
    {
        bool yields;
        MineRock5 rock5 = source.GetComponent<MineRock5>();
        MineRock rock = rock5 != null ? null : source.GetComponent<MineRock>();
        if (rock5 != null)
        {
            yields = Has(rock5.m_dropItems, item);
        }
        else if (rock != null)
        {
            yields = Has(rock.m_dropItems, item);
        }
        else
        {
            DropOnDestroyed drop = source.GetComponent<DropOnDestroyed>();
            Destructible des = source.GetComponent<Destructible>();
            bool drops = drop != null && Has(drop.m_dropWhenDestroyed, item);
            yields = drops || (des != null && des.m_spawnWhenDestroyed != null &&
                               Yields(des.m_spawnWhenDestroyed, item, depth + 1));
        }

        if (RuleLog.Due("TrollFarming.YieldsRock:171", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.YieldsRock:171", RuleLog.StatusSeconds,
                $"TrollFarming.YieldsRock: returns {yields} - inputs (source={source}, item={item}, " +
                $"depth={depth})");
        }

        return yields;
    }

    private static bool Has(DropTable t, string item)
    {
        if (RuleLog.Due("TrollFarming.Has", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Has", RuleLog.StatusSeconds, $"TrollFarming.Has(t={t}, item={item})");
        }

        bool found = false;
        if (t != null && t.m_drops != null)
        {
            foreach (DropTable.DropData d in t.m_drops)
            {
                if (d.m_item != null && d.m_item.name == item)
                {
                    found = true;
                    break;
                }
            }
        }

        if (RuleLog.Due("TrollFarming.Has:199", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Has:199", RuleLog.StatusSeconds,
                $"TrollFarming.Has: returns {found} - inputs (t={t}, item={item})");
        }

        return found;
    }

    internal static GameObject Find(Vector3 center, Vector3 from, TrollFocus.Goal goal, int tier, float range,
        out Collider hit, Func<GameObject, bool> skip = null)
    {
        return FindIn(FarmGather.Gather(center, range, new List<Candidate>()), new SearchSphere(center, range), from, goal, tier,
            out hit, skip);
    }

    internal static GameObject FindIn(List<Candidate> cands, SearchSphere area, Vector3 from, TrollFocus.Goal goal,
        int tier, out Collider hit, Func<GameObject, bool> skip = null)
    {
        Vector3 center = area.Center;
        hit = null;
        float r2 = area.Range * area.Range;
        var scan = new ScanBest { Counts = new int[3], BestD = float.MaxValue };
        int seen = 0;
        int skipped = 0;
        foreach (Candidate c in cands)
        {
            if (c.G != null && (c.Pos - center).sqrMagnitude <= r2)
            {
                seen++;
                int verdict = FarmGather.Consider(c, from, goal, tier, skip, ref scan);
                skipped += verdict == 1 ? 1 : 0;
            }
        }

        GameObject best = scan.Best;
        hit = scan.Hit;
        ReportScan(best, scan.BestD, goal, area,
            new[] { seen, skipped, scan.Counts[0], scan.Counts[1], scan.Counts[VerdictTaken] });
        if (RuleLog.Due("TrollFarming.FindIn:432", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.FindIn:432", RuleLog.StatusSeconds,
                $"TrollFarming.FindIn: returns {best} - inputs (item={goal.Item}, tier={tier}, " +
                $"from={from}) - {LastScan}");
        }

        return best;
    }

    /// The best source of one search so far: its score, the source, the collider to hit, and the counts per tier.
    internal record struct ScanBest
    {
        internal int[] Counts;
        internal float BestD;
        internal GameObject Best;
        internal Collider Hit;
    }
}

/// Remembers per source object which items it yields (drop tables never change at runtime), its biggest collider and
/// its tier.
internal sealed class FarmSourceCache : MonoBehaviour
{
    private readonly Dictionary<string, bool> _yields = new();
    internal Collider Collider;
    internal bool IsTree;
    internal int MinTier;
    internal int Tier = TamingRules.TierNone;
    internal string PrefabName = "";
    internal bool Young; // D-153: sapling / bush by name

    internal bool Yields(string item)
    {
        if (RuleLog.Due("FarmSourceCache.Yields", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSourceCache.Yields", RuleLog.StatusSeconds, $"FarmSourceCache.Yields(item={item})");
        }

        bool y;
        if (!_yields.TryGetValue(item, out y))
        {
            y = TrollFarming.Yields(gameObject, item);
            _yields[item] = y;
        }

        bool yieldsResult = y;
        if (RuleLog.Due("FarmSourceCache.Yields:643", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmSourceCache.Yields:643", RuleLog.StatusSeconds,
                $"FarmSourceCache.Yields: returns {yieldsResult}");
        }

        return yieldsResult;
    }
}
