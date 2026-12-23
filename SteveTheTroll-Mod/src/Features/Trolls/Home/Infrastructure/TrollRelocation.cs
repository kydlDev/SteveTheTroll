// TrollRelocation.cs - Puts a troll at its bed when the way is too far to walk

using System.Collections.Generic;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>Puts a troll at its bed when the way is too far to walk.</summary>
internal static class TrollRelocation
{
    private const int MaxScanSteps = 10000;

    /// D-081 (TEST-034: 2 of 5 trolls, 110 m and 180 m from the bed, stayed where they were): own tamed trolls that are
    /// not loaded around the player are moved through their saved data (ZDO position, follow cleared, patrol point at
    /// the bed) - the next load puts them at the bed. Only the trolls this client may write (single player / own).
    /// Expected outcome: how many were moved.
    internal static int Unloaded(long me, Vector3 bed, bool hasBed, int already)
    {
        ZDOMan zm = ZDOMan.instance;
        int moved = 0;
        if (zm != null)
        {
            var list = new List<ZDO>();
            int index = 0;
            int guard = 0;
            bool scanDone;
            do
            {
                scanDone = zm.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, list, ref index);
            } while (!scanDone && guard++ < MaxScanSteps);

            foreach (ZDO z in list)
            {
                if (Relocate(z, me, bed, hasBed, already + moved))
                {
                    moved++;
                }
            }

            ModLog.Verbose("TrollRelocation: logout - " + list.Count + " troll ZDO(s) known here, " + moved +
                           " unloaded own one(s) moved");
        }

        if (RuleLog.Due("TrollRelocation.Unloaded:239", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRelocation.Unloaded:239", RuleLog.StatusSeconds,
                $"TrollRelocation.Unloaded: returns {moved} - inputs (me={me}, bed={bed}, hasBed={hasBed}, " +
                $"already={already})");
        }

        return moved;
    }

    // One unloaded troll ZDO: when it is an own, tamed, living troll that no other client runs, it is moved to its hub
    // (else the bed). Expected outcome: true when it was moved.
    internal static bool Relocate(ZDO z, long me, Vector3 bed, bool hasBed, int slot)
    {
        bool moved = false;
        if (z != null && !TrollHome.Done.Contains(z.m_uid) && z.GetBool(ZDOVars.s_tamed) &&
            z.GetLong(TrollTaming.OwnerKey) == me)
        {
            if (z.HasOwner() && !z.IsOwner())
            {
                ModLog.Info("TrollRelocation: logout - unloaded troll " + z.GetString(ZDOVars.s_tamedName, "?") +
                            " is run by another client - left");
            }
            else if (z.GetFloat(ZDOVars.s_health, 1f) > 0f)
            {
                moved = Place(z, me, bed, hasBed, slot);
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.Due("TrollRelocation.Relocate:266", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRelocation.Relocate:266", RuleLog.StatusSeconds,
                $"TrollRelocation.Relocate: returns {moved} - inputs (z={z}, slot={slot})");
        }

        return moved;
    }

    // Moves the troll ZDO to a spot near its hub (else the bed). Expected outcome: false when it has neither.
    internal static bool Place(ZDO z, long me, Vector3 bed, bool hasBed, int slot)
    {
        Vector3 was = z.GetPosition();
        HubInfo hub = HubRegistry.For(me, was, z.GetInt(HubRegistry.AssignKey)); // D-135: its Troll Hub, else the bed
        bool placed = hub != null || hasBed;
        if (placed)
        {
            Vector3 anchor = hub != null ? hub.Pos : bed;
            Vector3 spot = TrollHomeSpot.Spot(anchor, slot); // D-097: 15 m out, not in the house
            z.SetPosition(spot);
            z.Set(ZDOVars.s_follow, "");
            z.Set(ZDOVars.s_patrolPoint, spot);
            z.Set(ZDOVars.s_patrol,
                // D-144: no patrol order - an unloaded troll stands at its spot (user saw Steve 1 run around the hub
                // for 9 min); a full backpack goes to the depot by TrollIdle
                false);
            TrollRegistry.MovedTo(z.GetString(TrollRegistry.IdKey), spot);
            ModLog.Info("TrollRelocation: logout - unloaded " + z.GetString(ZDOVars.s_tamedName, "?") + " moved from " +
                        was.ToString("F0", CultureInfo.InvariantCulture) + " ("
                            + Vector3.Distance(was, anchor).ToString("F0", CultureInfo.InvariantCulture)
                            + " m from the " +
                        (hub != null ? hub.Name : "bed") + ") to " + spot.ToString("F1", CultureInfo.InvariantCulture));
        }

        if (RuleLog.Due("TrollRelocation.Place:297", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRelocation.Place:297", RuleLog.StatusSeconds,
                $"TrollRelocation.Place: returns {placed} - inputs (z={z}, slot={slot})");
        }

        return placed;
    }
}
