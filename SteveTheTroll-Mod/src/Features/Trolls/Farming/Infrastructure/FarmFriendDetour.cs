// FarmFriendDetour.cs - D-151 (user: "there is a friendly troll right in front of me, let's re-route next to ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     D-151 (user: "there is a friendly troll right in front of me, let's re-route next to it"): every 0.25 s the own
///     tamed trolls are checked; one standing on the line to the target, in front, makes this troll walk to a point
///     beside it for DetourSeconds, on the side away from the line (two trolls head on pass each other). One per
///     farmer. D-170: moved out of TrollFarmer unchanged (class size).
/// </summary>
internal sealed class FarmFriendDetour
{
    private const float NearMetres = 6f;

    // 2026-11-05: two legs (TargetRules.SideStep, then Waypoint), each at most TargetRules.LegSeconds of its length
    // (2026-11-07: was a fixed 1.5 s, too short for the 4 m sideways leg); a leg ends early within ArriveMetres of its
    // point
    private const float DetourCheckSeconds = 0.25f;
    private const float LogSeconds = 10f;
    private const float ArriveMetres = 0.8f;

    private Vector3 _detourTo;
    private Vector3 _secondLeg;
    private float _detourUntil;
    private float _nextCheck;
    private float _nextLog;
    private float _nextNearLog;
    private int _detours;
    private bool _onFirstLeg;

    /// Detours started / first (sideways) legs done / friends passed this session (the farm-friend-detour test logs
    /// them, so the log says whether the detour code ran at all).
    internal static int Triggers { get; set; }

    internal static int SidewaysDone { get; set; }
    internal static int Passed { get; set; }

    /// 2026-11-15 (full runs 4-7 red, farm-friend-detour): true while a detour runs (sideways leg or second leg). The
    /// sideways step is no progress towards the goal, so TrollRecovery must not count it as 'stuck' (its stuck rule
    /// started its own 20 m leg 1-2 s into the detour and the detour never finished). Expected outcome: true during a
    /// detour.
    internal bool Active => _onFirstLeg || Time.time < _detourUntil;

    /// Expected outcome: true = walk to `around` this frame (a friendly troll stands in the way, or the detour still
    /// runs).
    internal bool Check(GameObject self, Vector3 goal, string targetName, out Vector3 around)
    {
        around = goal;
        bool detour = false;
        if (Time.time < _detourUntil)
        {
            detour = Walk(self, goal, ref around);
        }
        else if (_onFirstLeg)
        {
            // the sideways leg ran out of time before it arrived: the second leg still follows, so the walker never
            // turns back into the friend
            _onFirstLeg = false;
            _detourTo = _secondLeg;
            _detourUntil = Time.time + LegTime(self.transform.position, _detourTo);
            around = _detourTo;
            detour = true;
        }
        else if (Time.time >= _nextCheck)
        {
            detour = FindBlocker(self, goal, targetName, ref around);
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("FarmFriendDetour.Check:70", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmFriendDetour.Check:70", RuleLog.StatusSeconds,
                $"FarmFriendDetour.Check: returns {detour} - inputs (self={self}, goal={goal}, " +
                $"targetName={targetName})");
        }

        return detour;
    }

