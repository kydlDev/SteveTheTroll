using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

/// <summary>Part 2 of TrollRecovery (split out so the class stays under the size limit).</summary>
internal sealed partial class TrollRecovery
{
    // ---- detour legs ----

    private void StartLeg(RecoveryDecision decision)
    {
        string tag = TrollTaming.Tag(this);
        Vector3 from = transform.position;
        Vector3 flat = _goal - from;
        flat.y = 0f;
        if (decision.Leg == 0)
        {
            _intended = flat.sqrMagnitude > 0.01f ? flat.normalized : transform.forward;
        }

        Vector3 dir;
        float metres;
        if (decision.Leg == 0)
        {
            FirstLeg(decision, from, tag, out dir, out metres);
        }
        else
        {
            SecondLeg(from, tag, out dir, out metres);
        }

        _legStart = from;
        _legLast = from;
        _legPlanned = metres;
        _legBegan = Time.time;
        _legStalled = 0f;
        _legTarget = from + dir * metres;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.StartLeg:0", 2d))
        {
            ModLog.Every("TrollRecovery.StartLeg:0", 2d, $"TrollRecovery.StartLeg: done - leg {decision.Leg}, {metres} m - inputs (from={from}, dir={dir})");
        }
    }

    // Leg 1 of a detour: the best of the candidate directions (D-174), or no walk at all when none can be walked.
    private void FirstLeg(RecoveryDecision decision, Vector3 from, string tag, out Vector3 dir, out float metres)
    {
        Side side = decision.LegSide;
        string why = SearchCandidates(from, side);
        int pick = StuckRules.PickCandidate(CandMetres);
        metres = pick >= 0 ? CandMetres[pick] : 0f;
        dir = pick >= 0 ? CandDirs[pick] : LegDir(side);
        string otherName = _other != null ? TrollTaming.Tag(_other) : "a troll";
        string headOnText = decision.HeadOn ? " (head on with " + otherName + ")" : "";
        ModLog.Info("TrollRecovery: " + tag + " detour " + decision.DetourNumber + headOnText + ", leg 1: " +
                    (pick >= 0
                        ? "turns " + CandNames[pick] + " degrees, walks " + metres.ToString("F0") + " m"
                        : "no walkable candidate") + " - candidates:" + why);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.FirstLeg:0", 2d))
        {
            ModLog.Every("TrollRecovery.FirstLeg:0", 2d, $"TrollRecovery.FirstLeg: done - pick {pick}, {metres} m - inputs (from={from})");
        }
    }

    // D-174: a search over CandidateAngles on both sides (preferred side first), each candidate checked metre by metre
    // and by the path search; the reason every rejected candidate failed is logged (the log of the far-troll run only
    // said "right 0 m / left 0 m"). Fills the candidate lists; returns the text of all candidates.
    private string SearchCandidates(Vector3 from, Side side)
    {
        CandMetres.Clear();
        CandDirs.Clear();
        CandNames.Clear();
        var why = new StringBuilder();
        for (int pass = 0; pass < 2; pass++)
        {
            Side sd = pass == 0 ? side : StuckRules.Opposite(side);
            foreach (float a in StuckRules.CandidateAngles)
            {
                float cx, cz;
                StuckRules.Rotate(_intended.x, _intended.z, sd, a, out cx, out cz);
                var cdir = new Vector3(cx, 0f, cz);
                string reason;
                float m = PlanMetres(from, cdir, StuckRules.CandidateMetres(a), out reason);
                CandMetres.Add(m);
                CandDirs.Add(cdir);
                CandNames.Add(sd + " " + a.ToString("0"));
                why.Append(" ").Append(sd == Side.Right ? "R" : "L").Append(a.ToString("0")).Append(" ")
                    .Append(m.ToString("0")).Append(" m");
                if (reason.Length > 0)
                {
                    why.Append(" (").Append(reason).Append(")");
                }

                why.Append(";");
            }
        }

        string text = why.ToString();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.SearchCandidates:113", 2d))
        {
            ModLog.Every("TrollRecovery.SearchCandidates:113", 2d, $"TrollRecovery.SearchCandidates: returns {text} (line 113) - inputs (from={from}, side={side})");
        }

        return text;
    }

