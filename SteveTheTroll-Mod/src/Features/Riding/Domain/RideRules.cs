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

/// <summary>
///     T-213 (user decisions 2026-11-06): the game-free rules of the rideable troll. The alternative interact key mounts and dismounts; E stays follow / stay.
///     Expected outcomes are in each member's comment; the numbers and enum values are what the game code and the lab read.
/// </summary>
internal static class RideRules
{
    /// What the alternative interact key does on this troll. `ridingTroll` is the troll id the player rides now (0 = none), `thisTroll` the one being looked at.
    /// Order matters: a rider never gets a prompt on another troll, even one that would otherwise be rideable. Expected outcome: Mount only for a free, living, own tamed troll
    /// with the halter in the inventory and the recipe unlocked.
    internal static MountVerdict Decide(bool unlocked, bool hasHalter, bool tamed, bool mine, bool dead, bool hasOtherRider, int ridingTroll, int thisTroll)
    {
        if (RuleLog.Due("RideRules.Decide", 2d)) RuleLog.Every("RideRules.Decide", 2d, $"RideRules.Decide(unlocked={unlocked}, hasHalter={hasHalter}, tamed={tamed}, mine={mine}, dead={dead}, hasOtherRider={hasOtherRider}, ridingTroll={ridingTroll}, thisTroll={thisTroll})");
        if (ridingTroll != 0)
        {
            { var returnedAt43 = ridingTroll == thisTroll ? MountVerdict.Dismount : MountVerdict.RidingAnother; if (RuleLog.Due("RideRules.Decide:43", 2d)) RuleLog.Every("RideRules.Decide:43", 2d, $"RideRules.Decide: returns {returnedAt43} (line 43)"); return returnedAt43; }
        }

        if (!tamed || !mine || dead)
        {
            { var returnedAt48 = MountVerdict.NotRideable; if (RuleLog.Due("RideRules.Decide:48", 2d)) RuleLog.Every("RideRules.Decide:48", 2d, $"RideRules.Decide: returns {returnedAt48} (line 48)"); return returnedAt48; }
        }

        if (hasOtherRider)
        {
            { var returnedAt53 = MountVerdict.Occupied; if (RuleLog.Due("RideRules.Decide:53", 2d)) RuleLog.Every("RideRules.Decide:53", 2d, $"RideRules.Decide: returns {returnedAt53} (line 53)"); return returnedAt53; }
        }

        if (!unlocked)
        {
            { var returnedAt58 = MountVerdict.Locked; if (RuleLog.Due("RideRules.Decide:58", 2d)) RuleLog.Every("RideRules.Decide:58", 2d, $"RideRules.Decide: returns {returnedAt58} (line 58)"); return returnedAt58; }
        }

        { var returnedAt61 = hasHalter ? MountVerdict.Mount : MountVerdict.NoHalter; if (RuleLog.Due("RideRules.Decide:61", 2d)) RuleLog.Every("RideRules.Decide:61", 2d, $"RideRules.Decide: returns {returnedAt61} (line 61)"); return returnedAt61; }
    }

    /// The hover prompt is shown only when the key would do something. Expected outcome: true for Mount and Dismount.
    internal static bool PromptVisible(MountVerdict v) => v == MountVerdict.Mount || v == MountVerdict.Dismount;

    /// Full backpack while ridden = the collecting list pauses until the backpack is empty again (no unload trip is possible). Expected outcome: true = do not look for sources.
    internal static bool CollectingPaused(bool ridden, bool backpackFull) => ridden && backpackFull;

    /// Farm, guard and hub work are stopped on a ridden troll; the owner's other trolls still guard the rider. Expected outcome: true = the troll takes orders only from its rider.
    internal static bool OrdersSuspended(bool ridden) => ridden;

    /// The Mouse-4 troll order: a ridden troll ignores it, every other troll near the player follows it. Expected outcome: true = this troll follows the order.
    internal static bool FollowsOrderKey(bool ridden) => !ridden;

