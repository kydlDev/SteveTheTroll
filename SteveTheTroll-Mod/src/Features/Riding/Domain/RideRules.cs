using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Riding.Domain;

/// <summary>What pressing the alternative interact key on a troll does (T-213, user decisions 2026-11-06).</summary>
public enum MountVerdict
{
    /// Mount: the halter + seat go on the troll, the player sits.
    Mount,

    /// The player already rides THIS troll: the same key dismounts.
    Dismount,

    /// Nothing happens and no prompt is shown: the player carries no halter + seat.
    NoHalter,

    /// No prompt: the recipe is not unlocked yet (the item is not there from the start).
    Locked,

    /// No prompt: not a tamed troll, not this player's troll, or dead.
    NotRideable,

    /// No prompt: another rider already sits on this troll (one rider per troll).
    Occupied,

    /// No prompt: the player rides ANOTHER troll (the mount prompt is not shown on any other troll while mounted).
    RidingAnother
}

/// <summary>What the troll looks like to the mount rules: tamed, the player's own, dead, another rider on it.</summary>
internal readonly struct TrollRideState
{
    internal TrollRideState(bool tamed, bool mine, bool dead, bool hasOtherRider)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TrollRideState.TrollRideState(tamed={tamed}, mine={mine}, dead={dead}, " +
                $"hasOtherRider={hasOtherRider})");
        }

        Tamed = tamed;
        Mine = mine;
        Dead = dead;
        HasOtherRider = hasOtherRider;
    }

    internal bool Tamed { get; }
    internal bool Mine { get; }
    internal bool Dead { get; }
    internal bool HasOtherRider { get; }
}

/// <summary>
///     T-213 (user decisions 2026-11-06): the game-free rules of the rideable troll. The alternative interact key
///     mounts and dismounts; E stays follow / stay. Expected outcomes are in each member's comment; the numbers and
///     enum values are what the game code and the lab read.
/// </summary>
internal static class RideRules
{
    /// What the alternative interact key does on this troll. `ridingTroll` is the troll id the player rides now (0 =
    /// none), `thisTroll` the one being looked at. Order matters: a rider never gets a prompt on another troll, even
    /// one that would otherwise be rideable. Expected outcome: Mount only for a free, living, own tamed troll with the
    /// halter in the inventory and the recipe unlocked.
    internal static MountVerdict Decide(bool unlocked, bool hasHalter, TrollRideState troll, int ridingTroll,
        int thisTroll)
    {
        bool tamed = troll.Tamed;
        bool mine = troll.Mine;
        bool dead = troll.Dead;
        bool hasOtherRider = troll.HasOtherRider;
        if (RuleLog.Due("RideRules.Decide", 2d))
        {
            RuleLog.Every("RideRules.Decide", 2d,
                $"RideRules.Decide(unlocked={unlocked}, hasHalter={hasHalter}, tamed={tamed}, mine={mine}, " +
                $"dead={dead}, hasOtherRider={hasOtherRider}, ridingTroll={ridingTroll}, thisTroll={thisTroll})");
        }

        if (ridingTroll != 0)
        {
            {
                MountVerdict result =
                    ridingTroll == thisTroll ? MountVerdict.Dismount : MountVerdict.RidingAnother;
                if (RuleLog.Due("RideRules.Decide:43", 2d))
                {
                    RuleLog.Every("RideRules.Decide:88", 2d, $"RideRules.Decide: returns {result} (line 88)");
                }

                return result;
            }
        }

        if (!tamed || !mine || dead)
        {
            {
                MountVerdict notRideable = MountVerdict.NotRideable;
                if (RuleLog.Due("RideRules.Decide:48", 2d))
                {
                    RuleLog.Every("RideRules.Decide:101", 2d, $"RideRules.Decide: returns {notRideable} (line 101)");
                }

                return notRideable;
            }
        }

        if (hasOtherRider)
        {
            {
                MountVerdict occupied = MountVerdict.Occupied;
                if (RuleLog.Due("RideRules.Decide:53", 2d))
                {
                    RuleLog.Every("RideRules.Decide:114", 2d, $"RideRules.Decide: returns {occupied} (line 114)");
                }

                return occupied;
            }
        }

        if (!unlocked)
        {
            {
                MountVerdict locked = MountVerdict.Locked;
                if (RuleLog.Due("RideRules.Decide:58", 2d))
                {
                    RuleLog.Every("RideRules.Decide:127", 2d, $"RideRules.Decide: returns {locked} (line 127)");
                }

                return locked;
            }
        }

        {
            MountVerdict resultResult = hasHalter ? MountVerdict.Mount : MountVerdict.NoHalter;
            if (RuleLog.Due("RideRules.Decide:61", 2d))
            {
                RuleLog.Every("RideRules.Decide:138", 2d, $"RideRules.Decide: returns {resultResult} (line 138)");
            }

            return resultResult;
        }
    }

