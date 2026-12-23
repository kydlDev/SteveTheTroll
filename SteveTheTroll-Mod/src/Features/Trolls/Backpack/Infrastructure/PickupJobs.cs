// PickupJobs.cs - Which trolls collect things into their backpack now

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Application;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Execution;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>Which trolls collect things into their backpack now.</summary>
internal static class PickupJobs
{
    // Every living tamed troll of the world.
    internal static void FindTrolls()
    {
        BackpackPickup.Trolls.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && !c.IsDead() && c.IsTamed() && TrollTaming.IsTroll(c))
            {
                BackpackPickup.Trolls.Add(c);
            }
        }

        if (RuleLog.Due("PickupJobs.FindTrolls:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PickupJobs.FindTrolls:0", RuleLog.StatusSeconds,
                $"PickupJobs.FindTrolls: {BackpackPickup.Trolls.Count} troll(s)");
        }
    }

    // One job per troll that collects at all.
    internal static void MakeJobs()
    {
        BackpackPickup.Jobs.Clear();
        foreach (Character t in BackpackPickup.Trolls)
        {
            ZNetView view = t.GetComponent<ZNetView>();
            if (view != null && view.IsValid() && Collects(t, view))
            {
                BackpackPickup.Jobs.Add(new BackpackPickup.Job { Troll = t, At = t.transform.position });
            }
        }

        if (RuleLog.Due("PickupJobs.MakeJobs:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PickupJobs.MakeJobs:0", RuleLog.StatusSeconds,
                $"PickupJobs.MakeJobs: {BackpackPickup.Jobs.Count} job(s) for {BackpackPickup.Trolls.Count} troll(s)");
        }
    }

    // D-173: the troll-level checks are the pipeline's validation (owner / chest open / full); a drop-less probe
    // answers whether the troll collects at all. D-144: a full backpack takes nothing.
    internal static bool Collects(Character t, ZNetView view)
    {
        bool owner = view.IsOwner();
        OperationResponse<PickupAction> probe = BackpackPickup.Pipeline.Evaluate(new PickupInput(owner,
            owner && BackpackStore.Busy(BackpackStore.Store(t)),
            owner && BackpackStore.IsFullCached(view.GetZDO()), false, false, false));
        bool collects = probe.Status == ResponseStatus.Success;
        if (RuleLog.Due("PickupJobs.Collects:229", RuleLog.StatusSeconds))
        {
            RuleLog.Every("PickupJobs.Collects:229", RuleLog.StatusSeconds,
                $"PickupJobs.Collects: returns {collects} - owner {owner}, status {probe.Status}");
        }

        return collects;
    }
}
