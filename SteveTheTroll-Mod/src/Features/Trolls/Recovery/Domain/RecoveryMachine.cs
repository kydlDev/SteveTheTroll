// RecoveryMachine.cs - D-167: the escalation ladder of ONE complete recovery cycle (spec 1 / 2): rage against ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Recovery.Domain;

/// <summary>
///     D-167: the escalation ladder of ONE complete recovery cycle (spec 1 / 2): rage against a destructible
///     obstruction, a first detour (turn 90 degrees, walk up to 10 m), a second detour (L shape: 90 degrees one way 10
///     m, then back to the intended direction 10 m), then the cycle has failed. Game-free; the caller passes the facts
///     and executes the command. A cycle that starts after a failed one turns the other way first (spec "change the
///     detour direction on the second complete recovery cycle").
/// </summary>
internal sealed class RecoveryMachine
{
    private const int Second = 2;

    private float _stageStart;

    internal RecoveryMachine()
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"RecoveryMachine.RecoveryMachine: entered (tick {Environment.TickCount})");
        }

        BeginCycle(0);
    }

    internal RecoveryStage Stage { get; private set; }

    /// Rage was used in this cycle (once per cycle).
    internal bool Raged { get; private set; }

    /// Detours finished in this cycle (0, 1, 2).
    internal int DetoursDone { get; private set; }

    /// The detour that runs now (1 or 2; 0 = none).
    internal int DetourNumber { get; private set; }

    /// 0 = the first leg of the running detour, 1 = its second leg (detour 2 only).
    internal int Leg { get; private set; }

    /// The running detour is the head-on turn of spec 4 (always to the right, one leg).
    internal bool HeadOn { get; private set; }

    internal bool RightFirst { get; private set; }

    /// Item 5: the ledge walk was used in this cycle (once per cycle).
    internal bool LedgeUsed { get; private set; }

    /// Anything done in this cycle yet (a reset is only worth reporting then).
    internal bool Dirty => Raged || LedgeUsed || DetoursDone > 0 || Stage != RecoveryStage.Travel;

    /// The side of the leg that runs now (relative to the intended direction): the first leg of a detour goes to the
    /// first side, the second leg back the other way.
    internal Side LegSide
    {
        get
        {
            Side first = HeadOn || RightFirst ? Side.Right : Side.Left;
            return Leg == 0 ? first : StuckRules.Opposite(first);
        }
    }

    /// A manoeuvre was cut short (a fight, a new order): back to Travel, the ladder keeps what it has done. Expected
    /// outcome: Stage Travel.
    internal void Abort()
    {
        if (RuleLog.Due("RecoveryMachine.Abort", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.Abort", RuleLog.StatusSeconds,
                $"RecoveryMachine.Abort: entered (tick {Environment.TickCount})");
        }

        Stage = RecoveryStage.Travel;
        DetourNumber = 0;
        Leg = 0;
        HeadOn = false;
    }

    /// A new cycle: even failure counts turn right first, odd ones left first. Expected outcome: Stage Travel, nothing
    /// used.
    internal void BeginCycle(int failedCycles)
    {
        if (RuleLog.Due("RecoveryMachine.BeginCycle", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.BeginCycle", RuleLog.StatusSeconds,
                $"RecoveryMachine.BeginCycle(failedCycles={failedCycles})");
        }

        Stage = RecoveryStage.Travel;
        Raged = false;
        LedgeUsed = false;
        DetoursDone = 0;
        DetourNumber = 0;
        Leg = 0;
        HeadOn = false;
        RightFirst = failedCycles % Second == 0;
    }

    /// One frame. stuck = seconds without progress, sustained = seconds of continuous progress, rageable = the
    /// obstruction may be attacked, headOn = a troll faces me in my way, legDone = the running leg is over
    /// (StuckRules.LegDone / HeadOnClear). Expected outcome: the command the game side must execute (None most frames).
    internal RecoveryCmd Step(RecoveryInput frame)
    {
        if (RuleLog.Due("RecoveryMachine.Step", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.Step", RuleLog.StatusSeconds,
                $"RecoveryMachine.Step(frame={frame}, stage={Stage})");
        }

        bool running = Stage == RecoveryStage.Ledge || Stage == RecoveryStage.Rage || Stage == RecoveryStage.Leg;
        RecoveryCmd cmd = running ? StepRunning(frame) : StepTravel(frame);
        if (RuleLog.Due("RecoveryMachine.Step:115", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.Step:115", RuleLog.StatusSeconds, $"RecoveryMachine.Step: returns {cmd}");
        }

        return cmd;
    }

    /// A ledge walk, a rage or a detour leg is running: None until it is over, then its End command.
    private RecoveryCmd StepRunning(RecoveryInput frame)
    {
        if (RuleLog.Due("RecoveryMachine.StepRunning", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.StepRunning", RuleLog.StatusSeconds,
                $"RecoveryMachine.StepRunning(stage={Stage})");
        }

        RecoveryCmd cmd = RecoveryCmd.None;
        if (Stage == RecoveryStage.Ledge && frame.LedgeDone)
        {
            Stage = RecoveryStage.Travel;
            cmd = RecoveryCmd.EndLedge;
        }
        else if (Stage == RecoveryStage.Rage && frame.Now - _stageStart >= StuckRules.RageSeconds)
        {
            Stage = RecoveryStage.Travel;
            cmd = RecoveryCmd.EndRage;
        }
        else if (Stage == RecoveryStage.Leg && frame.LegDone)
        {
            cmd = EndOfLeg(frame.Now);
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("RecoveryMachine.StepRunning:147", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.StepRunning:147", RuleLog.StatusSeconds,
                $"RecoveryMachine.StepRunning: returns {cmd}");
        }

        return cmd;
    }

    /// The running leg is over: detour 2 starts its second leg, otherwise the detour ends.
    private RecoveryCmd EndOfLeg(float now)
    {
        if (RuleLog.Due("RecoveryMachine.EndOfLeg", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.EndOfLeg", RuleLog.StatusSeconds,
                $"RecoveryMachine.EndOfLeg(now={now}, detour={DetourNumber})");
        }

        RecoveryCmd cmd;
        if (DetourNumber == Second && Leg == 0)
        {
            Leg = 1;
            _stageStart = now;
            cmd = RecoveryCmd.StartLeg;
        }
        else
        {
            DetoursDone = DetourNumber;
            DetourNumber = 0;
            Leg = 0;
            HeadOn = false;
            Stage = RecoveryStage.Travel;
            cmd = RecoveryCmd.EndLeg;
        }

        if (RuleLog.Due("RecoveryMachine.EndOfLeg:180", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.EndOfLeg:180", RuleLog.StatusSeconds,
                $"RecoveryMachine.EndOfLeg: returns {cmd}");
        }

        return cmd;
    }

    /// Is the ledge walk the next step: possible, not used in this cycle, and a cliff ahead or no detour left?
    private bool LedgeNext(RecoveryInput frame)
    {
        bool time = frame.CliffAhead || DetoursDone >= Second;
        return RuleLog.Decision("RecoveryMachine.LedgeNext", frame.LedgeOk && !LedgeUsed && time);
    }

    /// Nothing is running: the troll travels, and when it is stuck it climbs the rungs - rage, ledge walk, detours.
    private RecoveryCmd StepTravel(RecoveryInput frame)
    {
        if (RuleLog.Due("RecoveryMachine.StepTravel", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.StepTravel", RuleLog.StatusSeconds,
                $"RecoveryMachine.StepTravel(frame={frame})");
        }

        RecoveryCmd cmd;
        if (frame.SustainedSeconds >= StuckRules.SustainedReset)
        {
            cmd = Dirty ? RecoveryCmd.CycleReset : RecoveryCmd.None;
        }
        else if (frame.StuckSeconds < StuckRules.StuckTrigger)
        {
            cmd = RecoveryCmd.None;
        }
        else if (frame.Rageable && !Raged)
        {
            Raged = true;
            Stage = RecoveryStage.Rage;
            _stageStart = frame.Now;
            cmd = RecoveryCmd.StartRage;
        }
        else if (LedgeNext(frame))
        {
            // Item 5: a cliff on the way is not a thing to turn around - the troll walks over it first; after both
            // detours the ledge walk is the last rung before the cycle fails
            LedgeUsed = true;
            Stage = RecoveryStage.Ledge;
            _stageStart = frame.Now;
            cmd = RecoveryCmd.StartLedge;
        }
        else if (DetoursDone >= Second)
        {
            cmd = RecoveryCmd.CycleFailed;
        }
        else
        {
            cmd = BeginDetour(frame);
        }

        return RuleLog.Decision("RecoveryMachine.StepTravel:230", cmd);
    }

    /// The next detour starts with its first leg.
    private RecoveryCmd BeginDetour(RecoveryInput frame)
    {
        if (RuleLog.Due("RecoveryMachine.BeginDetour", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.BeginDetour", RuleLog.StatusSeconds,
                $"RecoveryMachine.BeginDetour(now={frame.Now}, headOn={frame.HeadOn}, done={DetoursDone})");
        }

        DetourNumber = DetoursDone + 1;
        Leg = 0;
        HeadOn = frame.HeadOn && DetoursDone == 0;
        Stage = RecoveryStage.Leg;
        _stageStart = frame.Now;
        const RecoveryCmd cmd = RecoveryCmd.StartLeg;
        if (RuleLog.Due("RecoveryMachine.BeginDetour:253", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RecoveryMachine.BeginDetour:253", RuleLog.StatusSeconds,
                $"RecoveryMachine.BeginDetour: returns {cmd}");
        }

        return cmd;
    }
}
