using SteveTheTroll.Core;
namespace SteveTheTroll.Features.Trolls.Farming.Domain;

/// <summary>D-170: how the troll gets to its target this frame.</summary>
internal enum ApproachAction
{
    /// A step forward after a dry try is still running (D-051).
    Stepping,

    /// Walk towards the target (recovery, friendly-troll detour and the walk itself).
    Walk,

    /// Close enough: stop, face, swing.
    AtTarget
}

/// <summary>
///     D-170: the approach decision of TrollFarmer (D-051 step forward, D-062 "right at it and not getting closer for 0.5
///     s -> swing from here", D-063: further away the
///     troll does not swing at whatever blocks it). Game-free.
/// </summary>
internal static class ApproachRules
{
    /// Right at it = within reach + this (m).
    internal const float AtItSlack = 1f;

    /// Not getting closer this long while right at it = swing from here (s).
    internal const float CloseWaitSeconds = 0.5f;

    /// A distance must beat the best one by this much to count as getting closer (m).
    internal const float CloserBy = 0.2f;

    /// Expected outcome: Stepping while a step runs; Walk while out of reach (unless right at it and stuck longer than CloseWaitSeconds); else AtTarget.
    internal static ApproachAction Decide(bool stepping, float distance, float reach, float stuckSeconds)
    {
        if (RuleLog.Due("ApproachRules.Decide", 2d)) RuleLog.Every("ApproachRules.Decide", 2d, $"ApproachRules.Decide(stepping={stepping}, distance={distance}, reach={reach}, stuckSeconds={stuckSeconds})");
        if (stepping)
        {
            { var returnedAt39 = ApproachAction.Stepping; if (RuleLog.Due("ApproachRules.Decide:39", 2d)) RuleLog.Every("ApproachRules.Decide:39", 2d, $"ApproachRules.Decide: returns {returnedAt39} (line 39)"); return returnedAt39; }
        }

        if (distance <= reach)
        {
            { var returnedAt44 = ApproachAction.AtTarget; if (RuleLog.Due("ApproachRules.Decide:44", 2d)) RuleLog.Every("ApproachRules.Decide:44", 2d, $"ApproachRules.Decide: returns {returnedAt44} (line 44)"); return returnedAt44; }
        }

        bool atIt = distance <= reach + AtItSlack;
        { var returnedAt48 = !atIt || stuckSeconds <= CloseWaitSeconds ? ApproachAction.Walk : ApproachAction.AtTarget; if (RuleLog.Due("ApproachRules.Decide:48", 2d)) RuleLog.Every("ApproachRules.Decide:48", 2d, $"ApproachRules.Decide: returns {returnedAt48} (line 48)"); return returnedAt48; }
    }
}

/// <summary>
///     D-170: the "getting closer?" timer of the approach (the old _lastDist / _stuckSeconds of TrollFarmer).
///     Game-free.
/// </summary>
internal sealed class ApproachMeter
{
    internal float LastDistance { get; private set; } = float.MaxValue;
    internal float StuckSeconds { get; private set; }

    /// One frame out of reach. Expected outcome: StuckSeconds 0 after a gain of more than CloserBy, else grown by dt.
    internal float Update(float distance, float dt)
    {
        if (RuleLog.Due("ApproachMeter.Update", 2d)) RuleLog.Every("ApproachMeter.Update", 2d, $"ApproachMeter.Update(distance={distance}, dt={dt})");
        if (distance < LastDistance - ApproachRules.CloserBy)
        {
            LastDistance = distance;
            StuckSeconds = 0f;
        }
        else
        {
            StuckSeconds += dt;
        }

        { var returnedAt75 = StuckSeconds; if (RuleLog.Due("ApproachMeter.Update:75", 2d)) RuleLog.Every("ApproachMeter.Update:75", 2d, $"ApproachMeter.Update: returns {returnedAt75} (line 75)"); return returnedAt75; }
    }

    /// At the target / a new target. Expected outcome: StuckSeconds 0, no best distance.
    internal float Reset()
    {
        if (RuleLog.Due("ApproachMeter.Reset", 2d)) RuleLog.Every("ApproachMeter.Reset", 2d, $"ApproachMeter.Reset: entered (tick {System.Environment.TickCount})");
        StuckSeconds = 0f;
        LastDistance = float.MaxValue;
        { var returnedAt84 = StuckSeconds; if (RuleLog.Due("ApproachMeter.Reset:84", 2d)) RuleLog.Every("ApproachMeter.Reset:84", 2d, $"ApproachMeter.Reset: returns {returnedAt84} (line 84)"); return returnedAt84; }
    }
}
