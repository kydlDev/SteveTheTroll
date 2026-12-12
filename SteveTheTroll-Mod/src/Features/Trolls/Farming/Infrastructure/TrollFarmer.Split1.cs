using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Application;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Farming.Execution;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

// Size split of TrollFarmer (PROJECT_RULES 7): the members of TrollFarmer.cs that did not fit the 500-line limit, unchanged.
internal sealed partial class TrollFarmer
{

    // D-170: decide, then perform; RecoveryDrives / CheckFull that did not drive fall through to the next priority
    // (as the old code did).
    private bool RunPasses(FarmGateInput input)
    {
        bool result = GoingHome;
        bool finished = false;
        for (int pass = 0; pass < 3 && !finished; pass++)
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
                    input = input.Without(decision.Value); // Full() that found the backpack not full changed nothing else
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.RunPasses:508", 2d))
        {
            ModLog.Every("TrollFarmer.RunPasses:508", 2d, $"TrollFarmer.RunPasses: returns {result} (line 508) - inputs (input={input})");
        }

        return result;
    }


    private void LogRefused(OperationResponse<FarmAction> decision)
    {
        if (ModLog.IsDue("TrollFarmer.step." + GetInstanceID(), 5d))
        {
            ModLog.Decision("TrollFarmer.step", "game AI runs",
                TrollTaming.Tag(this) + ": farming " + decision.Status + ", " + decision.Reason);
            ModLog.Every("TrollFarmer.step." + GetInstanceID(), 5d, "step refused: " + decision.Status);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.LogRefused:0", 2d))
        {
            ModLog.Every("TrollFarmer.LogRefused:0", 2d, $"TrollFarmer.LogRefused: done - status {decision.Status}");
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
        {
            bool onStop = _me != null && !_me.IsDead();
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStop:543", 2d))
            {
                ModLog.Every("TrollFarmer.OnStop:543", 2d, $"TrollFarmer.OnStop: returns {onStop} (line 543)");
            }

            return onStop;
        }
    }


    private bool OnStopFollow()
    {
        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " got a follow order - stops farming");
        Destroy(this);
        {
            bool onStopFollow = _ai.GetFollowTarget() == null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnStopFollow:559", 2d))
            {
                ModLog.Every("TrollFarmer.OnStopFollow:389", 2d,
                    $"TrollFarmer.OnStopFollow: returns {onStopFollow} (line 559)");
            }

            return onStopFollow;
        }
    }


    private bool OnYieldToFight()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnYieldToFight: entered (tick {Environment.TickCount})");
        }

        {
            bool onYieldToFight = _ai.GetTargetCreature() == null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnYieldToFight:578", 2d))
            {
                ModLog.Every("TrollFarmer.OnYieldToFight:395", 2d,
                    $"TrollFarmer.OnYieldToFight: returns {onYieldToFight} (line 578)");
            }

            return onYieldToFight;
        }
    } // fighting (D-042 defend): the game's AI drives

    private bool OnRecovery()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnRecovery: entered (tick {Environment.TickCount})");
        }

        TrollRecovery rec = GetComponent<TrollRecovery>();
        {
            bool onRecovery = rec != null && rec.Continue(_dt);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnRecovery:598", 2d))
            {
                ModLog.Every("TrollFarmer.OnRecovery:402", 2d,
                    $"TrollFarmer.OnRecovery: returns {onRecovery} (line 598)");
            }

            return onRecovery;
        }
    } // D-167: a running rage / detour of the shared recovery drives first

    private bool OnGoHome()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollFarmer.OnGoHome: entered (tick {Environment.TickCount})");
        }

        {
            bool goHome = _trip.GoHome(_ai, _dt);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.OnGoHome:617", 2d))
            {
                ModLog.Every("TrollFarmer.OnGoHome:408", 2d,
                    $"TrollFarmer.OnGoHome: returns {goHome} (line 617)");
            }

            return goHome;
        }
    }
}
