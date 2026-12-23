// TrollFarmer.Split1.cs - Size split of TrollFarmer (PROJECT_RULES 7): the members of TrollFarmer.cs that did ...

using System;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

// Size split of TrollFarmer (PROJECT_RULES 7): the members of TrollFarmer.cs that did not fit the 500-line limit,
// unchanged.
internal sealed partial class TrollFarmer
{
    private const int MostPasses = 3;

    // D-170: decide, then perform; RecoveryDrives / CheckFull that did not drive fall through to the next priority (as
    // the old code did).
    private bool RunPasses(FarmGateInput input)
    {
        bool result = GoingHome;
        bool finished = false;
        for (int pass = 0; pass < MostPasses && !finished; pass++)
        {
            OperationResponse<FarmAction> decision = _pipeline.Evaluate(input);
            if (!decision.IsSuccess)
            {
                LogRefused(decision);
                result = decision.IsSuccess;
                finished = true;
            }
            else
            {
                OperationResponse<bool> done = _executor.Execute(decision.Value);
                if (done.Status == ResponseStatus.Rejected)
                {
                    result = done.IsSuccess;
                    finished = true;
                }
                else if (done.Value || !FarmGateRules.MayFallThrough(decision.Value))
                {
                    result = done.Value;
                    finished = true;
                }
                else
                {
                    input = input.Without(decision
                        .Value); // Full() that found the backpack not full changed nothing else
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.RunPasses:508", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.RunPasses:508", RuleLog.StatusSeconds,
                $"TrollFarmer.RunPasses: returns {result} - inputs (input={input})");
        }

        return result;
    }


    private void LogRefused(OperationResponse<FarmAction> decision)
    {
        if (ModLog.IsDue("TrollFarmer.step." + GetInstanceID(), StatusPause))
        {
            ModLog.Decision("TrollFarmer.step", "game AI runs",
                TrollTaming.Tag(this) + ": farming " + decision.Status + ", " + decision.Reason);

            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollFarmer.step." + GetInstanceID(), StatusPause, "step refused: " + decision.Status);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.LogRefused:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.LogRefused:0", RuleLog.StatusSeconds, $"TrollFarmer.LogRefused: done - status {decision.Status}");
        }
    }


    // ---- the gate's actions (D-170: bound once in Awake) ----

    private bool OnStop()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnStop: entered (tick {Environment.TickCount})");
        }

        Destroy(this);
        bool onStop = _me != null && !_me.IsDead();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStop:543", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.OnStop:543", RuleLog.StatusSeconds, $"TrollFarmer.OnStop: returns {onStop}");
        }

        return onStop;
    }


    private bool OnStopFollow()
    {
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " got a follow order - stops farming");
        Destroy(this);
        bool onStopFollow = _ai.GetFollowTarget() == null;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStopFollow:559", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.OnStopFollow:389", RuleLog.StatusSeconds,
                $"TrollFarmer.OnStopFollow: returns {onStopFollow}");
        }

        return onStopFollow;
    }


    private bool OnYieldToFight()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnYieldToFight: entered (tick {Environment.TickCount})");
        }

        bool onYieldToFight = _ai.GetTargetCreature() == null;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnYieldToFight:578", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.OnYieldToFight:395", RuleLog.StatusSeconds,
                $"TrollFarmer.OnYieldToFight: returns {onYieldToFight}");
        }

        return onYieldToFight;
    } // fighting (D-042 defend): the game's AI drives

    private bool OnRecovery()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnRecovery: entered (tick {Environment.TickCount})");
        }

        TrollRecovery rec = GetComponent<TrollRecovery>();
        bool onRecovery = rec != null && rec.Continue(_dt);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnRecovery:598", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.OnRecovery:402", RuleLog.StatusSeconds,
                $"TrollFarmer.OnRecovery: returns {onRecovery}");
        }

        return onRecovery;
    } // D-167: a running rage / detour of the shared recovery drives first

    private bool OnGoHome()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnGoHome: entered (tick {Environment.TickCount})");
        }

        bool goHome = _trip.GoHome(_ai, _dt);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnGoHome:617", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollFarmer.OnGoHome:408", RuleLog.StatusSeconds,
                $"TrollFarmer.OnGoHome: returns {goHome}");
        }

        return goHome;
    }
}