    // The second leg of the L: turn back (90 degrees the other way) to the intended direction.
    private void SecondLeg(Vector3 from, string tag, out Vector3 dir, out float metres)
    {
        dir = _intended;
        string reason2;
        metres = PlanMetres(from, dir, StuckRules.LegMetres, out reason2);
        ModLog.Info("TrollRecovery: " + tag +
                    " detour 2, leg 2: turns back to its intended direction, valid ground " +
                    metres.ToString("F0") + " m" + (reason2.Length > 0 ? " (" + reason2 + ")" : "") + ", walks it");
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.SecondLeg:0", 2d))
        {
            ModLog.Every("TrollRecovery.SecondLeg:0", 2d, $"TrollRecovery.SecondLeg: done - {metres} m - inputs (from={from}, tag={tag})");
        }
    }

    private Vector3 LegDir(Side s)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.LegDir", 2d))
        {
            ModLog.Every("TrollRecovery.LegDir", 2d, $"TrollRecovery.LegDir(s={s})");
        }

        float dx, dz;
        StuckRules.Direction(_intended.x, _intended.z, s, out dx, out dz);
        {
            var legDir = new Vector3(dx, 0f, dz);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.LegDir:148", 2d))
            {
                ModLog.Every("TrollRecovery.LegDir:114", 2d,
                    $"TrollRecovery.LegDir: returns {legDir} (line 148)");
            }

            return legDir;
        }
    }

    private float GroundY(Vector3 p, float refY)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.GroundY", 2d))
        {
            ModLog.Every("TrollRecovery.GroundY", 2d, $"TrollRecovery.GroundY(p={p}, refY={refY})");
        }

        if (_groundMask == 0)
        {
            _groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
        }

        int n = Physics.RaycastNonAlloc(new Vector3(p.x, refY + 30f, p.z), Vector3.down, DownHits, 80f, _groundMask,
            QueryTriggerInteraction.Ignore);
        float best, lowest;
        ScanHits(n, refY, out best, out lowest);
        float groundY;
        if (best > float.MinValue)
        {
            groundY = best;
        }
        else if (lowest < float.MaxValue)
        {
            groundY = lowest;
        }
        else
        {
            groundY = SolidOrSame(p);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.GroundY:187", 2d))
        {
            ModLog.Every("TrollRecovery.GroundY:187", 2d, $"TrollRecovery.GroundY: returns {groundY} (line 187)");
        }

        return groundY;
    }

    // Of the ray hits (not the troll's own): the highest one the troll can walk up to, and the lowest of all.
    private void ScanHits(int n, float refY, out float best, out float lowest)
    {
        best = float.MinValue;
        lowest = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Collider c = DownHits[i].collider;
            if (c != null && !c.transform.IsChildOf(transform))
            {
                float y = DownHits[i].point.y;
                if (y < lowest)
                {
                    lowest = y;
                }

                if (y <= refY + WalkUp && y > best)
                {
                    best = y;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.ScanHits:0", 2d))
        {
            ModLog.Every("TrollRecovery.ScanHits:0", 2d,
                $"TrollRecovery.ScanHits: done - best {best}, lowest {lowest} - inputs (n={n}, refY={refY})");
        }
    }

    // No ray hit: the game's solid height at the spot, else the spot's own height.
    private static float SolidOrSame(Vector3 p)
    {
        float h;
        float y = ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(p, out h) ? h : p.y;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.SolidOrSame:230", 2d))
        {
            ModLog.Every("TrollRecovery.SolidOrSame:230", 2d, $"TrollRecovery.SolidOrSame: returns {y} (line 230) - inputs (p={p})");
        }

        return y;
    }

    // The valid metres of a leg from `from` along `dir` (at most `max`): every metre needs ground that does not jump,
    // shallow liquid and a free line (StuckRules.StepOk), and the game's path search must find a way to the end (a
    // point it cannot reach is shortened). D-174: `reason` says why the leg stops short ("" = full length) - and when
    // the path search fails even for the first metre that the ground probes accept, the area has no path data (far from
    // the player): the ground result stands, said in `reason`.
    private float PlanMetres(Vector3 from, Vector3 dir, float max, out string reason)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.PlanMetres", 2d))
        {
            ModLog.Every("TrollRecovery.PlanMetres", 2d,
                $"TrollRecovery.PlanMetres(from={from}, dir={dir}, max={max})");
        }

        reason = "";
        List<bool> steps = ProbeSteps(from, dir, max, ref reason);
        float metres = StuckRules.PlanMetres(steps, max);
        BaseAI ai = GetComponent<BaseAI>();
        float result = metres < StuckRules.MinLegMetres || Pathfinding.instance == null || ai == null
            ? Mathf.Max(0f, metres)
            : ByPathSearch(from, dir, metres, ai, ref reason);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.PlanMetres:258", 2d))
        {
            ModLog.Every("TrollRecovery.PlanMetres:258", 2d, $"TrollRecovery.PlanMetres: returns {result} (line 258) - reason {reason}");
        }

        return result;
    }

    // One probe per metre along the leg: is the step ok (ground that does not jump, shallow liquid, free line)? The
    // first bad step says why in `reason`.
    private List<bool> ProbeSteps(Vector3 from, Vector3 dir, float max, ref string reason)
    {
        if (_blockMask == 0)
        {
            _blockMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "vehicle");
        }

        var steps = new List<bool>();
        Vector3 prev = from;
        float prevH = GroundY(from, from.y);
        for (int i = 1; i <= (int)max; i++)
        {
            Vector3 p = from + dir * i;
            float h = GroundY(p, prevH);
            float depth = Mathf.Max(0f, Floating.GetLiquidLevel(new Vector3(p.x, h, p.z)) - h);
            bool blocked = Physics.Linecast(prev + Vector3.up * ChestHeight, p + Vector3.up * ChestHeight, _blockMask,
                QueryTriggerInteraction.Ignore);
            bool ok = StuckRules.StepOk(h - prevH, depth, blocked);
            if (!ok && reason.Length == 0)
            {
                reason = StepWhy(h - prevH, depth, blocked) + " at " + i + " m";
            }

            steps.Add(ok);
            prev = new Vector3(p.x, h, p.z);
            prevH = h;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.ProbeSteps:297", 2d))
        {
            ModLog.Every("TrollRecovery.ProbeSteps:0", 2d,
                $"TrollRecovery.ProbeSteps: returns {steps} (line 297) - reason {reason} - inputs (from={from}, dir={dir}, max={max})");
        }

        return steps;
    }

    // Why a step is not ok: blocked, water, or a height change.
    private static string StepWhy(float heightChange, float depth, bool blocked)
    {
        string why = "height change " + heightChange.ToString("F1") + " m";
        if (blocked)
        {
            why = "blocked";
        }
        else if (depth > StuckRules.MaxWaterDepth)
        {
            why = "water " + depth.ToString("F1") + " m";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.StepWhy:318", 2d))
        {
            ModLog.Every("TrollRecovery.StepWhy:318", 2d, $"TrollRecovery.StepWhy: returns {why} (line 318)");
        }

        return why;
    }

    // The game's path search must find a way to the end of the leg (a point it cannot reach is shortened). D-174: when
    // the path search fails even for the first metre that the ground probes accept, the area has no path data (far from
    // the player): the ground result stands, said in `reason`.
    private static float ByPathSearch(Vector3 from, Vector3 dir, float metres, BaseAI ai, ref string reason)
    {
        var path = new List<Vector3>();
        float ground = metres;
        while (metres >= StuckRules.MinLegMetres &&
               !Pathfinding.instance.GetPath(from, from + dir * metres, path, ai.m_pathAgentType))
        {
            metres -= 2f;
        }

        float result = Mathf.Max(0f, metres);
        if (metres >= StuckRules.MinLegMetres)
        {
            if (metres < ground - 0.01f)
            {
                reason = "path search shortened it from " + ground.ToString("0") + " m";
            }
        }
        else if (Pathfinding.instance.GetPath(from, from + dir * StuckRules.MinLegMetres, path, ai.m_pathAgentType))
        {
            reason = "path search: no way";
        }
        else
        {
            reason = "no path data here - ground probes used";
            result = ground;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.ByPathSearch:357", 2d))
        {
            ModLog.Every("TrollRecovery.ByPathSearch:357", 2d, $"TrollRecovery.ByPathSearch: returns {result} (line 357) - reason {reason}");
        }

        return result;
    }

    private bool LegDone(float dt)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.LegDone", 2d))
        {
            ModLog.Every("TrollRecovery.LegDone", 2d, $"TrollRecovery.LegDone(dt={dt})");
        }

        Vector3 pos = transform.position;
        float moved = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(_legLast.x, 0f, _legLast.z));
        _legStalled = moved < StuckRules.LegStallMetres * dt / StuckRules.LegStallSeconds ? _legStalled + dt : 0f;
        _legLast = pos;
        float walked = Flat2(_legStart);
        bool clear = M.HeadOn && _other != null &&
                     StuckRules.HeadOnClear(Vector3.Distance(pos, _other.transform.position));
        {
            bool legDone = clear || StuckRules.LegDone(walked, _legPlanned, Time.time - _legBegan, _legStalled);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.LegDone:382", 2d))
            {
                ModLog.Every("TrollRecovery.LegDone:240", 2d,
                    $"TrollRecovery.LegDone: returns {legDone} (line 382)");
            }

            return legDone;
        }
    }

    // ---- driving ----

    private bool Drive(float dt, ITrollCombat combat)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive", 2d))
        {
            ModLog.Every("TrollRecovery.Drive", 2d, $"TrollRecovery.Drive(dt={dt}, combat={combat})");
        }

        if (RiddenGate.Refuses(GetComponent<Character>(), "TrollRecovery.Drive"))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:404", 2d))
                {
                    ModLog.Every("TrollRecovery.Drive:250", 2d,
                        $"TrollRecovery.Drive: returns false (line 404) - inputs (dt={dt}, combat={combat})");
                }

                return false;
            }
        }

        ITrollMovement mv = _ctx.Capabilities.Movement;
        if (mv == null)
        {
            {
                bool drive = mv != null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:419", 2d))
                {
                    ModLog.Every("TrollRecovery.Drive:256", 2d,
                        $"TrollRecovery.Drive: returns {drive} (line 419)");
                }

                return drive;
            }
        }

        if (M.Stage == RecoveryStage.Leg)
        {
            mv.MoveTo(dt, _legTarget, 0.4f, true);
            {
                bool driveResult = M.Stage == RecoveryStage.Leg;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:434", 2d))
                {
                    ModLog.Every("TrollRecovery.Drive:262", 2d,
                        $"TrollRecovery.Drive: returns {driveResult} (line 434)");
                }

                return driveResult;
            }
        }

        if (M.Stage == RecoveryStage.Ledge)
        {
            {
                bool ledgeStep = LedgeStep(dt, mv);
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:448", 2d))
                {
                    ModLog.Every("TrollRecovery.Drive:267", 2d,
                        $"TrollRecovery.Drive: returns {ledgeStep} (line 448)");
                }

                return ledgeStep;
            } // item 5
        }

        if (M.Stage != RecoveryStage.Rage)
        {
            {
                bool driveValue = M.Stage == RecoveryStage.Rage;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:462", 2d))
                {
                    ModLog.Every("TrollRecovery.Drive:272", 2d,
                        $"TrollRecovery.Drive: returns {driveValue} (line 462)");
                }

                return driveValue;
            }
        }

        if (_rageTarget == null)
        {
            mv.MoveTo(dt, _goal, 1f, false);
            {
                bool drive2 = _rageTarget == null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:477", 2d))
                {
                    ModLog.Every("TrollRecovery.Drive:278", 2d,
                        $"TrollRecovery.Drive: returns {drive2} (line 477)");
                }

                return drive2;
            }
        } // gone already: walks on to its goal while the 5 s run out

        Collider c = _rageTarget.GetComponentInChildren<Collider>();
        Vector3 point = c != null
            ? ColliderPoints.Closest(c, transform.position + Vector3.up * ChestHeight,
                "TrollRecovery.Rage") // T-217 O3: a rock's base_model is a non-convex mesh
            : _rageTarget.transform.position;
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        if (flat.magnitude > RageReach)
        {
            mv.MoveTo(dt, point, 1.5f, false);
        }
        else
        {
            mv.Stop();
        }

        mv.LookAt(point);
        if (combat.InAttack || Time.time < _nextSwing || !mv.IsLookingAt(point, 40f))
        {
            {
                bool drive3 = M.Stage == RecoveryStage.Rage;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:508", 2d))
                {
                    ModLog.Every("TrollRecovery.Drive:299", 2d,
                        $"TrollRecovery.Drive: returns {drive3} (line 508)");
                }

                return drive3;
            }
        }

        bool low = c != null && c.bounds.max.y < transform.position.y + 1f;
        if (combat.SwingAt(_rageTarget, low))
        {
            _nextSwing = Time.time + SwingGap;
        }

        {
            bool drive4 = M.Stage == RecoveryStage.Rage;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Drive:525", 2d))
            {
                ModLog.Every("TrollRecovery.Drive:525", 2d, $"TrollRecovery.Drive: returns {drive4} (line 525)");
            }

            return drive4;
        }
    }

    // A sphere cast along the line to the goal, chest height: the nearest thing that is not the troll itself and not
    // the resource it walks to.
    private void Probe(out bool rageable, out bool headOn)
    {
        rageable = false;
        headOn = false;
        _kind = Obstruction.None;
        _obstacleName = "nothing found";
        _rageTarget = null;
        _other = null;
        if (_mask == 0)
        {
            _mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid", "terrain",
                "character", "character_net", "vehicle");
        }

        Vector3 dir = _goal - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Probe:556", 2d))
                {
                    ModLog.Every("TrollRecovery.Probe:330", 2d,
                        $"TrollRecovery.Probe: returns (line 556) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        dir.Normalize();
        Vector3 origin = transform.position + Vector3.up * ChestHeight;
        var best = default(RaycastHit);
        float bestD = float.MaxValue;
        foreach (RaycastHit h in Physics.SphereCastAll(origin, ProbeRadius, dir, ProbeDistance, _mask,
                     QueryTriggerInteraction.Ignore))
        {
            if (h.collider == null || h.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (_goalObject != null && h.collider.transform.IsChildOf(_goalObject.transform))
            {
                continue;
            }

            if (h.distance < bestD)
            {
                bestD = h.distance;
                best = h;
            }
        }

        if (best.collider == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRecovery.Probe:593", 2d))
                {
                    ModLog.Every("TrollRecovery.Probe:359", 2d,
                        $"TrollRecovery.Probe: returns (line 593) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        Collider c = best.collider;
        Character ch = c.GetComponentInParent<Character>();
        Piece piece = c.GetComponentInParent<Piece>();
        bool playerBuilt = piece != null && piece.IsPlacedByPlayer();
        bool breakable = c.GetComponentInParent<IDestructible>() != null;
        // D-214 (user 2026-11-10): a plain rock (Stone / Flint only) is walked around, never smashed - only ore rocks,
        // logs, stumps and small natural things are
        string plainRock;
        bool plain = breakable && ch == null && piece == null && PlainRocks.Is(c, out plainRock);
        _kind = StuckRules.Classify(ch != null, ch != null && ch.IsPlayer(), ch != null && ch.IsTamed(), playerBuilt,
            breakable && !plain);
        GameObject root = c.gameObject;
        if (ch != null)
        {
            root = ch.gameObject;
        }
        else if (piece != null)
        {
            root = piece.gameObject;
        }

        _obstacleName = root.name + " (" + c.name + ", " + bestD.ToString("F1") + " m)";
        rageable = StuckRules.Rageable(_kind);
        if (piece != null && _kind == Obstruction.Destructible && LoggedPieces.Add(piece.GetInstanceID()))
        {
            // D-172 (user): a fortress wall / world piece as Destructible is normal; a wall a player built as
            // Destructible (placedByPlayer false) is the anomaly
            ZNetView pv = piece.GetComponent<ZNetView>();
            ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " treats piece " + piece.name +
                        " as destructible: placedByPlayer " + piece.IsPlacedByPlayer() + ", GetCreator " +
                        piece.GetCreator()
                        + ", ZDO creator " +
                        (pv != null && pv.IsValid()
                            ? pv.GetZDO().GetLong(ZDOVars.s_creator).ToString()
                            : "no valid ZDO") + ", layer " + LayerMask.LayerToName(c.gameObject.layer));
        }

        if (rageable)
        {
            _rageTarget = ch != null ? ch.gameObject : c.gameObject;
        }

        if (ch != null && ch.IsTamed() && TrollTaming.IsTroll(ch))
        {
            Vector3 mf = transform.forward;
            Vector3 of = ch.transform.forward;
            headOn = StuckRules.HeadOn(new GroundPoint(transform.position.x, transform.position.z),
                new GroundPoint(mf.x, mf.z),
                new GroundPoint(ch.transform.position.x, ch.transform.position.z), new GroundPoint(of.x, of.z));
            if (headOn)
            {
                _other = ch;
            }
        }
    }
}