    /// The hover prompt is shown only when the key would do something. Expected outcome: true for Mount and Dismount.
    internal static bool PromptVisible(MountVerdict v)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RideRules.PromptVisible", 2d, $"RideRules.PromptVisible(v={v})");
        }

        {
            bool promptVisible = v == MountVerdict.Mount || v == MountVerdict.Dismount;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("RideRules.PromptVisible:149", 2d,
                    $"RideRules.PromptVisible: returns {promptVisible} (line 158)");
            }

            return promptVisible;
        }
    }

    /// Full backpack while ridden = the collecting list pauses until the backpack is empty again (no unload trip is
    /// possible). Expected outcome: true = do not look for sources.
    internal static bool CollectingPaused(bool ridden, bool backpackFull)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RideRules.CollectingPaused(ridden={ridden}, backpackFull={backpackFull})");
        }

        {
            bool collectingPaused = ridden && backpackFull;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"RideRules.CollectingPaused: returns {collectingPaused} (line 178)");
            }

            return collectingPaused;
        }
    }

    /// Farm, guard and hub work are stopped on a ridden troll; the owner's other trolls still guard the rider. Expected
    /// outcome: true = the troll takes orders only from its rider.
    internal static bool OrdersSuspended(bool ridden)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RideRules.OrdersSuspended(ridden={ridden})");
        }

        {
            bool ordersSuspended = ridden;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"RideRules.OrdersSuspended: returns {ordersSuspended} (line 198)");
            }

            return ordersSuspended;
        }
    }

    /// The Mouse-4 troll order: a ridden troll ignores it, every other troll near the player follows it. Expected
    /// outcome: true = this troll follows the order.
    internal static bool FollowsOrderKey(bool ridden)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RideRules.FollowsOrderKey(ridden={ridden})");
        }

        {
            bool followsOrderKey = !ridden;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"RideRules.FollowsOrderKey: returns {followsOrderKey} (line 218)");
            }

            return followsOrderKey;
        }
    }

    /// A second tamed troll guards the rider (and the ridden troll) when either is attacked. Expected outcome: true =
    /// this troll engages the attacker.
    internal static bool GuardsTheRider(bool thisTrollRidden, bool riderOrMountAttacked, float distanceToRider,
        float guardRange)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"RideRules.GuardsTheRider(thisTrollRidden={thisTrollRidden}, " +
                $"riderOrMountAttacked={riderOrMountAttacked}, distanceToRider={distanceToRider}, " +
                $"guardRange={guardRange})");
        }

        {
            bool result = !thisTrollRidden && riderOrMountAttacked && distanceToRider <= guardRange;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"RideRules.GuardsTheRider: returns {result} (line 242)");
            }

            return result;
        }
    }

    /// Damage while ridden: a hit that reaches the player hurts the player (normally), a hit that only reaches the
    /// troll hurts only the troll. The player is never knocked off. Expected outcome: the damage goes to the one hit,
    /// nobody else.
    internal static bool DamageHitsPlayer(bool hitReachedPlayer)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RideRules.DamageHitsPlayer(hitReachedPlayer={hitReachedPlayer})");
        }

        {
            bool damageHitsPlayer = hitReachedPlayer;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"RideRules.DamageHitsPlayer: returns {damageHitsPlayer} (line 263)");
            }

            return damageHitsPlayer;
        }
    }

    /// Why a ride ended. Expected outcome: the halter + seat return to the inventory, except after death (tombstone)
    /// and the troll is free again.
    internal static EndOutcome End(EndReason reason)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RideRules.End", 2d, $"RideRules.End(reason={reason})");
        }

        {
            EndOutcome end = reason == EndReason.PlayerDied ? EndOutcome.ItemToTombstone : EndOutcome.ItemToInventory;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("RideRules.End:283", 2d, $"RideRules.End: returns {end} (line 283)");
            }

            return end;
        }
    }

    /// T-213 relog recovery (user 2026-11-06: "on relog the halter+seat item returns to the player's inventory and the
    /// troll is sent to its hub (normal behaviour)"; the item is never taken while riding, so only the troll needs it).
    /// After a login with a mount file of THIS player: nothing stored -> None; the troll's zone not loaded yet ->
    /// WaitForTroll; the troll's rider marker names ANOTHER player (it was ridden since) -> LeaveToOtherRider (only the
    /// file is emptied); otherwise -> ReleaseTroll (our marker cleared, follow order dropped, the troll goes back to
    /// its own work at its hub). Expected outcome: the step to take now.
    internal static LoginRecovery OnLogin(bool fileNamesTroll, bool trollLoaded, long riderOnTroll, long me)
    {
        if (RuleLog.Due("RideRules.OnLogin", 2d))
        {
            RuleLog.Every("RideRules.OnLogin", 2d,
                $"RideRules.OnLogin(fileNamesTroll={fileNamesTroll}, trollLoaded={trollLoaded}, " +
                $"riderOnTroll={riderOnTroll}, me={me})");
        }

        if (!fileNamesTroll)
        {
            {
                LoginRecovery onLogin = LoginRecovery.None;
                if (RuleLog.Due("RideRules.OnLogin:100", 2d))
                {
                    RuleLog.Every("RideRules.OnLogin:130", 2d,
                        $"RideRules.OnLogin: returns {onLogin} (line 312)");
                }

                return onLogin;
            }
        }

        if (!trollLoaded)
        {
            {
                LoginRecovery waitForTroll = LoginRecovery.WaitForTroll;
                if (RuleLog.Due("RideRules.OnLogin:105", 2d))
                {
                    RuleLog.Every("RideRules.OnLogin:135", 2d,
                        $"RideRules.OnLogin: returns {waitForTroll} (line 326)");
                }

                return waitForTroll;
            }
        }

        {
            LoginRecovery onLoginResult = riderOnTroll != 0L && riderOnTroll != me
                ? LoginRecovery.LeaveToOtherRider
                : LoginRecovery.ReleaseTroll;
            if (RuleLog.Due("RideRules.OnLogin:108", 2d))
            {
                RuleLog.Every("RideRules.OnLogin:339", 2d, $"RideRules.OnLogin: returns {onLoginResult} (line 339)");
            }

            return onLoginResult;
        }
    }

    /// The same with a ride already running: a new ride started before the stored troll was loaded -> YieldToNewRide
    /// (bug fixed 2026-11-17, lab run 20261117-152354: the recovery then emptied the mount file the NEW ride had just
    /// written, so a relog during that ride freed nothing). Expected outcome: the step to take now.
    internal static LoginRecovery OnLogin(bool fileNamesTroll, bool newRide, bool trollLoaded, long riderOnTroll,
        long me)
    {
        if (RuleLog.Due("RideRules.OnLogin", 2d))
        {
            RuleLog.Every("RideRules.OnLogin", 2d,
                $"RideRules.OnLogin(fileNamesTroll={fileNamesTroll}, newRide={newRide}, trollLoaded={trollLoaded}, " +
                $"riderOnTroll={riderOnTroll}, me={me})");
        }

        {
            LoginRecovery result = fileNamesTroll && newRide
                ? LoginRecovery.YieldToNewRide
                : OnLogin(fileNamesTroll, trollLoaded, riderOnTroll, me);
            if (RuleLog.Due("RideRules.OnLogin:117", 2d))
            {
                RuleLog.Every("RideRules.OnLogin:365", 2d, $"RideRules.OnLogin: returns {result} (line 365)");
            }

            return result;
        }
    }

    /// Whether the step empties the mount file. Expected outcome: true once the stored ride is settled (freed, ridden
    /// by
    /// another player, nothing stored);
    /// false while waiting, and false for a new ride - that file is the new ride's own.
    internal static bool EmptiesMountFile(LoginRecovery step)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("RideRules.EmptiesMountFile", 2d, $"RideRules.EmptiesMountFile(step={step})");
        }

        {
            bool emptiesMountFile = step != LoginRecovery.WaitForTroll && step != LoginRecovery.YieldToNewRide;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("RideRules.EmptiesMountFile:306", 2d,
                    $"RideRules.EmptiesMountFile: returns {emptiesMountFile} (line 388)");
            }

            return emptiesMountFile;
        }
    }
}

public enum EndReason
{
    PlayerDismounted,
    PlayerDied,
    TrollDied,
    Teleported,
    LoggedOut
}

public enum EndOutcome
{
    ItemToInventory,
    ItemToTombstone
}

public enum LoginRecovery
{
    None,
    WaitForTroll,
    ReleaseTroll,
    LeaveToOtherRider,
    YieldToNewRide
}
