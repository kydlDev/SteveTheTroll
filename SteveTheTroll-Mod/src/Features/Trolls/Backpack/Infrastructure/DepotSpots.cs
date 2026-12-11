using System.Collections.Generic;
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
    private static readonly List<Vector3> Path = new();

    private static int _blockMask, _roofMask;

    private static int _pieceMask;

    // Rings around the bed, nearest first. Expected outcome: true + the depot's ground position and facing (long side
    // towards the bed).
    internal static bool FindSpot(Character troll, Vector3 bed, out Vector3 at, out Quaternion rot, out bool level)
    {
        at = bed;
        rot = Quaternion.identity;
        level = false;
        bool canLevel = DepotGround.CanLevel;
        float maxSlope = canLevel ? TrollDepot.MaxSlopeLevelled : TrollDepot.MaxSlopeAsIs;
        BaseAI ai = troll.GetComponent<BaseAI>();
        Pathfinding.AgentType agent = ai != null ? ai.m_pathAgentType : Pathfinding.AgentType.TrollSize;
        int tried = 0, badGround = 0, blocked = 0, nearStack = 0, covered = 0, unreachable = 0;
        // User 2026-10-31 (a full troll stood at the bed and did nothing - test run 141207: "none of 288 spot(s) fits
        // ... unreachable 229"): pass 1 is the strict search; when it finds nothing, pass 2 takes ground up to
        // TrollDepot.MaxSlopeRelaxed uneven (the level op cuts and fills it) and does not ask the game's pathfinding
        // whether the troll can come within 10 m of the spot - the walk to the depot gives up after UnloadWalkSeconds
        // and the unload does not need the troll to stand next to the chest. D-225 (user 2026-11-10): around a Troll
        // Hub the ring counts from the hub's outer edge (30.5 .. 65.5 m from its middle for 15 .. 50 m), around the bed
        // from the bed
        float ringMin = TrollDepot.MinFrom(bed), ringMax = TrollDepot.MaxFrom(bed);
        ModLog.Verbose("DepotSpots: depot ring around " + bed.ToString("F0") + " = " + ringMin.ToString("F1") + " .. " +
                       ringMax.ToString("F1") + " m from its middle (" +
                       TrollDepot.MinFromBed.ToString("F0") + " .. " + TrollDepot.MaxFromBed.ToString("F0") +
                       " m from its outer edge, which is " + TrollDepot.AnchorOuter(bed).ToString("F1") + " m out)");
        for (int pass = 0; pass < 2; pass++)
        {
            bool relaxed = pass == 1;
            float slopeLimit = relaxed && canLevel ? TrollDepot.MaxSlopeRelaxed : maxSlope;
            for (float r = ringMin; r <= ringMax; r += TrollDepot.RingStep)
            {
                for (int k = 0; k < TrollDepot.Angles; k++)
                {
                    float a = (k + r / TrollDepot.RingStep * 0.5f) * Mathf.PI * 2f / TrollDepot.Angles;
                    Vector3 p = bed + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    Vector3 toBed = bed - p;
                    toBed.y = 0f;
                    var q = Quaternion.LookRotation(toBed.normalized, Vector3.up);
                    tried++;
                    Vector3 ground;
                    float slope;
                    bool flatten;
                    if (!Level(p, q, slopeLimit, canLevel, out ground, out slope, out flatten))
                    {
                        badGround++;
                        continue;
                    }

                    if (!Free(ground, q))
                    {
                        blocked++;
                        continue;
                    }

                    if (!AwayFromStacks(ground))
                    {
                        nearStack++;
                        continue;
                    }

                    if (Covered(ground, q))
                    {
                        covered++;
                        continue;
                    }

                    if (!relaxed && !Reachable(troll, agent, ground))
                    {
                        unreachable++;
                        continue;
                    }

                    at = ground;
                    rot = q;
                    level = flatten;
                    ModLog.Info("TrollDepot: new stack at " + at.ToString("F1") + ", " + r.ToString("0") +
                                " m from the bed, ground uneven by " + slope.ToString("F2") + " m" +
                                (level ? " -> levelled" : "") +
                                (relaxed ? " (relaxed search: reachability not checked)" : "") + " (" + tried +
                                " spot(s) checked)");
                    {
                        if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.FindSpot:96", 2d))
                        {
                            ModLog.Every("DepotSpots.FindSpot:96", 2d,
                                $"DepotSpots.FindSpot: returns true (line 96) - inputs (troll={troll}, bed={bed})");
                        }

                        return true;
                    }
                }
            }
        }

        ModLog.Info("TrollDepot: none of " + tried + " spot(s) near the bed fits (ground too uneven " + badGround +
                    ", blocked " + blocked + ", too near another depot " + nearStack + ", under a roof " + covered +
                    ", unreachable " + unreachable + ")");
        {
            if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.FindSpot:104", 2d))
            {
                ModLog.Every("DepotSpots.FindSpot:104", 2d,
                    $"DepotSpots.FindSpot: returns false (line 104) - inputs (troll={troll}, bed={bed})");
            }

            return false;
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

        float lo = float.MaxValue, hi = float.MinValue, sum = 0f;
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
        if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Free", 2d))
        {
            ModLog.Every("DepotSpots.Free", 2d, $"DepotSpots.Free(ground={ground}, q={q})");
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
        if (Physics.CheckBox(ground + Vector3.up * (h + 0.1f), new Vector3(DepotData.HalfX, h, DepotData.HalfZ), q,
                _blockMask))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Free:157", 2d))
                {
                    ModLog.Every("DepotSpots.Free:157", 2d,
                        $"DepotSpots.Free: returns false (line 157) - inputs (ground={ground}, q={q})");
                }

                return false;
            }
        }

        // TEST-043 (user: "why are they that close"): buildings and other depots keep a walking gap of DepotRules.Gap
        // all round
        return !Physics.CheckBox(ground + Vector3.up * (h + 0.1f),
            new Vector3(DepotData.HalfX + DepotRules.Gap, h, DepotData.HalfZ + DepotRules.Gap), q, _pieceMask);
    }

    // TEST-043: a new stack keeps DepotRules.StackSpacing (flat, centre to centre) from every depot stack of any owner
    private static bool AwayFromStacks(Vector3 ground)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.AwayFromStacks", 2d))
        {
            ModLog.Every("DepotSpots.AwayFromStacks", 2d, $"DepotSpots.AwayFromStacks(ground={ground})");
        }

        foreach (ZNetView v in TrollDepot.Near(ground, DepotPrefab.Name))
        {
            if (!DepotRules.FarEnough(TrollDepot.Flat(v.transform.position - ground), DepotRules.StackSpacing))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.AwayFromStacks:173", 2d))
                    {
                        ModLog.Every("DepotSpots.AwayFromStacks:173", 2d,
                            $"DepotSpots.AwayFromStacks: returns false (line 173) - inputs (ground={ground})");
                    }

                    return false;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.AwayFromStacks:177", 2d))
            {
                ModLog.Every("DepotSpots.AwayFromStacks:177", 2d,
                    $"DepotSpots.AwayFromStacks: returns true (line 177) - inputs (ground={ground})");
            }

            return true;
        }
    }

    // "Not inside the house": nothing built above the middle or the ends of the footprint.
    private static bool Covered(Vector3 ground, Quaternion q)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Covered", 2d))
        {
            ModLog.Every("DepotSpots.Covered", 2d, $"DepotSpots.Covered(ground={ground}, q={q})");
        }

        if (_roofMask == 0)
        {
            _roofMask = LayerMask.GetMask("piece");
        }

        for (int k = -1; k <= 1; k++)
        {
            if (Physics.Raycast(
                    ground + q * new Vector3(k * (DepotData.HalfX - 0.3f), 0f, 0f) +
                    Vector3.up * (DepotPrefab.Height + 0.3f), Vector3.up, 40f, _roofMask))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Covered:195", 2d))
                    {
                        ModLog.Every("DepotSpots.Covered:195", 2d,
                            $"DepotSpots.Covered: returns true (line 195) - inputs (ground={ground}, q={q})");
                    }

                    return true;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Covered:199", 2d))
            {
                ModLog.Every("DepotSpots.Covered:199", 2d,
                    $"DepotSpots.Covered: returns false (line 199) - inputs (ground={ground}, q={q})");
            }

            return false;
        }
    }

    /// #30: the game's path search finds a way from the troll to within TrollDepot.Reach of `ground`. Expected outcome:
    /// true when it does (or there is no path search); false when the chest sits behind something the troll cannot get
    /// round.
    internal static bool CanReach(Character troll, Vector3 ground)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.CanReach", 2d))
        {
            ModLog.Every("DepotSpots.CanReach", 2d, $"DepotSpots.CanReach(troll={troll}, ground={ground})");
        }

        BaseAI ai = troll.GetComponent<BaseAI>();
        Pathfinding.AgentType agent = ai != null ? ai.m_pathAgentType : Pathfinding.AgentType.TrollSize;
        {
            bool canReach = Reachable(troll, agent, ground);
            if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.CanReach:209", 2d))
            {
                ModLog.Every("DepotSpots.CanReach:209", 2d, $"DepotSpots.CanReach: returns {canReach} (line 209)");
            }

            return canReach;
        }
    }

    private static bool Reachable(Character troll, Pathfinding.AgentType agent, Vector3 ground)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Reachable", 2d))
        {
            ModLog.Every("DepotSpots.Reachable", 2d,
                $"DepotSpots.Reachable(troll={troll}, agent={agent}, ground={ground})");
        }

        if (Pathfinding.instance == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Reachable:217", 2d))
                {
                    ModLog.Every("DepotSpots.Reachable:217", 2d,
                        $"DepotSpots.Reachable: returns true (line 217) - inputs (troll={troll}, agent={agent}, " +
                        $"ground={ground})");
                }

                return true;
            }
        }

        Path.Clear();
        if (!Pathfinding.instance.GetPath(troll.transform.position, ground, Path, agent))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Reachable:223", 2d))
                {
                    ModLog.Every("DepotSpots.Reachable:223", 2d,
                        $"DepotSpots.Reachable: returns false (line 223) - inputs (troll={troll}, agent={agent}, " +
                        $"ground={ground})");
                }

                return false;
            }
        }

        {
            bool reachableResult = Path.Count > 0 && TrollDepot.Flat(Path[Path.Count - 1] - ground) <= TrollDepot.Reach;
            if (RuleLog.IsOn() && ModLog.IsDue("DepotSpots.Reachable:226", 2d))
            {
                ModLog.Every("DepotSpots.Reachable:226", 2d,
                    $"DepotSpots.Reachable: returns {reachableResult} (line 226)");
            }

            return reachableResult;
        }
    }
}
