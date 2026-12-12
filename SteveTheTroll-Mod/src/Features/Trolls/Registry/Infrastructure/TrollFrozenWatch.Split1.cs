using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

// Size split of TrollFrozenWatch (PROJECT_RULES 7): the members of TrollFrozenWatch.cs that did not fit the 500-line limit, unchanged.
internal static partial class TrollFrozenWatch
{

    /// Removes the troll's scene object but keeps its ZDO (position, inventory, owner, tame state): the view lets go of
    /// the ZDO, the scene forgets the instance, then only the GameObject is destroyed. Expected outcome: true when
    /// done; false (nothing changed) when the scene's instance table cannot be reached.
    private static bool DropInstanceKeepZdo(ZNetView view)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Watch.DropInstanceKeepZdo", 2d))
        {
            ModLog.Every("Watch.DropInstanceKeepZdo", 2d, $"Watch.DropInstanceKeepZdo(view={view})");
        }

        ZDO zdo = view.GetZDO();
        var instances =
            AccessTools.Field(typeof(ZNetScene), "m_instances")?.GetValue(ZNetScene.instance) as IDictionary;
        if (zdo == null || instances == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Watch.DropInstanceKeepZdo:486", 2d))
                {
                    ModLog.Every("Watch.DropInstanceKeepZdo:298", 2d,
                        $"Watch.DropInstanceKeepZdo: returns false (line 486) - inputs (view={view})");
                }

                return false;
            }
        }

        view.ResetZDO();
        instances.Remove(zdo);
        Object.Destroy(view.gameObject);
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Watch.DropInstanceKeepZdo:500", 2d))
            {
                ModLog.Every("Watch.DropInstanceKeepZdo:304", 2d,
                    $"Watch.DropInstanceKeepZdo: returns true (line 500) - inputs (view={view})");
            }

            return true;
        }
    }


    private static void CatchUp(ZDO z, Character c, Watch w, Vector3 pos, long me)
    {
        float d;
        HubInfo hub = HubRegistry.Nearest(me, pos, out d);
        if (hub == null || d <= 0f)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Watch.CatchUp:517", 2d))
                {
                    ModLog.Every("Watch.CatchUp:313", 2d,
                        $"Watch.CatchUp: returns (line 517) - inputs (z={z}, c={c}, w={w}, pos={pos}, me={me})");
                }

                return;
            } // no route known: the lower rungs and the player's message have to do
        }

        Vector3 dir = hub.Pos - pos;
        dir.y = 0f;
        Vector3 to = pos + dir.normalized * FrozenRules.CatchUpStep(d);
        if (ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(ZoneSystem.GetZone(to)))
        {
            to.y = ZoneSystem.instance.GetGroundHeight(to) + 0.5f;
        }
        else
        {
            to.y = pos.y;
        }

        if (!z.IsOwner())
        {
            z.SetOwner(ZDOMan.GetSessionID());
        }

        z.SetPosition(to);
        if (c != null)
        {
            c.transform.position = to;
        }

        w.Pos = to; // our own move does not end the freeze: the ladder goes on until the troll moves by itself
        ModLog.Decision("TrollFrozenWatch.catchUp",
            "moved " + FrozenRules.CatchUpStep(d).ToString("F0") + " m toward " + hub.Name, "from " +
            pos.ToString("F0") + " to " + to.ToString("F0") +
            ", " + d.ToString("F0") + " m from the hub");
    }


    private static void Tell(Watch w, Vector3 pos, float still)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Watch.Tell", 2d))
        {
            ModLog.Every("Watch.Tell", 2d, $"Watch.Tell(w={w}, pos={pos}, still={still})");
        }

        TrollInfo info = TrollRegistry.Peek().Find(k => k.Id == w.SttId);
        string name = info != null ? info.Shown(k => Loc.T(k)) : "Troll";
        Notify.Show(
            Loc.T("stevethetroll_troll_stuck", name, pos.x.ToString("0"), pos.z.ToString("0"), still.ToString("0")),
            Notify.Kind.Farm);
    }


    private sealed class Watch
    {
        internal Vector3 Pos;
        internal FrozenStage Stage;
        internal float StillSince, NextCatchUp;
        internal string SttId = "";
    }
}
