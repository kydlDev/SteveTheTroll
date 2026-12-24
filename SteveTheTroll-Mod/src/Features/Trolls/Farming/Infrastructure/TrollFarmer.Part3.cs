// TrollFarmer.Part3.cs - Troll Farmer

using System;
using System.Globalization;
using KydlCore.Common;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// 2026-11-05 (final gate run 3, unarmed-farm: the troll was ORDERED to break a planted tree, then no farming step ran
/// for 30 s - no travel line, no recovery set-up - and nothing said why): a watchdog outside the AI step. A farmer with
/// a target whose Step (MonsterAI.UpdateAI prefix) has not run for StallSeconds logs everything that can stop that
/// step, at most once per LogSeconds. Diagnostics only - it changes nothing.
internal sealed partial class TrollFarmer
{
    private const double StatusPause = 5d;

    private const float StepStallSeconds = 5f;
    private const float StepStallLogSeconds = 10f;
    private float _lastStep = -1f;
    private float _nextStepStallLog;
    private bool _stallLogged;

    private string _statusKey; // performance: built once (it was concatenated every frame for every farming troll)

    private void Update()
    {
        _statusKey ??= "TrollFarmer.status." + GetInstanceID();
        if (RuleLog.IsOn() && Target != null && ModLog.IsDue(_statusKey, StatusPause))
        {
            ModLog.Every(_statusKey, StatusPause, "TrollFarmer: " + TrollTaming.Tag(this) + " target " + Target.name +
                                                  ", last farming step " + (_lastStep < 0f
                                                      ? "never"
                                                      : (Time.time - _lastStep).ToString("F1",
                                                            CultureInfo.InvariantCulture)
                                                        + " s ago") +
                                                  ", position " + transform.position.ToString("F0",
                                                      CultureInfo.InvariantCulture));
        }

        bool stalled = Stalled();
        if (stalled)
        {
            ReportStall();
        }

        if (RuleLog.Due("TrollFarmer.Update:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.Update:0", RuleLog.StatusSeconds,
                $"TrollFarmer.Update: stalled {stalled} (tick {Environment.TickCount})");
        }
    }

    // The farming step has not run for a while (user 2026-11-05: debug log only; a pause the troll is meant to make - a
    // fight, rage, the walk back to the hub - is not a stall).
    private bool Stalled()
    {
        bool working = Target != null && _lastStep >= 0f;
        bool late = Time.time - _lastStep >= StepStallSeconds && Time.time >= _nextStepStallLog;
        bool elsewhere = GetComponent<TrollChase>() != null || GetComponent<TrollRage>() != null ||
                         GetComponent<TrollReturn>() != null;
        bool stalled = working && late && !elsewhere;
        if (RuleLog.Due("TrollFarmer.Stalled:63", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.Stalled:63", RuleLog.StatusSeconds, $"TrollFarmer.Stalled: returns {stalled}");
        }

        return stalled;
    }

    private string BodyState()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        Character me = GetComponent<Character>();
        string state = me == null || body == null
            ? ", no body"
            : $", kinematic {body.isKinematic}, dead {me.IsDead()}, in attack {me.InAttack()}";
        return RuleLog.Decision("TrollFarmer.BodyState", state);
    }

    // Dumps the flight recorder and logs what the troll's AI and body look like while its farming step is stalled.
    private void ReportStall()
    {
        _nextStepStallLog = Time.time + StepStallLogSeconds;
        _stallLogged = true;
        FlightRecorder.Dump("TrollFarmer: " + TrollTaming.Tag(this) + " has target " + Target.name +
                            " but its farming step has not run for " +
                            (Time.time - _lastStep).ToString("F1", CultureInfo.InvariantCulture) + " s (limit "
                            + StepStallSeconds.ToString("F0", CultureInfo.InvariantCulture) +
                            " s)");
        MonsterAI ai = GetComponent<MonsterAI>();
        ZNetView view = GetComponent<ZNetView>();
        string aiState = "none";
        if (ai != null)
        {
            string followName = ai.GetFollowTarget() != null ? ai.GetFollowTarget().name : "none";
            string targetName = ai.GetTargetCreature() != null ? ai.GetTargetCreature().name : "none";
            aiState = "enabled " + ai.enabled + ", active " + ai.isActiveAndEnabled + ", follow " + followName +
                      ", AI target " + targetName;
        }

        ModLog.Verbose("TrollFarmer: " + TrollTaming.Tag(this) + " has target " + Target.name +
                       " but its farming step has not run for " +
                       (Time.time - _lastStep).ToString("F1", CultureInfo.InvariantCulture) + " s - AI " + aiState +
                       ", owner here " + TrollIs.Ours(view) + BodyState() + ", chase "
                       + (GetComponent<TrollChase>() != null) + ", rage " +
                       (GetComponent<TrollRage>() != null) + ", walk-back " + (GetComponent<TrollReturn>() != null) +
                       ", position " + transform.position.ToString("F0", CultureInfo.InvariantCulture) + ", " +
                       TrollOwnerDiag.Describe(view != null && view.IsValid() ? view.GetZDO() : null));
        if (RuleLog.Due("TrollFarmer.ReportStall:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.ReportStall:0", RuleLog.StatusSeconds, $"TrollFarmer.ReportStall: ai {aiState}");
        }
    }

    // Says when the farming step runs again after a stall.
    private void LogResumed()
    {
        if (_stallLogged)
        {
            _stallLogged = false;
            ZNetView view = GetComponent<ZNetView>();
            ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " farming step RESUMED after " +
                        (Time.time - _lastStep).ToString("F1", CultureInfo.InvariantCulture)
                        + " s without one - target " +
                        (Target != null ? Target.name : "none") +
                        ", " + TrollOwnerDiag.Describe(view != null && view.IsValid() ? view.GetZDO() : null));
        }

        if (RuleLog.Due("TrollFarmer.LogResumed:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarmer.LogResumed:0", RuleLog.StatusSeconds,
                $"TrollFarmer.LogResumed: done - stall logged {_stallLogged}");
        }
    }
}
