using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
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
    private const float MinOtherHeight = 1.2f;

    private static readonly Func<BaseAI, float, Vector3, float, bool, bool>
        MoveTo = ValheimTrollMovement.MoveToFn; // D-171 (P9): one definition

    private static readonly Action<BaseAI, Vector3> LookAt = ValheimTrollMovement.LookAtFn;

    // D-051: the search walks the game's list of loaded networked objects (ZNetScene) instead of a physics overlap: no
    // buffer to fill up (TEST-021), any radius up to the loaded area (150 m)
    private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>> Instances =
        AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances");

    private static readonly Dictionary<int, FarmSourceCache> Known = new();


    /// Nearest source of `item` within range of `center` the troll's weapon tier can damage. Expected outcome: the
    /// source or null. The last search, for the in-game test World_FarmScan.
    internal static string LastScan { get; set; } = "";

    internal static bool LastScanFull { get; set; }

    private static long _gatherTicks, _gatherWorst;
    private static int _gatherCalls, _gatherScene, _gatherCands, _gatherNear;
    private static float _nextGatherLog;

    private static readonly Dictionary<int, FarInfo> FarKnown = new();
    private static readonly Dictionary<long, bool> FarYields = new();
    private static readonly List<ZDO> FarZdos = new();

    internal static string LastFar { get; set; } = "";

    // ZDOMan.FindObjects(sector, list, visitedSectorIndices) is private in the game: the ZDOs of ONE zone (loaded or
    // not), whatever this session knows of it
    private static readonly MethodInfo FindObjectsMethod = AccessTools.Method(typeof(ZDOMan), "FindObjects");

    private static bool _farWarned;

    private static readonly FieldInfo HitAreas = AccessTools.Field(typeof(MineRock5), "m_hitAreas");

    /// In-game test Startup_TamingReflection. Expected outcome: whether both delegates were found.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarming.SelfCheck: entered (tick {Environment.TickCount})");
        }

        {
            bool selfCheck = MoveTo != null && LookAt != null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.SelfCheck:86", 2d))
            {
                ModLog.Every("TrollFarming.SelfCheck:76", 2d,
                    $"TrollFarming.SelfCheck: returns {selfCheck} (line 86)");
            }

            return selfCheck;
        }
    }

    /// The item the troll farms now ("" = not farming).
    internal static string Farming(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Farming", 2d))
        {
            ModLog.Every("TrollFarming.Farming", 2d, $"TrollFarming.Farming(troll={troll})");
        }

        TrollFarmer f = troll != null ? troll.GetComponent<TrollFarmer>() : null;
        {
            string farmingResult = f != null ? f.CurrentItem : "";
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Farming:107", 2d))
            {
                ModLog.Every("TrollFarming.Farming:103", 2d,
                    $"TrollFarming.Farming: returns {farmingResult} (line 107)");
            }

            return farmingResult;
        }
    }

    /// The source's drop table contains `item` (through felled trees and their log pieces and what a destructible turns
    /// into, 4 levels deep).
    internal static bool Yields(GameObject source, string item, int depth = 0)
    {
        bool yields = false;
        if (source != null && depth <= 4)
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Yields:140", 2d))
        {
            ModLog.Every("TrollFarming.Yields:0", 2d,
                $"TrollFarming.Yields: returns {yields} (line 140) - inputs (source={source}, item={item}, depth={depth})");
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
            yields = (drop != null && Has(drop.m_dropWhenDestroyed, item)) ||
                     (des != null && des.m_spawnWhenDestroyed != null && Yields(des.m_spawnWhenDestroyed, item, depth + 1));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.YieldsRock:171", 2d))
        {
            ModLog.Every("TrollFarming.YieldsRock:171", 2d, $"TrollFarming.YieldsRock: returns {yields} (line 171) - inputs (source={source}, item={item}, depth={depth})");
        }

        return yields;
    }

    private static bool Has(DropTable t, string item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Has", 2d))
        {
            ModLog.Every("TrollFarming.Has", 2d, $"TrollFarming.Has(t={t}, item={item})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Has:199", 2d))
        {
            ModLog.Every("TrollFarming.Has:199", 2d, $"TrollFarming.Has: returns {found} (line 199) - inputs (t={t}, item={item})");
        }

        return found;
    }

    internal static string KindOf(GameObject g)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.KindOf", 2d))
        {
            ModLog.Every("TrollFarming.KindOf", 2d, $"TrollFarming.KindOf(g={g})");
        }

        string kind = "other";
        if (g.GetComponent<TreeLog>() != null)
        {
            kind = "log";
        }
        else if (g.GetComponent<TreeBase>() != null)
        {
            kind = "tree";
        }
        else if (g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null)
        {
            kind = "rock";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.KindOf:228", 2d))
        {
            ModLog.Every("TrollFarming.KindOf:228", 2d, $"TrollFarming.KindOf: returns \"{kind}\" (line 228) - inputs (g={g})");
        }

        return kind;
    }

    private static int MinTier(GameObject g)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.MinTier", 2d))
        {
            ModLog.Every("TrollFarming.MinTier", 2d, $"TrollFarming.MinTier(g={g})");
        }

        int tier = TreeTier(g);
        if (tier < 0)
        {
            tier = RockTier(g);
        }

        if (tier < 0)
        {
            Destructible d = g.GetComponent<Destructible>();
            tier = d != null ? d.m_minToolTier : 0;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.MinTier:255", 2d))
        {
            ModLog.Every("TrollFarming.MinTier:255", 2d, $"TrollFarming.MinTier: returns {tier} (line 255)");
        }

        return tier;
    }

    // The tool tier of a tree or a log; -1 when the object is neither.
    private static int TreeTier(GameObject g)
    {
        int tier = -1;
        TreeBase tree = g.GetComponent<TreeBase>();
        TreeLog log = tree == null ? g.GetComponent<TreeLog>() : null;
        if (tree != null)
        {
            tier = tree.m_minToolTier;
        }
        else if (log != null)
        {
            tier = log.m_minToolTier;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.TreeTier:278", 2d))
        {
            ModLog.Every("TrollFarming.TreeTier:278", 2d, $"TrollFarming.TreeTier: returns {tier} (line 278) - inputs (g={g})");
        }

        return tier;
    }

    // The tool tier of a rock (big or small); -1 when the object is neither.
    private static int RockTier(GameObject g)
    {
        int tier = -1;
        MineRock5 r5 = g.GetComponent<MineRock5>();
        MineRock r = r5 == null ? g.GetComponent<MineRock>() : null;
        if (r5 != null)
        {
            tier = r5.m_minToolTier;
        }
        else if (r != null)
        {
            tier = r.m_minToolTier;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.RockTier:301", 2d))
        {
            ModLog.Every("TrollFarming.RockTier:301", 2d, $"TrollFarming.RockTier: returns {tier} (line 301) - inputs (g={g})");
        }

        return tier;
    }

    /// D-084 performance: every farm source within range of center in ONE pass over the scene (a search used to walk
    /// all networked objects once per goal and range - up to 30 passes over ~5000 objects). Expected outcome: the list
    /// filled (cleared first).
    internal static List<Candidate> Gather(Vector3 center, float range, List<Candidate> into)
    {
        into.Clear();
        ZNetScene scene = ZNetScene.instance;
        Dictionary<ZDO, ZNetView> all = scene != null ? Instances(scene) : null;
        if (all != null)
        {
            long t0 = Stopwatch.GetTimestamp();
            int near = Collect(all, center, range, into);
            TimeGather(Stopwatch.GetTimestamp() - t0, all.Count, into.Count, near);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Gather:324", 2d))
        {
            ModLog.Every("TrollFarming.Gather:324", 2d, $"TrollFarming.Gather: returns {into} (line 324) - inputs (center={center}, range={range})");
        }

        return into;
    }

    // The farmable objects within the range. Returns how many objects lay within the coarse range by their ZDO
    // position. T-217 O5 (manual test 20261110: 13 .. 25 ms per call with 24,000 .. 29,000 scene objects): the far
    // objects are thrown out by their ZDO position - a plain field, no call into the engine - before the object itself
    // is touched; only what lies within the range (plus the slack for an object that moved since its last sync, e.g. a
    // rolling log) pays for the Unity null check and transform.position.
    private static int Collect(Dictionary<ZDO, ZNetView> all, Vector3 center, float range, List<Candidate> into)
    {
        const float GatherSlackMetres = 4f;
        float r2 = range * range;
        List<NoHitCircle> noHitCircles = TrollNoHit.Circles(); // D-214: the bed's circle and every Troll Hub's
        bool noHit = noHitCircles.Count > 0;
        float coarse2 = (range + GatherSlackMetres) * (range + GatherSlackMetres);
        int near = 0;
        foreach (KeyValuePair<ZDO, ZNetView> kv in all)
        {
            ZNetView v = kv.Value;
            if ((kv.Key.GetPosition() - center).sqrMagnitude <= coarse2 && v != null)
            {
                near++;
                Vector3 pos = v.transform.position;
                FarmSourceCache src = (pos - center).sqrMagnitude > r2 || (noHit && TrollNoHit.InsideAny(noHitCircles, pos))
                    ? null // D-097 / D-214: nothing near the house or a hub is farmed
                    : Source(v);
                if (src != null && src.Collider != null)
                {
                    into.Add(new Candidate { G = v.gameObject, Src = src, Pos = pos });
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Collect:362", 2d))
        {
            ModLog.Every("TrollFarming.Collect:362", 2d, $"TrollFarming.Collect: returns {near} (line 362) - {into.Count} candidate(s) - inputs (center={center}, range={range})");
        }

        return near;
    }

    // D-141 (review: Gather was never timed): every 5 s, how often it ran, how long it took and how big the scene
    // dictionary was.
    private static void TimeGather(long took, int scene, int cands, int near)
    {
        _gatherTicks += took;
        _gatherCalls++;
        _gatherScene += scene;
        _gatherCands += cands;
        _gatherNear += near;
        if (took > _gatherWorst)
        {
            _gatherWorst = took;
        }

        if (ModLog.DebugOn && Time.time >= _nextGatherLog)
        {
            _nextGatherLog = Time.time + 5f;
            double perMs = 1000.0 / Stopwatch.Frequency;
            ModLog.Verbose("TrollFarming: last 5 s - Gather " + _gatherCalls + "x, total " +
                           (_gatherTicks * perMs).ToString("F2") + " ms, avg " +
                           (_gatherTicks * perMs / _gatherCalls).ToString("F3") + " ms, worst " +
                           (_gatherWorst * perMs).ToString("F2")
                           + " ms; scene " + _gatherScene / _gatherCalls + " object(s), " + _gatherNear / _gatherCalls +
                           " within range by their ZDO position, " +
                           _gatherCands / _gatherCalls + " candidate(s) per call");
            _gatherTicks = _gatherWorst = 0;
            _gatherCalls = _gatherScene = _gatherCands = _gatherNear = 0;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.TimeGather:0", 2d))
        {
            ModLog.Every("TrollFarming.TimeGather:0", 2d, $"TrollFarming.TimeGather: done - took {took}, scene {scene}, cands {cands}, near {near}");
        }
    }

    internal static GameObject Find(Vector3 center, Vector3 from, TrollFocus.Goal goal, int tier, float range,
        out Collider hit, Func<GameObject, bool> skip = null)
    {
        return FindIn(Gather(center, range, new List<Candidate>()), new SearchSphere(center, range), from, goal, tier,
            out hit, skip);
    }

    internal static GameObject FindIn(List<Candidate> cands, SearchSphere area, Vector3 from, TrollFocus.Goal goal,
        int tier, out Collider hit, Func<GameObject, bool> skip = null)
    {
        Vector3 center = area.Center;
        hit = null;
        float r2 = area.Range * area.Range;
        ScanBest scan = new ScanBest { Counts = new int[3], BestD = float.MaxValue };
        int seen = 0, skipped = 0;
        foreach (Candidate c in cands)
        {
            if (c.G != null && (c.Pos - center).sqrMagnitude <= r2)
            {
                seen++;
                int verdict = Consider(c, from, goal, tier, skip, ref scan);
                skipped += verdict == 1 ? 1 : 0;
            }
        }

        GameObject best = scan.Best;
        hit = scan.Hit;
        ReportScan(best, scan.BestD, goal, area, new[] { seen, skipped, scan.Counts[0], scan.Counts[1], scan.Counts[2] });
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.FindIn:432", 2d))
        {
            ModLog.Every("TrollFarming.FindIn:432", 2d, $"TrollFarming.FindIn: returns {best} (line 432) - inputs (item={goal.Item}, tier={tier}, from={from}) - {LastScan}");
        }

        return best;
    }

    /// The best source of one search so far: its score, the source, the collider to hit, and the counts per tier.
    private struct ScanBest
    {
        internal int[] Counts;
        internal float BestD;
        internal GameObject Best;
        internal Collider Hit;
    }

    // One candidate in range: 0 = not wanted, 1 = too small, 2 = counted (and the best one so far when it scores best).
    private static int Consider(Candidate c, Vector3 from, TrollFocus.Goal goal, int tier, Func<GameObject, bool> skip,
        ref ScanBest scan)
    {
        int verdict = 0;
        FarmSourceCache src = c.Src;
        if (Wanted(c.G, src, goal, tier, skip))
        {
            verdict = TooSmall(src) ? 1 : 2;
            if (verdict == 2)
            {
                scan.Counts[src.Tier]++;
                float d = TamingRules.SourceScore(src.Tier,
                    Vector3.Distance(from, src.IsTree ? c.Pos : src.Collider.bounds.ClosestPoint(from))); // trees: the trunk (TEST-020)
                if (d < scan.BestD)
                {
                    scan.BestD = d;
                    scan.Best = c.G;
                    scan.Hit = src.Collider;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Consider:463", 2d))
        {
            ModLog.Every("TrollFarming.Consider:463", 2d, $"TrollFarming.Consider: returns {verdict} (line 463) - inputs (c={c.G}, tier={tier}, best={scan.Best})");
        }

        return verdict;
    }

    // The text of the last search (the debug one carries the counts: seen, too small, logs/rocks, trees, other).
    private static void ReportScan(GameObject best, float bestD, TrollFocus.Goal goal, SearchSphere area, int[] n)
    {
        LastScanFull = false;
        string bestText = best != null ? best.name : "none";
        if (ModLog.DebugOn)
        {
            LastScan = "sources " + n[0] + ", logs/rocks " + n[2] + ", trees " + n[3] + ", other " + n[4] +
                       ", too small " + n[1] + ", best " + (best != null ? bestText + " (" + KindOf(best) + ")" : bestText);
            if (best != null)
            {
                ModLog.Verbose("TrollFarming: search '" + goal.Item + "'" +
                               (goal.Sources.Length > 0 ? " from " + string.Join(" / ", goal.Sources) : "") +
                               " within " + area.Range + " m of " + area.Center.ToString("F0") + ": " + LastScan +
                               " score " + bestD.ToString("F1"));
            }
        }
        else
        {
            LastScan = "best " + bestText;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.ReportScan:0", 2d))
        {
            ModLog.Every("TrollFarming.ReportScan:0", 2d, $"TrollFarming.ReportScan: done - inputs (best={best}, bestD={bestD}) - {LastScan}");
        }
    }

    // Is the candidate one this troll may farm for the goal: not skipped by the caller, within its tier, and it yields
    // the item and matches the goal's sources?
    private static bool Wanted(GameObject g, FarmSourceCache src, TrollFocus.Goal goal, int tier, Func<GameObject, bool> skip)
    {
        bool wanted = !(skip != null && skip(g)) && src.MinTier <= tier && src.Yields(goal.Item) &&
                      TrollFocus.SourceMatches(goal, src.PrefabName);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Wanted:505", 2d))
        {
            ModLog.Every("TrollFarming.Wanted:505", 2d, $"TrollFarming.Wanted: returns {wanted} (line 505) - inputs (g={g}, tier={tier})");
        }

        return wanted;
    }

    // Too small to farm: no tier, a young tree when those are skipped, or the petrified Gammeltroll.
    private static bool TooSmall(FarmSourceCache src)
    {
        bool small = src.Tier == TamingRules.TierNone || (src.Young && ModSettings.FarmSkipYoung.Value) ||
                     (!ModSettings.GammeltrollOn && BreakRules.PetrifiedGammeltroll(src.PrefabName));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.TooSmall:518", 2d))
        {
            ModLog.Every("TrollFarming.TooSmall:518", 2d, $"TrollFarming.TooSmall: returns {small} (line 518) - inputs (src={src})");
        }

        return small;
    }

    private static FarInfo FarOf(int hash)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SearchRange.FarOf", 2d))
        {
            ModLog.Every("SearchRange.FarOf", 2d, $"SearchRange.FarOf(hash={hash})");
        }

        FarInfo fi;
        if (FarKnown.TryGetValue(hash, out fi))
        {
            {
                FarInfo farOf = fi;
                if (RuleLog.IsOn() && ModLog.IsDue("SearchRange.FarOf:538", 2d))
                {
                    ModLog.Every("SearchRange.FarOf:538", 2d, $"SearchRange.FarOf: returns {farOf} (line 538)");
                }

                return farOf;
            }
        }

        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(hash) : null;
        if (prefab != null)
        {
            bool tree = prefab.GetComponent<TreeBase>() != null, log = prefab.GetComponent<TreeLog>() != null;
            bool rock = prefab.GetComponent<MineRock5>() != null || prefab.GetComponent<MineRock>() != null;
            if (tree || log || rock)
            {
                fi.IsSource = true;
                fi.Name = Utils.GetPrefabName(prefab);
                fi.NeedTier = MinTier(prefab);
                fi.IsYoung = !log && !rock && TamingRules.IsYoungGrowth(fi.Name);
            }
        }

        FarKnown[hash] = fi;
        {
            FarInfo farOfResult = fi;
            if (RuleLog.IsOn() && ModLog.IsDue("SearchRange.FarOf:564", 2d))
            {
                ModLog.Every("SearchRange.FarOf:564", 2d, $"SearchRange.FarOf: returns {farOfResult} (line 564)");
            }

            return farOfResult;
        }
    }

    /// The best source of the goal among gathered candidates within range of center (see Find). Expected outcome: the
    /// source or null.
    /// <summary>The ball a search looks in: its centre and radius in metres.</summary>
    internal readonly struct SearchSphere
    {
        internal SearchSphere(Vector3 center, float range)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"SearchSphere.SearchSphere(center={center}, range={range})");
            }

            Center = center;
            Range = range;
        }

        internal Vector3 Center { get; }
        internal float Range { get; }
    }

    /// <summary>
    ///     The long-range search band: sources up to Range metres from the troll, but beyond NearRange (the near search
    ///     covers that).
    /// </summary>
    internal readonly struct SearchRange
    {
        internal SearchRange(float range, float nearRange)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"SearchRange.SearchRange(range={range}, nearRange={nearRange})");
            }

            Range = range;
            NearRange = nearRange;
        }

        internal float Range { get; }
        internal float NearRange { get; }
    }
}

/// Remembers per source object which items it yields (drop tables never change at runtime), its biggest collider and
/// its tier.
internal sealed class FarmSourceCache : MonoBehaviour
{
    private readonly Dictionary<string, bool> _yields = new();
    internal Collider Collider;
    internal bool IsTree;
    internal int MinTier, Tier = TamingRules.TierNone;
    internal string PrefabName = "";
    internal bool Young; // D-153: sapling / bush by name

    internal bool Yields(string item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmSourceCache.Yields", 2d))
        {
            ModLog.Every("FarmSourceCache.Yields", 2d, $"FarmSourceCache.Yields(item={item})");
        }

        bool y;
        if (!_yields.TryGetValue(item, out y))
        {
            y = TrollFarming.Yields(gameObject, item);
            _yields[item] = y;
        }

        {
            bool yieldsResult = y;
            if (RuleLog.IsOn() && ModLog.IsDue("FarmSourceCache.Yields:643", 2d))
            {
                ModLog.Every("FarmSourceCache.Yields:424", 2d,
                    $"FarmSourceCache.Yields: returns {yieldsResult} (line 643)");
            }

            return yieldsResult;
        }
    }
}
