// ReturnStart.cs - Whether a troll far from its hub starts to walk back

using Object = UnityEngine.Object;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using KydlCore.Core;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Application;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>Whether a troll far from its hub starts to walk back.</summary>
internal static class ReturnStart
{
    private const int PipelineFact = 2;
    private const float WhyLogPause = 10f;
    private static readonly Dictionary<int, float> WhyLogged = new();

    internal static bool Check(Character c, MonsterAI ai)
    {
        bool result = c != null && ai != null && CheckHub(c, ai);
        if (RuleLog.Due("ReturnStart.Check:108", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReturnStart.Check:108", RuleLog.StatusSeconds,
                $"ReturnStart.Check: returns {result} - inputs (c={c}, ai={ai})");
        }

        return result;
    }

    internal static bool CheckHub(Character c, MonsterAI ai)
    {
        bool result;
        TrollReturn running = c.GetComponent<TrollReturn>();
        float d;
        HubInfo hub = HubOfTroll.Target(c, out d);
        if (running != null)
        {
            running.Hub = hub;
            result = true;
        }
        else
        {
            // D-173 (Architecture V2, P7): HubReturnPipeline.Start decides (owner, then HubRules.ShouldStartReturn);
            // the cheap distance test first keeps the component reads off most trolls
            result = HubRules.ShouldReturn(hub != null, d, false) && TryStart(c, ai, hub, d);
        }

        if (RuleLog.Due("ReturnStart.CheckHub:134", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReturnStart.CheckHub:134", RuleLog.StatusSeconds,
                $"ReturnStart.CheckHub: returns {result} - inputs (c={c}, hub={hub}, d={d})");
        }

        return result;
    }

    // Asks the start pipeline; on yes the troll walks back (the farmer component goes), on no the reasons are logged.
    internal static bool TryStart(Character c, MonsterAI ai, HubInfo hub, float d)
    {
        TrollFarmer farmer = c.GetComponent<TrollFarmer>();
        ZNetView view = c.GetComponent<ZNetView>();
        bool ownerHere = view != null && view.IsValid() && view.IsOwner();
        OperationResponse<bool> start = TrollReturn.Returns.Start(new HubReturnInput
        {
            TrollOwner = ownerHere,
            HasHub = hub != null,
            Distance = d,
            FollowOrder = ai.GetFollowTarget() != null,
            Arriving = c.GetComponent<TrollArrival>() != null,
            OwnerWears = TrollHome.OwnerWears(c),
            Fighting = ai.GetTargetCreature() != null || c.GetComponent<TrollRage>() != null,
            Unloading = farmer != null && farmer.Unloading
        });
        bool started = start.IsSuccess && start.Value;
        if (started)
        {
            BeginReturn(c, ai, hub, d, farmer);
        }
        else
        {
            LogNoWalk(c, ai, hub, d, new[] { ownerHere, farmer != null && farmer.Unloading, start.IsSuccess });
        }

        if (RuleLog.Due("ReturnStart.TryStart:169", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReturnStart.TryStart:169", RuleLog.StatusSeconds,
                $"ReturnStart.TryStart: returns {started} - inputs (c={c}, hub={hub}, d={d})");
        }

        return started;
    }

    // 2026-11-05 (final gate run 3, hub-walk-back: a troll 1 km from its hub did not walk back and nothing said why):
    // the refusal names every input, once per 10 s per troll. `facts` = owner here, unloading, pipeline ok.
    internal static void LogNoWalk(Character c, MonsterAI ai, HubInfo hub, float d, bool[] facts)
    {
        float next;
        int key = c.GetInstanceID();
        if (!WhyLogged.TryGetValue(key, out next) || Time.time >= next)
        {
            WhyLogged[key] = Time.time + WhyLogPause;
            Character prey = ai.GetTargetCreature();
            bool follow = ai.GetFollowTarget() != null;
            ModLog.Decision("ReturnStart.start", "no walk back", "troll " + TrollTaming.Tag(c) + ", " +
                                                                 d.ToString("F0", CultureInfo.InvariantCulture)
                                                                     + " m from hub, owner here " +
                                                                 facts[0] + ", follow order " + follow +
                                                                 ", pipeline ok " + facts[PipelineFact]);
            if (!facts[PipelineFact] && facts[0])
            {
                FlightRecorder.Dump("ReturnStart: the start pipeline failed for " + TrollTaming.Tag(c) +
                                    " although this client owns it (" + d.ToString("F0", CultureInfo.InvariantCulture)
                                        + " m from the hub)");
            }

            ModLog.Verbose("ReturnStart: " + TrollTaming.Tag(c) + " is "
                + d.ToString("F0", CultureInfo.InvariantCulture) + " m from " +
                           hub.Name + " but does not walk back - owner here " + facts[0] + ", follow order " + follow +
                           ", arriving " + (c.GetComponent<TrollArrival>() != null) + ", owner wears slippers " +
                           TrollHome.OwnerWears(c) + ", AI target " + (prey != null ? prey.name : "none") +
                           ", rage " + (c.GetComponent<TrollRage>() != null) + ", unloading " + facts[1] +
                           (facts[PipelineFact] ? "" : ", pipeline error"));
        }

        if (RuleLog.Due("ReturnStart.LogNoWalk:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReturnStart.LogNoWalk:0", RuleLog.StatusSeconds,
                $"ReturnStart.LogNoWalk: done - inputs (c={c}, hub={hub}, d={d})");
        }
    }

    internal static void BeginReturn(Character c, MonsterAI ai, HubInfo hub, float d, TrollFarmer farmer)
    {
        if (farmer != null)
        {
            Object.Destroy(farmer);
        }

        TrollReturn r = c.gameObject.AddComponent<TrollReturn>();
        r.Hub = hub;
        r.Started = Time.time;
        ai.SetPatrolPoint();
        ModLog.Info("ReturnStart: " + TrollTaming.Tag(c) + " is " + d.ToString("F0", CultureInfo.InvariantCulture)
            + " m from " + hub.Name +
                    " (more than " + HubRules.AutoReach.ToString("0", CultureInfo.InvariantCulture) +
                    " m) and has no follow order - walks back to the "
                        + HubRules.FarmLeash.ToString("0", CultureInfo.InvariantCulture) +
                    " m farm zone");
        if (Player.m_localPlayer != null && TrollTaming.Owner(c) == Player.m_localPlayer.GetPlayerID())
        {
            Notify.Show(
                Loc.T("stevethetroll_hub_return", TrollTaming.ShownName(r),
                    d.ToString("0", CultureInfo.InvariantCulture), hub.Name,
                    HubRules.FarmLeash.ToString("0", CultureInfo.InvariantCulture)), Notify.Kind.Farm);
        }

        if (RuleLog.Due("ReturnStart.BeginReturn:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ReturnStart.BeginReturn:0", RuleLog.StatusSeconds,
                $"ReturnStart.BeginReturn: done - inputs (c={c}, hub={hub}, d={d})");
        }
    }
}
