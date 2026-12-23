// DepotFrames.cs - The depot frames of the game world that are loaded near a point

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

/// <summary>The depot frames of the game world that are loaded near a point.</summary>
internal static class DepotFrames
{
    private const float BeyondMetres = 15f;

    private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>> Instances =
        AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances");
    private static float SearchRadius =>
        TrollDepot.MaxFromBed + BeyondMetres +
        // depot chests are found up to here (D-225: the ring of a hub lies OuterRadius further out)
        HubData.OuterRadius;

    internal static IEnumerable<ZNetView> Near(Vector3 at, string prefab)
    {
        if (RuleLog.Due("DepotFrames.Near", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotFrames.Near", RuleLog.StatusSeconds, $"DepotFrames.Near(at={at}, prefab={prefab})");
        }

        ZNetScene scene = ZNetScene.instance;
        Dictionary<ZDO, ZNetView> all = scene != null ? Instances(scene) : null;
        if (all == null)
        {
            yield break;
        }

        // T-217 O4 / O5: the prefab and the distance are read from the ZDO first (plain fields); only objects of that
        // prefab near the place are touched in the engine. Before, every networked object of the scene (13,000 ..
        // 29,000) paid for a Unity null check, transform.position and a prefab-name string per call
        float r2 = SearchRadius * SearchRadius;
        float coarse2 = (SearchRadius + 4f) * (SearchRadius + 4f);
        int hash = prefab.GetStableHashCode();
        foreach (KeyValuePair<ZDO, ZNetView> kv in all)
        {
            if (kv.Key.GetPrefab() != hash || (kv.Key.GetPosition() - at).sqrMagnitude > coarse2)
            {
                continue;
            }

            ZNetView v = kv.Value;
            if (v == null || !v.IsValid() || (v.transform.position - at).sqrMagnitude > r2)
            {
                continue;
            }

            yield return v;
        }
    }
}
