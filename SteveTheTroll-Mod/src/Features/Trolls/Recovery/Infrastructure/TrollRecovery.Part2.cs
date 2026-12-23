// TrollRecovery.Part2.cs - Part 2 of TrollRecovery (split out so the class stays under the size limit)

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

/// <summary>Part 2 of TrollRecovery (split out so the class stays under the size limit).</summary>
internal sealed partial class TrollRecovery
{
    private const float PointMetres = 1.5f;
    private const float LegReachMetres = 0.4f;
    private const float RayStartMetres = 2f;
    private const int Passes = 2;

    // ---- detour legs ----

    private void StartLeg(RecoveryDecision decision)
    {
        string tag = TrollTaming.Tag(this);
        Vector3 from = transform.position;
        Vector3 flat = _goal - from;
        flat.y = 0f;
        if (decision.Leg == 0)
        {
            _intended = flat.sqrMagnitude > TinyMetres ? flat.normalized : transform.forward;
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
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.StartLeg:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.StartLeg:0", RuleLog.StatusSeconds,
                $"TrollRecovery.StartLeg: done - leg {decision.Leg}, {metres} m - inputs (from={from}, dir={dir})");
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
                        ? "turns " + CandNames[pick] + " degrees, walks " + metres.ToString("F0", CultureInfo.InvariantCulture) + " m"
                        : "no walkable candidate") + " - candidates:" + why);
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.FirstLeg:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.FirstLeg:0", RuleLog.StatusSeconds,
                $"TrollRecovery.FirstLeg: done - pick {pick}, {metres} m - inputs (from={from})");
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
        for (int pass = 0; pass < Passes; pass++)
        {
            Side sd = pass == 0 ? side : StuckRules.Opposite(side);
            foreach (float a in StuckRules.CandidateAngles)
            {
                float cx;
                float cz;
                StuckRules.Rotate(_intended.x, _intended.z, sd, a, out cx, out cz);
                var cdir = new Vector3(cx, 0f, cz);
                string reason;
                float m = PlanMetres(from, cdir, StuckRules.CandidateMetres(a), out reason);
                CandMetres.Add(m);
                CandDirs.Add(cdir);
                CandNames.Add(sd + " " + a.ToString("0", CultureInfo.InvariantCulture));
                why.Append(" ").Append(sd == Side.Right ? "R" : "L").Append(a.ToString("0", CultureInfo.InvariantCulture)).Append(" ")
                    .Append(m.ToString("0", CultureInfo.InvariantCulture)).Append(" m");
                if (reason.Length > 0)
                {
                    why.Append(" (").Append(reason).Append(")");
                }

                why.Append(";");
            }
        }

        string text = why.ToString();
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.SearchCandidates:113", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.SearchCandidates:113", RuleLog.StatusSeconds,
                $"TrollRecovery.SearchCandidates: returns {text} - inputs (from={from}, side={side})");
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
                    metres.ToString("F0", CultureInfo.InvariantCulture) + " m" + (reason2.Length > 0 ? " (" + reason2 + ")" : "") + ", walks it");
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.SecondLeg:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.SecondLeg:0", RuleLog.StatusSeconds,
                $"TrollRecovery.SecondLeg: done - {metres} m - inputs (from={from}, tag={tag})");
        }
    }

    private Vector3 LegDir(Side s)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.LegDir", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LegDir", RuleLog.StatusSeconds, $"TrollRecovery.LegDir(s={s})");
        }

        float dx;
        float dz;
        StuckRules.Direction(_intended.x, _intended.z, s, out dx, out dz);
        var legDir = new Vector3(dx, 0f, dz);
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.LegDir:148", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LegDir:148", RuleLog.StatusSeconds,
                $"TrollRecovery.LegDir: returns {legDir}");
        }

        return legDir;
    }

    private float GroundY(Vector3 p, float refY)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.GroundY", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.GroundY", RuleLog.StatusSeconds, $"TrollRecovery.GroundY(p={p}, refY={refY})");
        }

        if (_groundMask == 0)
        {
            _groundMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
        }

        int n = Physics.RaycastNonAlloc(new Vector3(p.x, refY + 30f, p.z), Vector3.down, DownHits, 80f, _groundMask,
            QueryTriggerInteraction.Ignore);
        float best;
        float lowest;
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.GroundY:187", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.GroundY:187", RuleLog.StatusSeconds, $"TrollRecovery.GroundY: returns {groundY}");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.ScanHits:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.ScanHits:0", RuleLog.StatusSeconds,
                $"TrollRecovery.ScanHits: done - best {best}, lowest {lowest} - inputs (n={n}, refY={refY})");
        }
    }

    // No ray hit: the game's solid height at the spot, else the spot's own height.
    private static float SolidOrSame(Vector3 p)
    {
        float h;
        float y = ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(p, out h) ? h : p.y;
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.SolidOrSame:230", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.SolidOrSame:230", RuleLog.StatusSeconds,
                $"TrollRecovery.SolidOrSame: returns {y} - inputs (p={p})");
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
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.PlanMetres", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.PlanMetres", RuleLog.StatusSeconds,
                $"TrollRecovery.PlanMetres(from={from}, dir={dir}, max={max})");
        }

        reason = "";
        List<bool> steps = ProbeSteps(from, dir, max, ref reason);
        float metres = StuckRules.PlanMetres(steps, max);
        BaseAI ai = GetComponent<BaseAI>();
        float result = metres < StuckRules.MinLegMetres || Pathfinding.instance == null || ai == null
            ? Mathf.Max(0f, metres)
            : ByPathSearch(from, dir, metres, ai, ref reason);
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.PlanMetres:258", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.PlanMetres:258", RuleLog.StatusSeconds,
                $"TrollRecovery.PlanMetres: returns {result} - reason {reason}");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.ProbeSteps:297", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.ProbeSteps:297", RuleLog.StatusSeconds,
                $"TrollRecovery.ProbeSteps: returns {steps} - reason {reason} - inputs (from={from}, " +
                $"dir={dir}, max={max})");
        }

        return steps;
    }

    // Why a step is not ok: blocked, water, or a height change.
    private static string StepWhy(float heightChange, float depth, bool blocked)
    {
        string why = "height change " + heightChange.ToString("F1", CultureInfo.InvariantCulture) + " m";
        if (blocked)
        {
            why = "blocked";
        }
        else if (depth > StuckRules.MaxWaterDepth)
        {
            why = "water " + depth.ToString("F1", CultureInfo.InvariantCulture) + " m";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.StepWhy:318", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.StepWhy:318", RuleLog.StatusSeconds, $"TrollRecovery.StepWhy: returns {why}");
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
            metres -= RayStartMetres;
        }

        float result = Mathf.Max(0f, metres);
        if (metres >= StuckRules.MinLegMetres)
        {
            if (metres < ground - TinyMetres)
            {
                reason = "path search shortened it from " + ground.ToString("0", CultureInfo.InvariantCulture) + " m";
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.ByPathSearch:357", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.ByPathSearch:357", RuleLog.StatusSeconds,
                $"TrollRecovery.ByPathSearch: returns {result} - reason {reason}");
        }

        return result;
    }

    private bool LegDone(float dt)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.LegDone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LegDone", RuleLog.StatusSeconds, $"TrollRecovery.LegDone(dt={dt})");
        }

        Vector3 pos = transform.position;
        float moved = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(_legLast.x, 0f, _legLast.z));
        _legStalled = moved < StuckRules.LegStallMetres * dt / StuckRules.LegStallSeconds ? _legStalled + dt : 0f;
        _legLast = pos;
        float walked = Flat2(_legStart);
        bool clear = M.HeadOn && _other != null &&
                     StuckRules.HeadOnClear(Vector3.Distance(pos, _other.transform.position));
        bool legDone = clear || StuckRules.LegDone(walked, _legPlanned, Time.time - _legBegan, _legStalled);
        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.LegDone:382", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LegDone:382", RuleLog.StatusSeconds,
                $"TrollRecovery.LegDone: returns {legDone}");
        }

        return legDone;
    }

    // ---- driving ----

    private bool Drive(float dt, ITrollCombat combat)
    {
        bool result = false;
        if (!RiddenGate.Refuses(GetComponent<Character>(), "TrollRecovery.Drive"))
        {
            ITrollMovement mv = _ctx.Capabilities.Movement;
            if (mv != null)
            {
                result = DriveStage(dt, combat, mv);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.Drive:405", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Drive:405", RuleLog.StatusSeconds,
                $"TrollRecovery.Drive: returns {result} - inputs (dt={dt}, combat={combat})");
        }

        return result;
    }

    // One step of the running manoeuvre; true while it is still running.
    private bool DriveStage(float dt, ITrollCombat combat, ITrollMovement mv)
    {
        bool running = false;
        if (M.Stage == RecoveryStage.Leg)
        {
            mv.MoveTo(dt, _legTarget, LegReachMetres, true);
            running = M.Stage == RecoveryStage.Leg;
        }
        else if (M.Stage == RecoveryStage.Ledge)
        {
            running = LedgeStep(dt, mv); // item 5
        }
        else if (M.Stage == RecoveryStage.Rage)
        {
            running = RageStep(dt, combat, mv);
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.DriveStage:431", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.DriveStage:431", RuleLog.StatusSeconds,
                $"TrollRecovery.DriveStage: returns {running} - inputs (dt={dt}, stage={M.Stage})");
        }

        return running;
    }

    // Rage: walks up to the obstacle, looks at it and swings. Gone already: walks on to its goal while the 5 s run out.
    private bool RageStep(float dt, ITrollCombat combat, ITrollMovement mv)
    {
        bool running = true;
        if (_rageTarget != null)
        {
            Collider c = _rageTarget.GetComponentInChildren<Collider>();
            Vector3 point = c != null
                ? ColliderPoints.Closest(c, transform.position + Vector3.up * ChestHeight,
                    "TrollRecovery.Rage") // T-217 O3: a rock's base_model is a non-convex mesh
                : _rageTarget.transform.position;
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            if (flat.magnitude > RageReach)
            {
                mv.MoveTo(dt, point, PointMetres, false);
            }
            else
            {
                mv.Stop();
            }

            mv.LookAt(point);
            SwingIfReady(combat, mv, c, point);
            running = M.Stage == RecoveryStage.Rage;
        }
        else
        {
            mv.MoveTo(dt, _goal, 1f, false);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollRecovery.RageStep:470", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.RageStep:470", RuleLog.StatusSeconds,
                $"TrollRecovery.RageStep: returns {running} - inputs (dt={dt})");
        }

        return running;
    }
}
