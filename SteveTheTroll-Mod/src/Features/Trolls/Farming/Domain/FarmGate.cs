using SteveTheTroll.Core;
namespace SteveTheTroll.Features.Trolls.Farming.Domain;

/// <summary>
///     D-170: what a farming troll does first in one AI frame (the priority order of TrollFarmer.Step since D-048 ..
///     D-167).
/// </summary>
internal enum FarmAction
{
    /// The troll is dead / gone: the farmer removes itself, the game's AI runs.
    Stop,

    /// A follow order (and not on its way to unload): the farmer removes itself.
    StopFollow,

    /// A fight (target creature): the game's AI drives this frame.
    YieldToFight,

    /// A running rage / detour of the shared recovery drives first.
    RecoveryDrives,

    /// The full-backpack check is due (D-159: BEFORE the home branch).
    CheckFull,

    /// Walking home / to the depot.
    GoHome,

    /// No melee item with chop / pickaxe damage (D-149).
    NoWeapon,

    /// Search / travel / walk to the target / swing.
    Work
}

/// <summary>D-170: the facts the gate needs, read by TrollFarmer. Readonly struct, game-free.</summary>
internal struct FarmGateInput
{
    internal bool Alive { get; set; }
    internal bool IsOwner { get; set; }
    internal bool FollowOrder { get; set; }

    /// On its way to unload (home and full): a follow order does not stop it (D-149).
    internal bool Unloading { get; set; }

    internal bool Fighting { get; set; }
    internal bool RecoveryBusy { get; set; }

    /// The full check is due and the troll is not full yet.
    internal bool FullCheckDue { get; set; }

    internal bool Home { get; set; }
    internal bool HasWeapon { get; set; }


    /// The same facts with a fall-through flag cleared (RecoveryDrives / CheckFull that did not drive). Expected outcome: a copy with that flag false.
    internal FarmGateInput Without(FarmAction done)
    {
        if (RuleLog.Due("FarmGateInput.Without", 2d)) RuleLog.Every("FarmGateInput.Without", 2d, $"FarmGateInput.Without(done={done})");
        var copy = this;
        if (done == FarmAction.RecoveryDrives) copy.RecoveryBusy = false;
        if (done == FarmAction.CheckFull) copy.FullCheckDue = false;
        { var returnedAt62 = copy; if (RuleLog.Due("FarmGateInput.Without:62", 2d)) RuleLog.Every("FarmGateInput.Without:62", 2d, $"FarmGateInput.Without: returns {returnedAt62} (line 62)"); return returnedAt62; }
    }

    public override string ToString()
    {
        if (RuleLog.Due("FarmGateInput.ToString", 2d)) RuleLog.Every("FarmGateInput.ToString", 2d, $"FarmGateInput.ToString: entered (tick {System.Environment.TickCount})");
        return "alive " + Alive + ", owner " + IsOwner + ", follow " + FollowOrder + ", unloading " + Unloading +
               ", fighting " + Fighting + ", recovery " + RecoveryBusy + ", full check " + FullCheckDue
               + ", home " + Home + ", weapon " + HasWeapon;
    }
}

/// <summary>D-170: the priority order, game-free and unit-tested (FarmGateRulesTests).</summary>
internal static class FarmGateRules
{
    /// Expected outcome: the first action in priority order whose condition holds; Work when none does.
    internal static FarmAction Decide(FarmGateInput i)
    {
        if (RuleLog.Due("FarmGateRules.Decide", 2d)) RuleLog.Every("FarmGateRules.Decide", 2d, $"FarmGateRules.Decide(i={i})");
        if (!i.Alive)
        {
            { var returnedAt83 = FarmAction.Stop; if (RuleLog.Due("FarmGateRules.Decide:83", 2d)) RuleLog.Every("FarmGateRules.Decide:83", 2d, $"FarmGateRules.Decide: returns {returnedAt83} (line 83)"); return returnedAt83; }
        }

        if (i.FollowOrder && !i.Unloading)
        {
            { var returnedAt88 = FarmAction.StopFollow; if (RuleLog.Due("FarmGateRules.Decide:88", 2d)) RuleLog.Every("FarmGateRules.Decide:88", 2d, $"FarmGateRules.Decide: returns {returnedAt88} (line 88)"); return returnedAt88; }
        }

        if (i.Fighting)
        {
            { var returnedAt93 = FarmAction.YieldToFight; if (RuleLog.Due("FarmGateRules.Decide:93", 2d)) RuleLog.Every("FarmGateRules.Decide:93", 2d, $"FarmGateRules.Decide: returns {returnedAt93} (line 93)"); return returnedAt93; }
        }

        if (i.RecoveryBusy)
        {
            { var returnedAt98 = FarmAction.RecoveryDrives; if (RuleLog.Due("FarmGateRules.Decide:98", 2d)) RuleLog.Every("FarmGateRules.Decide:98", 2d, $"FarmGateRules.Decide: returns {returnedAt98} (line 98)"); return returnedAt98; }
        }

        if (i.FullCheckDue)
        {
            { var returnedAt103 = FarmAction.CheckFull; if (RuleLog.Due("FarmGateRules.Decide:103", 2d)) RuleLog.Every("FarmGateRules.Decide:103", 2d, $"FarmGateRules.Decide: returns {returnedAt103} (line 103)"); return returnedAt103; }
        }

        if (i.Home)
        {
            { var returnedAt108 = FarmAction.GoHome; if (RuleLog.Due("FarmGateRules.Decide:108", 2d)) RuleLog.Every("FarmGateRules.Decide:108", 2d, $"FarmGateRules.Decide: returns {returnedAt108} (line 108)"); return returnedAt108; }
        }

        { var returnedAt111 = i.HasWeapon ? FarmAction.Work : FarmAction.NoWeapon; if (RuleLog.Due("FarmGateRules.Decide:111", 2d)) RuleLog.Every("FarmGateRules.Decide:111", 2d, $"FarmGateRules.Decide: returns {returnedAt111} (line 111)"); return returnedAt111; }
    }

    /// RecoveryDrives and CheckFull may not drive (no manoeuvre ran / not full): the gate is asked again without them.
    internal static bool MayFallThrough(FarmAction a)
    {
        if (RuleLog.Due("FarmGateRules.MayFallThrough", 2d)) RuleLog.Every("FarmGateRules.MayFallThrough", 2d, $"FarmGateRules.MayFallThrough(a={a})");
        { var returnedAt118 = a == FarmAction.RecoveryDrives || a == FarmAction.CheckFull; if (RuleLog.Due("FarmGateRules.MayFallThrough:118", 2d)) RuleLog.Every("FarmGateRules.MayFallThrough:118", 2d, $"FarmGateRules.MayFallThrough: returns {returnedAt118} (line 118)"); return returnedAt118; }
    }
}
