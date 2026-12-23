// TrollIdle.Part2.cs - more members of TrollIdle (class split: no class over 500 lines)

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

internal static partial class TrollIdle
{
    private static void Watch(Character c, int id, bool noJob)
    {
        if (!noJob)
        {
            BusyInWindow.Add(id);
        }

        KeyValuePair<float, Vector3> was;
        bool first = !Seen.TryGetValue(id, out was);
        if (first)
        {
            Seen[id] = new KeyValuePair<float, Vector3>(Time.time, c.transform.position);
        }
        else if (Time.time - was.Key >= IdleRules.WanderSeconds)
        {
            Judge(c, id, noJob, was);
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollIdle.Watch:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollIdle.Watch:0", RuleLog.StatusSeconds,
                $"TrollIdle.Watch: first {first} - inputs (c={c}, id={id}, noJob={noJob})");
        }
    }

    // The window since the last look is over: judges whether the troll wandered with no job, and starts the next one.
    private static void Judge(Character c, int id, bool noJob, KeyValuePair<float, Vector3> was)
    {
        float dt = Time.time - was.Key;
        Vector3 d = c.transform.position - was.Value;
        d.y = 0f;
        Seen[id] = new KeyValuePair<float, Vector3>(Time.time, c.transform.position);
        bool busyInWindow = BusyInWindow.Remove(id);
        if (Seen.Count > MostRemembered)
        {
            Seen.Clear();
            BusyInWindow.Clear();
        }

        bool wanders = IdleRules.Wanders(!noJob || busyInWindow, d.magnitude, dt);
        if (wanders)
        {
            ZDO z = c.GetComponent<ZNetView>() != null ? c.GetComponent<ZNetView>().GetZDO() : null;
            bool hasPatrol = z != null && z.GetBool(ZDOVars.s_patrol);
            ModLog.Warn("TrollIdle: " + Shown(c) + " wanders - moved "
                + d.magnitude.ToString("F0", CultureInfo.InvariantCulture) + " m in " +
                        dt.ToString("F0", CultureInfo.InvariantCulture) + " s with no job (at "
                            + c.transform.position.ToString("F0", CultureInfo.InvariantCulture)
                        + ", patrol point " + (hasPatrol ? "set" : "none") + ", slippers " + TrollHome.OwnerWears(c) +
                        ")");
        }

        if (RuleLog.Due("TrollIdle.Judge:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollIdle.Judge:0", RuleLog.StatusSeconds,
                $"TrollIdle.Judge: wanders {wanders}, moved {d.magnitude:F1} m in {dt:F0} s");
        }
    }

    // A job: farming, walking to its tamer, following, fighting. (A full backpack is not busy: it gets the depot job,
    // see Tick.)
    private static string BusyReason(Character c)
    {
        if (RuleLog.Due("TrollIdle.BusyReason", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollIdle.BusyReason", RuleLog.StatusSeconds, $"TrollIdle.BusyReason(c={c})");
        }

        MonsterAI ai = c.GetComponent<MonsterAI>();
        if (ai == null)
        {
            if (RuleLog.Due("TrollIdle.BusyReason:490", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollIdle.BusyReason:490", RuleLog.StatusSeconds,
                    $"TrollIdle.BusyReason: returns \"no MonsterAI\" - inputs (c={c})");
            }

            return "no MonsterAI";
        }

        TrollFarmer farmer = c.GetComponent<TrollFarmer>();
        // D-172: the order is game-free (IdleRules.BusyReason) - no slippers is asked BEFORE the farm job (D-149)
        return IdleRules.BusyReason(farmer != null, farmer != null && farmer.Unloading,
            c.GetComponent<TrollArrival>() != null, TrollHome.OwnerWears(c), ai.GetFollowTarget() != null,
            ai.GetTargetCreature() != null);
    }
}