    /// A second tamed troll guards the rider (and the ridden troll) when either is attacked. Expected outcome: true = this troll engages the attacker.
    internal static bool GuardsTheRider(bool thisTrollRidden, bool riderOrMountAttacked, float distanceToRider, float guardRange)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"RideRules.GuardsTheRider(thisTrollRidden={thisTrollRidden}, riderOrMountAttacked={riderOrMountAttacked}, distanceToRider={distanceToRider}, guardRange={guardRange})");
        { var returnedAt80 = !thisTrollRidden && riderOrMountAttacked && distanceToRider <= guardRange; if (RuleLog.IsOn()) RuleLog.Verbose($"RideRules.GuardsTheRider: returns {returnedAt80} (line 80)"); return returnedAt80; }
    }

    /// Damage while ridden: a hit that reaches the player hurts the player (normally), a hit that only reaches the troll hurts only the troll. The player is never knocked off.
    /// Expected outcome: the damage goes to the one hit, nobody else.
    internal static bool DamageHitsPlayer(bool hitReachedPlayer) => hitReachedPlayer;

    /// Why a ride ended. Expected outcome: the halter + seat return to the inventory, except after death (tombstone) and the troll is free again.
    internal static EndOutcome End(EndReason reason) => reason == EndReason.PlayerDied ? EndOutcome.ItemToTombstone : EndOutcome.ItemToInventory;

    /// T-213 relog recovery (user 2026-11-06: "on relog the halter+seat item returns to the player's inventory and the troll is sent to its hub
    /// (normal behaviour)"; the item is never taken while riding, so only the troll needs it). After a login with a mount file of THIS player:
    /// nothing stored -> None; the troll's zone not loaded yet -> WaitForTroll; the troll's rider marker names ANOTHER player (it was ridden
    /// since) -> LeaveToOtherRider (only the file is emptied); otherwise -> ReleaseTroll (our marker cleared, follow order dropped, the troll
    /// goes back to its own work at its hub). Expected outcome: the step to take now.
    internal static LoginRecovery OnLogin(bool fileNamesTroll, bool trollLoaded, long riderOnTroll, long me)
    {
        if (RuleLog.Due("RideRules.OnLogin", 2d)) RuleLog.Every("RideRules.OnLogin", 2d, $"RideRules.OnLogin(fileNamesTroll={fileNamesTroll}, trollLoaded={trollLoaded}, riderOnTroll={riderOnTroll}, me={me})");
        if (!fileNamesTroll)
        {
            { var returnedAt100 = LoginRecovery.None; if (RuleLog.Due("RideRules.OnLogin:100", 2d)) RuleLog.Every("RideRules.OnLogin:100", 2d, $"RideRules.OnLogin: returns {returnedAt100} (line 100)"); return returnedAt100; }
        }

        if (!trollLoaded)
        {
            { var returnedAt105 = LoginRecovery.WaitForTroll; if (RuleLog.Due("RideRules.OnLogin:105", 2d)) RuleLog.Every("RideRules.OnLogin:105", 2d, $"RideRules.OnLogin: returns {returnedAt105} (line 105)"); return returnedAt105; }
        }

        { var returnedAt108 = riderOnTroll != 0L && riderOnTroll != me ? LoginRecovery.LeaveToOtherRider : LoginRecovery.ReleaseTroll; if (RuleLog.Due("RideRules.OnLogin:108", 2d)) RuleLog.Every("RideRules.OnLogin:108", 2d, $"RideRules.OnLogin: returns {returnedAt108} (line 108)"); return returnedAt108; }
    }

    /// The same with a ride already running: a new ride started before the stored troll was loaded -> YieldToNewRide (bug fixed 2026-11-17, lab run
    /// 20261117-152354: the recovery then emptied the mount file the NEW ride had just written, so a relog during that ride freed nothing).
    /// Expected outcome: the step to take now.
    internal static LoginRecovery OnLogin(bool fileNamesTroll, bool newRide, bool trollLoaded, long riderOnTroll, long me)
    {
        if (RuleLog.Due("RideRules.OnLogin", 2d)) RuleLog.Every("RideRules.OnLogin", 2d, $"RideRules.OnLogin(fileNamesTroll={fileNamesTroll}, newRide={newRide}, trollLoaded={trollLoaded}, riderOnTroll={riderOnTroll}, me={me})");
        { var returnedAt117 = fileNamesTroll && newRide ? LoginRecovery.YieldToNewRide : OnLogin(fileNamesTroll, trollLoaded, riderOnTroll, me); if (RuleLog.Due("RideRules.OnLogin:117", 2d)) RuleLog.Every("RideRules.OnLogin:117", 2d, $"RideRules.OnLogin: returns {returnedAt117} (line 117)"); return returnedAt117; }
    }

    /// Whether the step empties the mount file. Expected outcome: true once the stored ride is settled (freed, ridden by another player, nothing stored);
    /// false while waiting, and false for a new ride - that file is the new ride's own.
    internal static bool EmptiesMountFile(LoginRecovery step) => step != LoginRecovery.WaitForTroll && step != LoginRecovery.YieldToNewRide;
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
