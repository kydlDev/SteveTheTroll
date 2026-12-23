// TrollRecovery.Part2.Split1.cs - Size split of TrollRecovery (PROJECT_RULES 7): the members of TrollRecovery.Part2.cs
// ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

// Size split of TrollRecovery (PROJECT_RULES 7): the members of TrollRecovery.Part2.cs that did not fit the 500-line
// limit, unchanged.
internal sealed partial class TrollRecovery
{
    // Swings at the rage target when it is not busy, the swing gap is over and it looks at the target.
    private void SwingIfReady(ITrollCombat combat, ITrollMovement mv, Collider c, Vector3 point)
    {
        bool busy = combat.InAttack || Time.time < _nextSwing || !mv.IsLookingAt(point, 40f);
        if (!busy)
        {
            bool low = c != null && c.bounds.max.y < transform.position.y + 1f;
            if (combat.SwingAt(_rageTarget, low))
            {
                _nextSwing = Time.time + SwingGap;
            }
        }

        if (RuleLog.Due("TrollRecovery.SwingIfReady:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.SwingIfReady:0", RuleLog.StatusSeconds,
                $"TrollRecovery.SwingIfReady: done - busy {busy} - inputs (point={point})");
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
        float bestD = float.MaxValue;
        RaycastHit best = dir.sqrMagnitude < 0.01f ? default : NearestHit(dir.normalized, out bestD);
        if (best.collider != null)
        {
            Classify(best, bestD, out rageable, out headOn);
        }

        if (RuleLog.Due("TrollRecovery.Probe:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Probe:0", RuleLog.StatusSeconds,
                $"TrollRecovery.Probe: done - rageable {rageable}, head on {headOn} - inputs (kind={_kind}, tick " +
                $"{Environment.TickCount})");
        }
    }


    // The nearest thing in the way (not the troll itself, not its goal object); a default hit when nothing is.
    private RaycastHit NearestHit(Vector3 dir, out float bestD)
    {
        Vector3 origin = transform.position + Vector3.up * ChestHeight;
        var best = default(RaycastHit);
        bestD = float.MaxValue;
        foreach (RaycastHit h in Physics.SphereCastAll(origin, ProbeRadius, dir, ProbeDistance, _mask,
                     QueryTriggerInteraction.Ignore))
        {
            bool mine = h.collider == null || h.collider.transform.IsChildOf(transform);
            bool goalPart = _goalObject != null && h.collider != null &&
                            h.collider.transform.IsChildOf(_goalObject.transform);
            if (!mine && !goalPart && h.distance < bestD)
            {
                bestD = h.distance;
                best = h;
            }
        }

        if (RuleLog.Due("TrollRecovery.NearestHit:547", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.NearestHit:547", RuleLog.StatusSeconds,
                $"TrollRecovery.NearestHit: returns {best.collider} - inputs (dir={dir}) - {bestD}");
        }

        return best;
    }


    // What the hit is (character, player piece, destructible, plain rock ...), whether rage works on it and whether
    // another troll meets this one head on.
    private void Classify(RaycastHit best, float bestD, out bool rageable, out bool headOn)
    {
        Collider c = best.collider;
        Character ch = c.GetComponentInParent<Character>();
        Piece piece = c.GetComponentInParent<Piece>();
        _kind = KindOf(c, ch, piece);
        GameObject root = RootObject(c, ch, piece);
        _obstacleName = root.name + " (" + c.name + ", " + bestD.ToString("F1", CultureInfo.InvariantCulture) + " m)";
        rageable = StuckRules.Rageable(_kind);
        LogPiece(piece, c);
        if (rageable)
        {
            _rageTarget = ch != null ? ch.gameObject : c.gameObject;
        }

        headOn = HeadOnWith(ch);
        if (RuleLog.Due("TrollRecovery.Classify:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Classify:0", RuleLog.StatusSeconds,
                $"TrollRecovery.Classify: done - kind {_kind}, rageable {rageable}, head on {headOn} - inputs " +
                $"(c={c}, bestD={bestD})");
        }
    }

    private static Obstruction KindOf(Collider c, Character ch, Piece piece)
    {
        bool playerBuilt = piece != null && piece.IsPlacedByPlayer();
        bool breakable = c.GetComponentInParent<IDestructible>() != null;
        // D-214 (user 2026-11-10): a plain rock (Stone / Flint only) is walked around, never smashed - only ore rocks,
        // logs, stumps and small natural things are
        string plainRock;
        bool plain = breakable && ch == null && piece == null && PlainRocks.Is(c, out plainRock);
        Obstruction kind = StuckRules.Classify(ch != null, ch != null && ch.IsPlayer(), ch != null && ch.IsTamed(),
            playerBuilt,
            breakable && !plain);
        return RuleLog.Decision("TrollRecovery.KindOf", kind);
    }


    private static GameObject RootObject(Collider c, Character ch, Piece piece)
    {
        GameObject root = c.gameObject;
        if (ch != null)
        {
            root = ch.gameObject;
        }
        else if (piece != null)
        {
            root = piece.gameObject;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollRecovery.RootObject:598", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.RootObject:598", RuleLog.StatusSeconds,
                $"TrollRecovery.RootObject: returns {root} - inputs (c={c})");
        }

        return root;
    }


    // D-172 (user): a fortress wall / world piece as Destructible is normal; a wall a player built as Destructible
    // (placedByPlayer false) is the anomaly.
    private void LogPiece(Piece piece, Collider c)
    {
        if (piece != null && _kind == Obstruction.Destructible && LoggedPieces.Add(piece.GetInstanceID()))
        {
            ZNetView pv = piece.GetComponent<ZNetView>();
            string creator = pv != null && pv.IsValid()
                ? pv.GetZDO().GetLong(ZDOVars.s_creator).ToString()
                : "no valid ZDO";
            ModLog.Info("TrollRecovery: " + TrollTaming.Tag(this) + " treats piece " + piece.name +
                        " as destructible: placedByPlayer " + piece.IsPlacedByPlayer() + ", GetCreator " +
                        piece.GetCreator() + ", ZDO creator " + creator + ", layer " +
                        LayerMask.LayerToName(c.gameObject.layer));
        }

        if (RuleLog.Due("TrollRecovery.LogPiece:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LogPiece:0", RuleLog.StatusSeconds,
                $"TrollRecovery.LogPiece: done - inputs (piece={piece}, c={c})");
        }
    }


    // Another tamed troll that walks towards this one: remembered as `_other`.
    private bool HeadOnWith(Character ch)
    {
        bool headOn = false;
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

        if (RuleLog.Due("TrollRecovery.HeadOnWith:643", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.HeadOnWith:643", RuleLog.StatusSeconds,
                $"TrollRecovery.HeadOnWith: returns {headOn} - inputs (ch={ch})");
        }

        return headOn;
    }
}
