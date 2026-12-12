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
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

// Size split of BackpackPickup (PROJECT_RULES 7): the members of BackpackPickup.cs that did not fit the 500-line limit, unchanged.
internal static partial class BackpackPickup
{

    // One dropped item. Expected outcome: 1 when it was picked up, 0 when it was left, -1 when the pass must stop.
    private static int PickOne(ItemDrop d, Character troll)
    {
        ZNetView nv = d != null ? d.GetComponent<ZNetView>() : null;
        bool valid = nv != null && nv.IsValid();
        var input = new PickupInput(TrollOwner.IsOwner, BackpackStore.Busy(_store), false,
            Clock.Elapsed.TotalMilliseconds >= BudgetMs, valid, valid && nv.IsOwner());
        OperationResponse<PickupAction> decision = Pipeline.Evaluate(input);
        int result = -1;
        if (decision.Status == ResponseStatus.Success)
        {
            string what = valid && ModLog.DebugOn
                ? d.m_itemData.m_shared.m_name + " x" + d.m_itemData.m_stack
                : ""; // only the debug lines use it: no string per pickup in a normal game
            _drop = d;
            OperationResponse<PickupAction> done = Executor.Execute(TrollOwner, decision.Value);
            _drop = null;
            if (decision.Value != PickupAction.Take)
            {
                result = 0;
            }
            else if (!done.IsSuccess)
            {
                ModLog.Verbose("BackpackPickup: " + TrollTaming.Tag(troll) + " backpack has no room for " + what);
            }
            else
            {
                result = 1;
                ModLog.Verbose("BackpackPickup: " + TrollTaming.Tag(troll) + " picked up " + what + " into chest " +
                               (_chest + 1));
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackPickup.PickOne:518", 2d))
        {
            ModLog.Every("BackpackPickup.PickOne:0", 2d,
                $"BackpackPickup.PickOne: returns {result} (line 518) - inputs (d={d}, troll={troll})");
        }

        return result;
    }


    /// ITrollOwnership over the ZNetView currently worked on (reused - no allocation per troll).
    private sealed class ViewOwnership : ITrollOwnership
    {
        internal ZNetView View;
        public bool IsValid => View != null && View.IsValid();
        public bool IsOwner => IsValid && View.IsOwner();
    }


    private sealed class Job
    {
        internal readonly List<ItemDrop> Near = new();
        internal Vector3 At;
        internal Character Troll;
    }
}
