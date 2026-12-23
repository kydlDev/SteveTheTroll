// RageRules.cs - What one troll's rage clock holds (user 2026-12-11, D-238). Raging: the troll fights ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Combat.Domain;

/// <summary>
///     What one troll's rage clock holds (user 2026-12-11, D-238). Raging: the troll fights at once, faster and with
///     its secondary attack. EndsAt: when the rage runs out unless it is extended. StartedAt: when it began (the hard
///     limit counts from here). LockedUntil: the earliest time a new rage may begin.
/// </summary>
internal record struct RageState
{
    internal bool Raging { get; set; }
    internal float StartedAt { get; set; }
    internal float EndsAt { get; set; }
    internal float LockedUntil { get; set; }
}

/// <summary>
///     D-238 (user 2026-12-11): the game-free rules of the rage mode of a tamed troll. Any hostile creature within the
///     rage range of the troll or of its owner sends the troll into rage for RageSeconds; the rage gets ExtendSeconds
///     more when its time is up while an enemy is still near or when another enemy comes near, never longer than
///     MaxSeconds in total; after the hard limit the troll stays calm for LockSeconds (it still defends at its normal
///     speed). When the time is up and no enemy is near any more the rage ends and the same lock follows (D-240).
/// </summary>
internal static class RageRules
{
    /// The weapon part of the rage reach (m), on top of both body radii.
    internal const float WeaponReach = 2.5f;

    /// Is a creature close enough to start or keep a rage: within `range` of the troll or of its owner (0 = rage off, a
    /// negative owner distance = the owner is not around). Expected outcome: false for rage off.
    internal static bool InRange(float toTroll, float toOwner, float range)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.InRange", RuleLog.StatusSeconds,
                $"RageRules.InRange(toTroll={toTroll}, toOwner={toOwner}, range={range})");
        }

        bool inRange = range > 0f && (toTroll <= range || (toOwner >= 0f && toOwner <= range));
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.InRange:36", RuleLog.StatusSeconds, $"RageRules.InRange: returns {inRange}");
        }

        return inRange;
    }

    /// Does a creature call for rage (user 2026-12-12): it is within `range` of the troll (self protection), or within
    /// `range` of the owner while the troll is within `ownerRange` of the owner (protecting the owner). A rage that is
    /// already on (`raging`) keeps the owner's enemies without the second condition. Expected outcome: false for rage
    /// off (`range` 0), for no owner around (negative distances), and for a creature near the owner only while the
    /// troll is further than `ownerRange` from the owner and calm.
    internal static bool Protects(float toTroll, float toOwner, float trollToOwner, float range, float ownerRange,
        bool raging)
    {
        bool attackerNear = toOwner >= 0f && toOwner <= range;
        bool trollNear = trollToOwner >= 0f && trollToOwner <= ownerRange;
        bool ownerCovered = attackerNear && (raging || trollNear);
        bool protects = range > 0f && (toTroll <= range || ownerCovered);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.Protects", RuleLog.StatusSeconds,
                $"RageRules.Protects: returns {protects} - inputs (toTroll={toTroll}, toOwner={toOwner}, " +
                $"trollToOwner={trollToOwner}, range={range}, ownerRange={ownerRange}, raging={raging})");
        }

        return protects;
    }

    /// May a rage begin now: it is not raging and the lock after the last hard limit is over. Expected outcome: false
    /// while raging or locked.
    internal static bool CanBegin(RageState state, float now)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.CanBegin", RuleLog.StatusSeconds, $"RageRules.CanBegin(state={state}, now={now})");
        }

        bool canBegin = !state.Raging && now >= state.LockedUntil;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.CanBegin:44", RuleLog.StatusSeconds, $"RageRules.CanBegin: returns {canBegin}");
        }

        return canBegin;
    }

    /// The rage starts: it lasts `seconds`. Expected outcome: Raging with EndsAt = now + seconds.
    internal static RageState Begin(RageState state, float now, float seconds)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.Begin", RuleLog.StatusSeconds,
                $"RageRules.Begin(state={state}, now={now}, seconds={seconds})");
        }

        state.Raging = true;
        state.StartedAt = now;
        state.EndsAt = now + seconds;
        RageState beginResult = state;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.Begin:54", RuleLog.StatusSeconds, $"RageRules.Begin: returns {beginResult}");
        }

        return beginResult;
    }

    /// One look at the rage. `enemiesNear`: an enemy is within range. `newEnemy`: one came within range that was not
    /// there before. D-240: the rage never ends before its time is up. Expected outcome: +extend seconds when a new
    /// enemy comes or the time is up with an enemy near; calm with a lock of `lockSeconds` when the time is up and no
    /// enemy is near, or once `maxSeconds` have passed since the start.
    internal static RageState Advance(RageState state, float now, bool enemiesNear, bool newEnemy, float extend,
        float maxSeconds, float lockSeconds)
    {
        if (!state.Raging)
        {
            return state;
        }

        float limit = state.StartedAt + maxSeconds;
        if (now >= limit)
        {
            state.Raging = false;
            state.LockedUntil = now + lockSeconds;
            return state;
        }

        if (newEnemy)
        {
            state.EndsAt = Math.Min(state.EndsAt + extend, limit);
        }

        if (now >= state.EndsAt)
        {
            if (!enemiesNear)
            {
                // D-240 (user 2026-12-11): the time is up and no enemy is left: calm, and no new rage for lockSeconds
                state.Raging = false;
                state.LockedUntil = now + lockSeconds;
                return state;
            }

            state.EndsAt = Math.Min(now + extend, limit);
        }

        return state;
    }

    /// The movement speed factor while it rages: the tamed factor of the troll times `rageFactor`. Expected outcome:
    /// `factor` when calm.
    internal static float SpeedFactor(float factor, bool raging, float rageFactor)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.SpeedFactor", RuleLog.StatusSeconds,
                $"RageRules.SpeedFactor(factor={factor}, raging={raging}, rageFactor={rageFactor})");
        }

        float speedFactor = raging ? factor * rageFactor : factor;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.SpeedFactor:101", RuleLog.StatusSeconds,
                $"RageRules.SpeedFactor: returns {speedFactor}");
        }

        return speedFactor;
    }

    /// D-084 (TEST-036: a wild troll's centre stays 5-9 m away): reach = both body radii + the weapon.
    internal static float Reach(float myRadius, float otherRadius)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.Reach", RuleLog.StatusSeconds,
                $"RageRules.Reach(myRadius={myRadius}, otherRadius={otherRadius})");
        }

        float reachResult = myRadius + otherRadius + WeaponReach;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RageRules.Reach:108", RuleLog.StatusSeconds, $"RageRules.Reach: returns {reachResult}");
        }

        return reachResult;
    }
}
