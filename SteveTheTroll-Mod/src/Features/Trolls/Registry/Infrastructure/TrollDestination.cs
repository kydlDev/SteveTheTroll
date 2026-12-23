// TrollDestination.cs - Where a listed troll belongs and how far that is

using System;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>Where a listed troll belongs and how far that is.</summary>
internal static class TrollDestination
{
    /// D-162 (user: "in the page where it says troll distance to bed, say hub when there are hubs"): the distance is to
    /// the troll's hub (named) when it has one, else to the bed.
    internal static void SetDestination(TrollInfo t, Vector3 pos, HubInfo hub)
    {
        if (RuleLog.Due("TrollDestination.SetDestination", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDestination.SetDestination", RuleLog.StatusSeconds,
                $"TrollDestination.SetDestination(t={t}, pos={pos}, hub={hub})");
        }

        if (hub == null && ModSettings.HubsOn && Player.m_localPlayer != null)
        {
            // user 2026-11-04: once the first hub is built the Trolls tab says "from hub", never "from your bed" - also
            // for a troll the assignment rules leave without a hub (too far from every hub): the distance is then to
            // the nearest own hub
            float nearestDist;
            hub = HubRegistry.Nearest(Player.m_localPlayer.GetPlayerID(), pos, out nearestDist);
        }

        if (hub != null)
        {
            t.Dest = hub.Name;
            t.BedDistance =
                HubGeometry.FromEdge(hub.Pos, pos); // D-217: shown as the rules count it, from the hub's outer edge
        }
        else
        {
            t.Dest = "";
            t.BedDistance = BedDistance(pos);
        }
    }

    /// Metres from the local player's bed (spawn point), -1 without one.
    internal static float BedDistance(Vector3 pos)
    {
        if (RuleLog.Due("TrollDestination.BedDistance", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDestination.BedDistance", RuleLog.StatusSeconds,
                $"TrollDestination.BedDistance(pos={pos})");
        }

        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        if (profile == null || !profile.HaveCustomSpawnPoint())
        {
            if (RuleLog.Due("TrollDestination.BedDistance:121", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollDestination.BedDistance:121", RuleLog.StatusSeconds,
                    $"TrollDestination.BedDistance: returns -1f - inputs (pos={pos})");
            }

            return -1f;
        }

        float bedDistance = Vector3.Distance(pos, profile.GetCustomSpawnPoint());
        if (RuleLog.Due("TrollDestination.BedDistance:133", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDestination.BedDistance:133", RuleLog.StatusSeconds,
                $"TrollDestination.BedDistance: returns {bedDistance}");
        }

        return bedDistance;
    }
}
