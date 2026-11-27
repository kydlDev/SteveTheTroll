using SteveTheTroll.Core;
namespace SteveTheTroll.Features.Trolls.Farming.Domain;

/// <summary>D-170: what the next swing moment means.</summary>
internal enum SwingAction
{
    /// Swing (equip the weapon, StartAttack).
    Swing,

    /// Two dry swings in this try: step StepMetres forward and start the next try.
    StepForward,

    /// The last try was dry too: give the source up.
    GiveUp
}

/// <summary>
///     D-051 / D-170: the dry-swing ladder of one farm target, game-free. A try is up to SwingsPerTry swings; a swing
///     counts as dry when the source's network data revision did not
///     change since the swing before (no damage reached it); a revision change resets the ladder to try 1. Two dry swings
///     in a try -> step forward and try again; Tries tries -> give up.
///     Exactly the counters TrollFarmer had before (_try / _swingsThisTry / _dry / _lastRevision).
/// </summary>
internal sealed class SwingLadder
{
    internal const int SwingsPerTry = 2, Tries = 4;

    internal int Try { get; private set; } = 1;
    internal int SwingsThisTry { get; private set; }
    internal int Dry { get; private set; }
    internal uint LastRevision { get; private set; }

    /// The troll is ready to swing; `revision` = the source's data revision now. Expected outcome: Swing, StepForward (the next try is set up) or GiveUp.
    internal SwingAction Next(uint revision)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"SwingLadder.Next(revision={revision})");
        if (SwingsThisTry > 0)
        {
            if (revision == LastRevision)
            {
                Dry++;
            }
            else
            {
                Dry = 0;
                Try = 1;
            }
        }

        LastRevision = revision;
        if (SwingsThisTry < SwingsPerTry || Dry < SwingsPerTry)
        {
            { var returnedAt53 = SwingAction.Swing; if (RuleLog.IsOn()) RuleLog.Verbose($"SwingLadder.Next: returns {returnedAt53} (line 53)"); return returnedAt53; }
        }

        if (Try >= Tries)
        {
            { var returnedAt58 = SwingAction.GiveUp; if (RuleLog.IsOn()) RuleLog.Verbose($"SwingLadder.Next: returns {returnedAt58} (line 58)"); return returnedAt58; }
        }

        Try++;
        SwingsThisTry = 0;
        Dry = 0;
        { var returnedAt64 = SwingAction.StepForward; if (RuleLog.IsOn()) RuleLog.Verbose($"SwingLadder.Next: returns {returnedAt64} (line 64)"); return returnedAt64; }
    }

    /// The game started the attack. Expected outcome: one more swing in this try.
    internal int Swung()
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"SwingLadder.Swung: entered (tick {System.Environment.TickCount})");
        SwingsThisTry++;
        { var returnedAt72 = SwingsThisTry; if (RuleLog.IsOn()) RuleLog.Verbose($"SwingLadder.Swung: returns {returnedAt72} (line 72)"); return returnedAt72; }
    }

    /// A new target / a new search. Expected outcome: try 1, nothing swung.
    internal int Reset()
    {
        if (RuleLog.Due("SwingLadder.Reset", 2d)) RuleLog.Every("SwingLadder.Reset", 2d, $"SwingLadder.Reset: entered (tick {System.Environment.TickCount})");
        Try = 1;
        SwingsThisTry = 0;
        Dry = 0;
        LastRevision = 0u;
        { var returnedAt83 = Try; if (RuleLog.Due("SwingLadder.Reset:83", 2d)) RuleLog.Every("SwingLadder.Reset:83", 2d, $"SwingLadder.Reset: returns {returnedAt83} (line 83)"); return returnedAt83; }
    }

    public override string ToString()
    {
        if (RuleLog.Due("SwingLadder.ToString", 2d)) RuleLog.Every("SwingLadder.ToString", 2d, $"SwingLadder.ToString: entered (tick {System.Environment.TickCount})");
        { var returnedAt89 = "try " + Try + "/" + Tries + " (" + SwingsThisTry + " swing(s), " + Dry + " dry)"; if (RuleLog.Due("SwingLadder.ToString:89", 2d)) RuleLog.Every("SwingLadder.ToString:89", 2d, $"SwingLadder.ToString: returns {returnedAt89} (line 89)"); return returnedAt89; }
    }
}
