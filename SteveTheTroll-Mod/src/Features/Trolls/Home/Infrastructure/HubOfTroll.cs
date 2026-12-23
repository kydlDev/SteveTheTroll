// HubOfTroll.cs - The hub a troll belongs to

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

/// <summary>The hub a troll belongs to.</summary>
internal static class HubOfTroll
{
    /// The hub the troll should walk back to: the one chosen by hand if it still exists, else its owner's nearest (any
    /// distance). `distance` = flat metres (-1 = none).
    internal static HubInfo Target(Character c, out float distance)
    {
        if (RuleLog.Due("HubOfTroll.Target", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubOfTroll.Target", RuleLog.StatusSeconds, $"HubOfTroll.Target(c={c})");
        }

        distance = -1f;
        ZDO z = TrollTaming.Zdo(c);
        long owner = z != null && ModSettings.HubsOn ? TrollTaming.Owner(c) : 0L;
        HubInfo h = owner != 0L ? Assigned(z, c, owner, out distance) : null;
        if (RuleLog.Due("HubOfTroll.Target:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubOfTroll.Target:71", RuleLog.StatusSeconds, $"HubOfTroll.Target: returns {h}");
        }

        return h;
    }

    // The hub a troll belongs to: the one the player assigned (HubRegistry.AssignKey), else the nearest of the owner's.
    // Expected outcome: the hub with `distance` from its outer edge (D-217: AutoReach / FarmLeash count from there), or
    // null with -1 / the registry's value when the owner has none.
    internal static HubInfo Assigned(ZDO z, Character c, long owner, out float distance)
    {
        distance = -1f;
        int manual = z.GetInt(HubRegistry.AssignKey);
        HubInfo h = manual > 0 ? HubRegistry.Find(owner, manual) : null;
        if (h == null)
        {
            h = HubRegistry.Nearest(owner, c.transform.position, out distance);
        }

        if (h != null)
        {
            distance = HubGeometry.FromEdge(h.Pos, c.transform.position);
        }

        if (RuleLog.Due("HubOfTroll.Assigned:98", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubOfTroll.Assigned:98", RuleLog.StatusSeconds,
                $"HubOfTroll.Assigned: returns {h} - distance {distance}, inputs (owner={owner})");
        }

        return h;
    }
}
