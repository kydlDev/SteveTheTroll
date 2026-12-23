// ClearGroundHooks.cs - Test hook: removes what stands around a troll

using System.Linq;
using SteveTheTroll.Core;
using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Test hook: removes what stands around a troll.</summary>
internal static class ClearGroundHooks
{
    /// D-178 (fix11 instruction-latency: the troll was boxed in by clutter at its start 70 m away and the latency check
    /// measured the terrain): trees, logs, bushes and rocks (not pieces, not creatures) within `radius` m of the troll
    /// are removed. Expected outcome: how many.
    [TestHook("stt.clearAroundTroll")]
    internal static int ClearAroundTroll(GameObject troll, float radius)
    {
        int n = 0;
        Vector3 at = troll.transform.position;
        foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
        {
            if (v == null || !v.IsValid())
            {
                continue;
            }

            GameObject g = v.gameObject;
            Vector3 d = g.transform.position - at;
            d.y = 0f;
            if (d.magnitude > radius)
            {
                continue;
            }

            if (!IsNatural(g))
            {
                continue;
            }

            v.ClaimOwnership();
            ZNetScene.instance.Destroy(g);
            n++;
        }

        ModLog.Info("ClearGroundHooks: " + n + " tree(s) / log(s) / bush(es) / rock(s) removed within " +
                    radius.ToString("F0", CultureInfo.InvariantCulture) + " m of the troll");
        return n;
    }

    /// A tree, log, rock or bush (natural clutter) - never a build piece or a creature.
    internal static bool IsNatural(GameObject g)
    {
        bool tree = g.GetComponent<TreeBase>() != null || g.GetComponent<TreeLog>() != null;
        bool rock = g.GetComponent<MineRock>() != null || g.GetComponent<MineRock5>() != null;
        bool small = g.GetComponent<Destructible>() != null && g.GetComponent<Piece>() == null &&
                     g.GetComponent<Character>() == null;
        return tree || rock || small;
    }
}
