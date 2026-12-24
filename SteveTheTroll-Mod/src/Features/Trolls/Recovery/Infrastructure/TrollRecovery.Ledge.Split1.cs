// TrollRecovery.Ledge.Split1.cs - Size split of TrollRecovery (PROJECT_RULES 7): the members of TrollRecovery.Ledge.cs
// ...

using System;
using System.Globalization;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

// Size split of TrollRecovery (PROJECT_RULES 7): the members of TrollRecovery.Ledge.cs that did not fit the 500-line
// limit, unchanged.
internal sealed partial class TrollRecovery
{
    // Moves the troll one step along the offset, or refuses (solid thing at chest height, zone not loaded).
    private void LedgeMove(ZoneSystem zs, Vector3 pos, Vector3 offset, ITrollMovement mv)
    {
        Vector3 next = pos + offset;
        // 2026-11-07 (full run agent24-full3, ledge-forced-medium-down): the walk that ran before (the explore travel
        // to a far place) had left the game's move direction set, and the game's character update kept pushing the
        // troll that way every physics step - 24 m sideways in 40 s while these steps went the other way. The ledge
        // walk drives the troll itself, so the game's own movement is switched off every step.
        mv.Stop();
        mv.LookAt(next);
        bool zoneLoaded = zs.IsZoneLoaded(ZoneSystem.GetZone(next));
        if (!zoneLoaded || Blocked(pos, next))
        {
            // no move this frame: the stall counter of LedgeDone ends the walk
            string key = "TrollRecovery.ledgestep." + TrollTaming.Tag(this);
            if (RuleLog.Due(key, 1d))
            {
                RuleLog.Every(key, 1d, TrollTaming.Tag(this) + " ledge step refused at "
                                                             + pos.ToString("F1", CultureInfo.InvariantCulture) +
                                                             " towards " + next.ToString("F1",
                                                                 CultureInfo.InvariantCulture) + ": " +
                                                             (zoneLoaded
                                                                 ? "something solid at chest height is in the way (" +
                                                                   _lastBlocker + ")"
                                                                 : "the zone ahead is not loaded"));
            }
        }
        else
        {
            var target = new Vector3(next.x, zs.GetGroundHeight(next) + 0.05f, next.z);
            transform.position = target;
            Rigidbody body = GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = target;
                body.linearVelocity = Vector3.zero;
            }
        }

        if (RuleLog.Due("TrollRecovery.LedgeMove:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeMove:0", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeMove: done - zone loaded {zoneLoaded} - inputs (pos={pos}, offset={offset})");
        }
    }


    // Something solid at chest height between the two points (not the troll itself, not the thing it walks to): the
    // ledge walk does not walk through trunks, rocks and walls.
    private bool Blocked(Vector3 from, Vector3 to)
    {
        if (RuleLog.Due("TrollRecovery.Blocked", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Blocked", RuleLog.StatusSeconds,
                $"TrollRecovery.Blocked(from={from}, to={to})");
        }

        if (_blockMask == 0)
        {
            _blockMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "vehicle");
        }

        Vector3 o = from + Vector3.up * ChestHeight;
        Vector3 delta = to - from;
        float len = delta.magnitude;
        int n = Physics.RaycastNonAlloc(o, delta / Mathf.Max(len, 0.001f), LedgeHits, len + ProbeRadius, _blockMask,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = LedgeHits[i].collider;
            if (c == null || c.transform.IsChildOf(transform) ||
                (_goalObject != null && c.transform.IsChildOf(_goalObject.transform)))
            {
                continue;
            }

            _lastBlocker = c.name + " (" + LayerMask.LayerToName(c.gameObject.layer) + ") " +
                           LedgeHits[i].distance.ToString("F1", CultureInfo.InvariantCulture) + " m ahead";
            if (RuleLog.Due("TrollRecovery.Blocked:540", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRecovery.Blocked:540", RuleLog.StatusSeconds,
                    $"TrollRecovery.Blocked: returns true - inputs (from={from}, to={to})");
            }

            return true;
        }

        if (RuleLog.Due("TrollRecovery.Blocked:551", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.Blocked:551", RuleLog.StatusSeconds,
                $"TrollRecovery.Blocked: returns false - inputs (from={from}, to={to})");
        }

        return false;
    }

    /// The counters as one line. Expected outcome: "started n, arrived n, stalled n, timed out n".
    internal static string LedgeStats()
    {
        if (RuleLog.Due("TrollRecovery.LedgeStats", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeStats", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeStats: entered (tick {Environment.TickCount})");
        }

        string ledgeStats = "started " + LedgeStarted + ", arrived " + LedgeArrived + ", stalled " +
                            LedgeStalledEnds + ", timed out " + LedgeTimeouts;
        if (RuleLog.Due("TrollRecovery.LedgeStats:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRecovery.LedgeStats:58", RuleLog.StatusSeconds,
                $"TrollRecovery.LedgeStats: returns {ledgeStats}");
        }

        return ledgeStats;
    }
}
