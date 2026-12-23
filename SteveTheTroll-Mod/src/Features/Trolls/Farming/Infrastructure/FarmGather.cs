// FarmGather.cs - Collects the trees and rocks near a troll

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

/// <summary>Collects the trees and rocks near a troll.</summary>
internal static class FarmGather
{
    private const float GatherLogPause = 5f;
    // D-051: the search walks the game's list of loaded networked objects (ZNetScene) instead of a physics overlap: no
    // buffer to fill up (TEST-021), any radius up to the loaded area (150 m)
    private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>> Instances =
        AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances");
    private static long _gatherTicks;
    private static long _gatherWorst;
    private static int _gatherCalls;
    private static int _gatherScene;
    private static int _gatherCands;
    private static int _gatherNear;
    private static float _nextGatherLog;

    /// D-084 performance: every farm source within range of center in ONE pass over the scene (a search used to walk
    /// all networked objects once per goal and range - up to 30 passes over ~5000 objects). Expected outcome: the list
    /// filled (cleared first).
    internal static List<TrollFarming.Candidate> Gather(Vector3 center, float range, List<TrollFarming.Candidate> into)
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

        if (RuleLog.Due("FarmGather.Gather:324", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmGather.Gather:324", RuleLog.StatusSeconds,
                $"FarmGather.Gather: returns {into} - inputs (center={center}, range={range})");
        }

        return into;
    }

    // The farmable objects within the range. Returns how many objects lay within the coarse range by their ZDO
    // position. T-217 O5 (manual test 20261110: 13 .. 25 ms per call with 24,000 .. 29,000 scene objects): the far
    // objects are thrown out by their ZDO position - a plain field, no call into the engine - before the object itself
    // is touched; only what lies within the range (plus the slack for an object that moved since its last sync, e.g. a
    // rolling log) pays for the Unity null check and transform.position.
    internal static int Collect(Dictionary<ZDO, ZNetView> all, Vector3 center, float range,
        List<TrollFarming.Candidate> into)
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
                FarmSourceCache src =
                    (pos - center).sqrMagnitude > r2 || (noHit && TrollNoHit.InsideAny(noHitCircles, pos))
                        ? null // D-097 / D-214: nothing near the house or a hub is farmed
                        : TrollFarming.Source(v);
                if (src != null && src.Collider != null)
                {
                    into.Add(new TrollFarming.Candidate { G = v.gameObject, Src = src, Pos = pos });
                }
            }
        }

        if (RuleLog.Due("FarmGather.Collect:362", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmGather.Collect:362", RuleLog.StatusSeconds,
                $"FarmGather.Collect: returns {near} - {into.Count} candidate(s) - inputs (center={center}, " +
                $"range={range})");
        }

        return near;
    }

    // D-141 (review: Gather was never timed): every 5 s, how often it ran, how long it took and how big the scene
    // dictionary was.
    internal static void TimeGather(long took, int scene, int cands, int near)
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
            _nextGatherLog = Time.time + GatherLogPause;
            double perMs = 1000.0 / Stopwatch.Frequency;
            ModLog.Verbose("FarmGather: last 5 s - Gather " + _gatherCalls + "x, total " +
                           (_gatherTicks * perMs).ToString("F2", CultureInfo.InvariantCulture) + " ms, avg " +
                           (_gatherTicks * perMs / _gatherCalls).ToString("F3", CultureInfo.InvariantCulture)
                               + " ms, worst " +
                           (_gatherWorst * perMs).ToString("F2", CultureInfo.InvariantCulture)
                           + " ms; scene " + _gatherScene / _gatherCalls + " object(s), " + _gatherNear / _gatherCalls +
                           " within range by their ZDO position, " +
                           _gatherCands / _gatherCalls + " candidate(s) per call");
            _gatherTicks = _gatherWorst = 0;
            _gatherCalls = _gatherScene = _gatherCands = _gatherNear = 0;
        }

        if (RuleLog.Due("FarmGather.TimeGather:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmGather.TimeGather:0", RuleLog.StatusSeconds,
                $"FarmGather.TimeGather: done - took {took}, scene {scene}, cands {cands}, near {near}");
        }
    }

    // One candidate in range: 0 = not wanted, 1 = too small, 2 = counted (and the best one so far when it scores best).
    internal static int Consider(TrollFarming.Candidate c, Vector3 from, TrollFocus.Goal goal, int tier,
        Func<GameObject, bool> skip,
        ref TrollFarming.ScanBest scan)
    {
        int verdict = 0;
        FarmSourceCache src = c.Src;
        if (TrollFarming.Wanted(c.G, src, goal, tier, skip))
        {
            verdict = TrollFarming.TooSmall(src) ? 1 : TrollFarming.VerdictTaken;
            if (verdict == TrollFarming.VerdictTaken)
            {
                scan.Counts[src.Tier]++;
                float d = TamingRules.SourceScore(src.Tier,
                    Vector3.Distance(from,
                        src.IsTree ? c.Pos : src.Collider.bounds.ClosestPoint(from))); // trees: the trunk (TEST-020)
                if (d < scan.BestD)
                {
                    scan.BestD = d;
                    scan.Best = c.G;
                    scan.Hit = src.Collider;
                }
            }
        }

        if (RuleLog.Due("FarmGather.Consider:463", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmGather.Consider:463", RuleLog.StatusSeconds,
                $"FarmGather.Consider: returns {verdict} - inputs (c={c.G}, tier={tier}, best={scan.Best})");
        }

        return verdict;
    }
}
