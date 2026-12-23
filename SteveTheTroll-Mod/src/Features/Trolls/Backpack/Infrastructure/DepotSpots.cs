// DepotSpots.cs - Where a NEW depot stack may stand (D-095 / D-097 / D-106 / TEST-043, user 2026-10-31 ...

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     Where a NEW depot stack may stand (D-095 / D-097 / D-106 / TEST-043, user 2026-10-31 relaxed second pass): rings
///     around the bed, level or levelable ground, free, away from other stacks, not under a roof, reachable. D-171
///     (P6): moved out of TrollDepot unchanged so that class gets under 500 lines.
/// </summary>
internal static class DepotSpots
{
    private const float RoofMetres = 40f;

    private const float EdgeMetres = 0.3f;
    private const float GapMetres = 0.1f;
    private const int Passes = 2;

    private static readonly List<Vector3> Path = new();

    private static int _blockMask;
    private static int _roofMask;

    private static int _pieceMask;

    // Rings around the bed, nearest first. Expected outcome: true + the depot's ground position and facing (long side
    // towards the bed).
    internal static bool FindSpot(Character troll, Vector3 bed, out Vector3 at, out Quaternion rot, out bool level)
    {
        bool canLevel = DepotGround.CanLevel;
        float maxSlope = canLevel ? TrollDepot.MaxSlopeLevelled : TrollDepot.MaxSlopeAsIs;
        BaseAI ai = troll.GetComponent<BaseAI>();
        var q = new SpotQuery
        {
            Troll = troll,
            Bed = bed,
            CanLevel = canLevel,
            Agent = ai != null ? ai.m_pathAgentType : Pathfinding.AgentType.TrollSize,
            At = bed,
            Rot = Quaternion.identity
        };
        // User 2026-10-31 (a full troll stood at the bed and did nothing - test run 141207: "none of 288 spot(s) fits
        // ... unreachable 229"): pass 1 is the strict search; when it finds nothing, pass 2 takes ground up to
        // TrollDepot.MaxSlopeRelaxed uneven (the level op cuts and fills it) and does not ask the game's pathfinding
        // whether the troll can come within 10 m of the spot - the walk to the depot gives up after UnloadWalkSeconds
        // and the unload does not need the troll to stand next to the chest. D-225 (user 2026-11-10): around a Troll
        // Hub the ring counts from the hub's outer edge (30.5 .. 65.5 m from its middle for 15 .. 50 m), around the bed
        // from the bed
        float ringMin = TrollDepot.MinFrom(bed);
        float ringMax = TrollDepot.MaxFrom(bed);
        ModLog.Verbose("DepotSpots: depot ring around " + bed.ToString("F0", CultureInfo.InvariantCulture) + " = " + ringMin.ToString("F1", CultureInfo.InvariantCulture) + " .. " +
                       ringMax.ToString("F1", CultureInfo.InvariantCulture) + " m from its middle (" +
                       TrollDepot.MinFromBed.ToString("F0", CultureInfo.InvariantCulture) + " .. " + TrollDepot.MaxFromBed.ToString("F0", CultureInfo.InvariantCulture) +
                       " m from its outer edge, which is " + TrollDepot.AnchorOuter(bed).ToString("F1", CultureInfo.InvariantCulture) + " m out)");
        for (int pass = 0; pass < Passes && !q.Found; pass++)
        {
            bool relaxed = pass == 1;
            Scan(q, ringMin, ringMax, relaxed && canLevel ? TrollDepot.MaxSlopeRelaxed : maxSlope, relaxed);
        }

        if (!q.Found)
        {
            ModLog.Info("TrollDepot: none of " + q.Tried + " spot(s) near the bed fits (ground too uneven " +
                        q.BadGround + ", blocked " + q.Blocked + ", too near another depot " + q.NearStack +
                        ", under a roof " + q.CoveredCount + ", unreachable " + q.Unreachable + ")");
        }

        at = q.At;
        rot = q.Rot;
        level = q.IsLevel;
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.FindSpot:72", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.FindSpot:72", RuleLog.StatusSeconds,
                $"DepotSpots.FindSpot: returns {q.Found} - inputs (troll={troll}, bed={bed})");
        }

        return q.Found;
    }

    // One pass over the rings around the bed: stops at the first spot that fits.
    private static void Scan(SpotQuery q, float ringMin, float ringMax, float slopeLimit, bool relaxed)
    {
        for (float r = ringMin; r <= ringMax && !q.Found; r += TrollDepot.RingStep)
        {
            for (int k = 0; k < TrollDepot.Angles && !q.Found; k++)
            {
                float a = (k + r / TrollDepot.RingStep * 0.5f) * Mathf.PI * 2f / TrollDepot.Angles;
                Vector3 p = q.Bed + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                TrySpot(q, p, r, slopeLimit, relaxed);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Scan:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.Scan:0", RuleLog.StatusSeconds,
                $"DepotSpots.Scan: done - found {q.Found}, tried {q.Tried} - inputs (ringMin={ringMin}, " +
                $"ringMax={ringMax}, relaxed={relaxed})");
        }
    }

    // One candidate spot: the first test it fails is counted; when it passes all, it is the spot.
    private static void TrySpot(SpotQuery q, Vector3 p, float r, float slopeLimit, bool relaxed)
    {
        Vector3 toBed = q.Bed - p;
        toBed.y = 0f;
        var rot = Quaternion.LookRotation(toBed.normalized, Vector3.up);
        q.Tried++;
        Vector3 ground;
        float slope;
        bool flatten;
        if (!Level(p, rot, slopeLimit, q.CanLevel, out ground, out slope, out flatten))
        {
            q.BadGround++;
        }
        else if (!Free(ground, rot))
        {
            q.Blocked++;
        }
        else if (!AwayFromStacks(ground))
        {
            q.NearStack++;
        }
        else if (Covered(ground, rot))
        {
            q.CoveredCount++;
        }
        else if (!relaxed && !Reachable(q.Troll, q.Agent, ground))
        {
            q.Unreachable++;
        }
        else
        {
            q.At = ground;
            q.Rot = rot;
            q.IsLevel = flatten;
            q.Found = true;
            ModLog.Info("TrollDepot: new stack at " + ground.ToString("F1", CultureInfo.InvariantCulture) + ", " + r.ToString("0", CultureInfo.InvariantCulture) +
                        " m from the bed, ground uneven by " + slope.ToString("F2", CultureInfo.InvariantCulture) + " m" +
                        (flatten ? " -> levelled" : "") +
                        (relaxed ? " (relaxed search: reachability not checked)" : "") + " (" + q.Tried +
                        " spot(s) checked)");
        }

        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.TrySpot:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.TrySpot:0", RuleLog.StatusSeconds,
                $"DepotSpots.TrySpot: done - found {q.Found} - inputs (p={p}, r={r}, relaxed={relaxed})");
        }
    }

    // Ground under the footprint (corners, edge middles, centre): within maxSlope of each other. Flat enough as is ->
    // the depot stands on the highest point; uneven (levelled first, D-095) -> on the mean height, so the level op cuts
    // and fills about the same.
    private static bool Level(Vector3 p, Quaternion q, float maxSlope, bool canLevel, out Vector3 ground,
        out float slope, out bool flatten)
    {
        ground = p;
        slope = 0f;
        flatten = false;
        ZoneSystem zs = ZoneSystem.instance;
        if (zs == null)
        {
            return false;
        }

        float lo = float.MaxValue;
        float hi = float.MinValue;
        float sum = 0f;
        int n = 0;
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iz = -1; iz <= 1; iz++)
            {
                float h = zs.GetGroundHeight(p + q * new Vector3(ix * DepotData.HalfX, 0f, iz * DepotData.HalfZ));
                lo = Mathf.Min(lo, h);
                hi = Mathf.Max(hi, h);
                sum += h;
                n++;
            }
        }

        slope = hi - lo;
        flatten = canLevel && slope > TrollDepot.MaxSlope;
        ground = new Vector3(p.x, flatten ? sum / n : hi, p.z);
        return slope <= maxSlope;
    }

    private static bool Free(Vector3 ground, Quaternion q)
    {
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Free", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.Free", RuleLog.StatusSeconds, $"DepotSpots.Free(ground={ground}, q={q})");
        }

        if (_blockMask == 0)
        {
            _blockMask = LayerMask.GetMask("piece", "piece_nonsolid", "static_solid", "Default", "Default_small",
                "vehicle");
        }

        if (_pieceMask == 0)
        {
            _pieceMask = LayerMask.GetMask("piece", "piece_nonsolid");
        }

        float h = DepotPrefab.Height * 0.5f + 0.15f;
        if (Physics.CheckBox(ground + Vector3.up * (h + GapMetres), new Vector3(DepotData.HalfX, h, DepotData.HalfZ), q,
                _blockMask))
        {
            if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Free:239", RuleLog.StatusSeconds))
            {
                RuleLog.Every("DepotSpots.Free:239", RuleLog.StatusSeconds,
                    $"DepotSpots.Free: returns false - inputs (ground={ground}, q={q})");
            }

            return false;
        }

        // TEST-043 (user: "why are they that close"): buildings and other depots keep a walking gap of DepotRules.Gap
        // all round
        return !Physics.CheckBox(ground + Vector3.up * (h + GapMetres),
            new Vector3(DepotData.HalfX + DepotRules.Gap, h, DepotData.HalfZ + DepotRules.Gap), q, _pieceMask);
    }

    // TEST-043: a new stack keeps DepotRules.StackSpacing (flat, centre to centre) from every depot stack of any owner
    private static bool AwayFromStacks(Vector3 ground)
    {
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.AwayFromStacks", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.AwayFromStacks", RuleLog.StatusSeconds, $"DepotSpots.AwayFromStacks(ground={ground})");
        }

        foreach (ZNetView v in TrollDepot.Near(ground, DepotPrefab.Name))
        {
            if (!DepotRules.FarEnough(TrollDepot.Flat(v.transform.position - ground), DepotRules.StackSpacing))
            {
                if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.AwayFromStacks:268", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("DepotSpots.AwayFromStacks:268", RuleLog.StatusSeconds,
                        $"DepotSpots.AwayFromStacks: returns false - inputs (ground={ground})");
                }

                return false;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.AwayFromStacks:280", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.AwayFromStacks:280", RuleLog.StatusSeconds,
                $"DepotSpots.AwayFromStacks: returns true - inputs (ground={ground})");
        }

        return true;
    }

    // "Not inside the house": nothing built above the middle or the ends of the footprint.
    private static bool Covered(Vector3 ground, Quaternion q)
    {
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Covered", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.Covered", RuleLog.StatusSeconds, $"DepotSpots.Covered(ground={ground}, q={q})");
        }

        if (_roofMask == 0)
        {
            _roofMask = LayerMask.GetMask("piece");
        }

        for (int k = -1; k <= 1; k++)
        {
            if (Physics.Raycast(
                    ground + q * new Vector3(k * (DepotData.HalfX - EdgeMetres), 0f, 0f) +
                    Vector3.up * (DepotPrefab.Height + EdgeMetres), Vector3.up, RoofMetres, _roofMask))
            {
                if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Covered:310", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("DepotSpots.Covered:310", RuleLog.StatusSeconds,
                        $"DepotSpots.Covered: returns true - inputs (ground={ground}, q={q})");
                }

                return true;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Covered:322", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.Covered:322", RuleLog.StatusSeconds,
                $"DepotSpots.Covered: returns false - inputs (ground={ground}, q={q})");
        }

        return false;
    }

    /// #30: the game's path search finds a way from the troll to within TrollDepot.Reach of `ground`. Expected outcome:
    /// true when it does (or there is no path search); false when the chest sits behind something the troll cannot get
    /// round.
    internal static bool CanReach(Character troll, Vector3 ground)
    {
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.CanReach", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.CanReach", RuleLog.StatusSeconds, $"DepotSpots.CanReach(troll={troll}, ground={ground})");
        }

        BaseAI ai = troll.GetComponent<BaseAI>();
        Pathfinding.AgentType agent = ai != null ? ai.m_pathAgentType : Pathfinding.AgentType.TrollSize;
        bool canReach = Reachable(troll, agent, ground);
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.CanReach:345", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.CanReach:345", RuleLog.StatusSeconds, $"DepotSpots.CanReach: returns {canReach}");
        }

        return canReach;
    }

    private static bool Reachable(Character troll, Pathfinding.AgentType agent, Vector3 ground)
    {
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Reachable", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.Reachable", RuleLog.StatusSeconds,
                $"DepotSpots.Reachable(troll={troll}, agent={agent}, ground={ground})");
        }

        if (Pathfinding.instance == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Reachable:367", RuleLog.StatusSeconds))
            {
                RuleLog.Every("DepotSpots.Reachable:367", RuleLog.StatusSeconds,
                    $"DepotSpots.Reachable: returns true - inputs (troll={troll}, agent={agent}, " +
                    $"ground={ground})");
            }

            return true;
        }

        Path.Clear();
        if (!Pathfinding.instance.GetPath(troll.transform.position, ground, Path, agent))
        {
            if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Reachable:382", RuleLog.StatusSeconds))
            {
                RuleLog.Every("DepotSpots.Reachable:382", RuleLog.StatusSeconds,
                    $"DepotSpots.Reachable: returns false - inputs (troll={troll}, agent={agent}, " +
                    $"ground={ground})");
            }

            return false;
        }

        bool reachableResult = Path.Count > 0 && TrollDepot.Flat(Path[Path.Count - 1] - ground) <= TrollDepot.Reach;
        if (RuleLog.IsOn() && RuleLog.Due("DepotSpots.Reachable:394", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotSpots.Reachable:394", RuleLog.StatusSeconds,
                $"DepotSpots.Reachable: returns {reachableResult}");
        }

        return reachableResult;
    }

    // What one search is looking for and how far it got: the counters say why the spots failed.
    private sealed class SpotQuery
    {
        internal Character Troll { get; set; }

        internal Vector3 Bed { get; set; }

        internal bool CanLevel { get; set; }

        internal Pathfinding.AgentType Agent { get; set; }

        internal int Tried { get; set; }

        internal int BadGround { get; set; }

        internal int Blocked { get; set; }

        internal int NearStack { get; set; }

        internal int CoveredCount { get; set; }

        internal int Unreachable { get; set; }

        internal bool Found { get; set; }

        internal Vector3 At { get; set; }

        internal Quaternion Rot { get; set; }

        internal bool IsLevel { get; set; }
    }
}