    // A detour is under way: the first leg turns into the second one on arrival, the second ends the detour. Returns
    // true while the walker still goes around the friend.
    private bool Walk(GameObject self, Vector3 goal, ref Vector3 around)
    {
        bool going = true;
        Vector3 left = _detourTo - self.transform.position;
        left.y = 0f;
        if (_onFirstLeg && left.magnitude <= ArriveMetres)
        {
            _onFirstLeg = false; // sideways step done: now parallel past the friend
            SidewaysDone++;
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(self.transform) + " detour: sideways leg done at " +
                        self.transform.position.ToString("F1", CultureInfo.InvariantCulture) + ", now past the friend ("
                            + SidewaysDone +
                        " sideways leg(s) done)");
            _detourTo = _secondLeg;
            _detourUntil = Time.time + LegTime(self.transform.position, _detourTo);
        }
        else if (!_onFirstLeg && left.magnitude <= ArriveMetres)
        {
            _detourUntil = 0f; // past the friend: straight on to the goal
            Passed++;
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(self.transform) + " detour: past the friend at " +
                        self.transform.position.ToString("F1", CultureInfo.InvariantCulture) + ", straight on to "
                            + goal.ToString("F1", CultureInfo.InvariantCulture) + " (" +
                        Passed + " passed)");
            going = false;
        }
        else
        {
            // nothing else to do for this case
        }

        if (going)
        {
            around = _detourTo;
        }

        if (RuleLog.Due("FarmFriendDetour.Walk:110", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmFriendDetour.Walk:110", RuleLog.StatusSeconds,
                $"FarmFriendDetour.Walk: returns {going} - inputs (self={self}, goal={goal})");
        }

        return going;
    }

    // Looks for another troll that stands in the way to the goal; the first one starts a detour. Returns true then.
    private bool FindBlocker(GameObject self, Vector3 goal, string targetName, ref Vector3 around)
    {
        _nextCheck = Time.time + DetourCheckSeconds;
        Vector3 p = self.transform.position;
        bool found = false;
        foreach (Character c in Character.GetAllCharacters())
        {
            bool other = TrollIs.Tamed(c) && c.gameObject != self;
            if (!found && other)
            {
                Vector3 o = c.transform.position;
                var me = new GroundPoint(p.x, p.z);
                var goalPoint = new GroundPoint(goal.x, goal.z);
                var friend = new GroundPoint(o.x, o.z);
                bool blocked = TargetRules.Blocked(me, goalPoint, friend, TargetRules.Ahead, TargetRules.HalfWidth);
                Near(self, c, p, goal, o, blocked);
                if (blocked)
                {
                    Begin(self, c, p, goal, o, targetName);
                    around = _detourTo;
                    found = true;
                }
            }
        }

        if (RuleLog.Due("FarmFriendDetour.FindBlocker:144", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmFriendDetour.FindBlocker:144", RuleLog.StatusSeconds,
                $"FarmFriendDetour.FindBlocker: returns {found} - inputs (self={self}, goal={goal})");
        }

        return found;
    }

    // The detour around the friend `c` starts: the sideways step first, then the waypoint past it.
    private void Begin(GameObject self, Character c, Vector3 p, Vector3 goal, Vector3 o, string targetName)
    {
        var me = new GroundPoint(p.x, p.z);
        var goalPoint = new GroundPoint(goal.x, goal.z);
        var friend = new GroundPoint(o.x, o.z);
        GroundPoint step = TargetRules.SideStep(me, goalPoint, friend, TargetRules.Side);
        GroundPoint way = TargetRules.Waypoint(me, goalPoint, friend, TargetRules.Side);
        _detourTo = new Vector3(step.X, p.y, step.Z);
        _secondLeg = new Vector3(way.X, p.y, way.Z);
        _onFirstLeg = true;
        _detourUntil = Time.time + LegTime(p, _detourTo);
        _detours++;
        Triggers++;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(self.transform) + " detour started (trigger " + Triggers +
                    "): me " + p.ToString("F1", CultureInfo.InvariantCulture) +
                    ", goal " + goal.ToString("F1", CultureInfo.InvariantCulture) +
                    ", friend " + o.ToString("F1", CultureInfo.InvariantCulture) +
                    ", first leg to " + _detourTo.ToString("F1", CultureInfo.InvariantCulture) +
                    ", second leg to " + _secondLeg.ToString("F1", CultureInfo.InvariantCulture));
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogSeconds;
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(self.transform) + " steps around " + TrollTaming.Tag(c) +
                        " standing " + new Vector2(o.x - p.x, o.z - p.z).magnitude.ToString("F1",
                            CultureInfo.InvariantCulture) +
                        " m ahead on the way to "
                        + targetName + " - sideways " + TargetRules.Side.ToString("0", CultureInfo.InvariantCulture)
                            + " m, then past it (" +
                        _detours + " detour(s) so far)");
        }

        if (RuleLog.Due("FarmFriendDetour.Begin:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmFriendDetour.Begin:0", RuleLog.StatusSeconds,
                $"FarmFriendDetour.Begin: done - inputs (self={self}, c={c}, goal={goal})");
        }
    }

    /// Seconds the leg from `from` to `to` may take (flat distance, see TargetRules.LegSeconds).
    private static float LegTime(Vector3 from, Vector3 to)
    {
        if (RuleLog.Due("FarmFriendDetour.LegTime", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmFriendDetour.LegTime", RuleLog.StatusSeconds,
                $"FarmFriendDetour.LegTime(from={from}, to={to})");
        }

        Vector3 d = to - from;
        d.y = 0f;
        float legSeconds = TargetRules.LegSeconds(d.magnitude);
        if (RuleLog.Due("FarmFriendDetour.LegTime:198", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarmFriendDetour.LegTime:198", RuleLog.StatusSeconds,
                $"FarmFriendDetour.LegTime: returns {legSeconds}");
        }

        return legSeconds;
    }

    /// D-178 (fix11 farm-friend-detour: the farmer passed a friend standing on its line 7 m wide and this never fired -
    /// nothing said where the friend was): once a second, a tamed troll within 6 m is logged with how far ahead (along
    /// the line to the goal) and how far beside it stands, and whether that counts as in the way.
    private void Near(GameObject self, Character c, Vector3 p, Vector3 goal, Vector3 o, bool blocked)
    {
        Vector3 rel = o - p;
        rel.y = 0f;
        if (rel.magnitude > NearMetres || Time.time < _nextNearLog)
        {
            if (RuleLog.Due("FarmFriendDetour.Near:219", RuleLog.StatusSeconds))
            {
                RuleLog.Every("FarmFriendDetour.Near:219", RuleLog.StatusSeconds,
                    $"FarmFriendDetour.Near: returns - inputs (self={self}, c={c}, p={p}, goal={goal}, o={o}, " +
                    $"blocked={blocked})");
            }

            return;
        }

        _nextNearLog = Time.time + 1f;
        Vector3 line = goal - p;
        line.y = 0f;
        float len = line.magnitude;
        Vector3 dir = len > 0.01f ? line / len : Vector3.forward;
        float along = Vector3.Dot(rel, dir);
        float beside = dir.x * rel.z - dir.z * rel.x;
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(self.transform) + " near " + TrollTaming.Tag(c) + " - " +
                    along.ToString("F1", CultureInfo.InvariantCulture) + " m ahead, "
                        + beside.ToString("F1", CultureInfo.InvariantCulture) +
                    " m beside the line to the goal (" + len.ToString("F1", CultureInfo.InvariantCulture)
                        + " m away; in the way when 0 .. " +
                    TargetRules.Ahead + " m ahead and within " + TargetRules.HalfWidth +
                    " m beside): " + (blocked ? "IN THE WAY" : "not in the way") + " [me "
                        + p.ToString("F1", CultureInfo.InvariantCulture) +
                    ", goal " + goal.ToString("F1", CultureInfo.InvariantCulture) +
                    ", friend " + o.ToString("F1", CultureInfo.InvariantCulture) + "]");
    }
}
