// DepotRing.cs - How far from its bed or hub the depots of a troll stand

using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Application;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>How far from its bed or hub the depots of a troll stand.</summary>
internal static class DepotRing
{
    private const float HubAnchorMetres = 1f;

    /// D-225 (user 2026-11-10: the depot ring counts from the hub's outer edge too): how far the thing the depots stand
    /// around reaches from its own middle - a Troll Hub's outer radius when a hub stands at `anchor`, 0 for the bed.
    /// Expected outcome: HubData.OuterRadius or 0.
    internal static float AnchorOuter(Vector3 anchor)
    {
        if (RuleLog.Due("DepotRing.AnchorOuter", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRing.AnchorOuter", RuleLog.StatusSeconds, $"DepotRing.AnchorOuter(anchor={anchor})");
        }

        foreach (HubInfo h in HubRegistry.All())
        {
            if (TrollDepot.Flat(h.Pos - anchor) < HubAnchorMetres)
            {
                const float outerRadius = HubData.OuterRadius;
                if (RuleLog.Due("DepotRing.AnchorOuter:100", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("DepotRing.AnchorOuter:100", RuleLog.StatusSeconds,
                        $"DepotRing.AnchorOuter: returns {outerRadius}");
                }

                return outerRadius;
            }
        }

        if (RuleLog.Due("DepotRing.AnchorOuter:112", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotRing.AnchorOuter:112", RuleLog.StatusSeconds,
                $"DepotRing.AnchorOuter: returns 0f - inputs (anchor={anchor})");
        }

        return 0f;
    }

    /// The inner edge of the depot ring around `anchor`, metres from its MIDDLE (bed: MinFromBed; hub: MinFromBed + its
    /// outer radius).
    internal static float MinFrom(Vector3 anchor)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("DepotRing.MinFrom", RuleLog.StatusSeconds, $"DepotRing.MinFrom(anchor={anchor})");
        }

        float fromEdge = DepotRules.FromEdge(TrollDepot.MinFromBed, AnchorOuter(anchor));
        if (RuleLog.IsOn())
        {
            ModLog.Every("DepotRing.MinFrom:132", RuleLog.StatusSeconds, $"DepotRing.MinFrom: returns {fromEdge}");
        }

        return fromEdge;
    }

    /// The outer edge of the depot ring around `anchor`, metres from its MIDDLE.
    internal static float MaxFrom(Vector3 anchor)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("DepotRing.MaxFrom", RuleLog.StatusSeconds, $"DepotRing.MaxFrom(anchor={anchor})");
        }

        float fromEdge = DepotRules.FromEdge(TrollDepot.MaxFromBed, AnchorOuter(anchor));
        if (RuleLog.IsOn())
        {
            ModLog.Every("DepotRing.MaxFrom:151", RuleLog.StatusSeconds, $"DepotRing.MaxFrom: returns {fromEdge}");
        }

        return fromEdge;
    }
}
