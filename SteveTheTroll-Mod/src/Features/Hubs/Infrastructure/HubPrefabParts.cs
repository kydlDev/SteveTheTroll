// HubPrefabParts.cs - Lanterns, sign, icon and no-spawn area of the Troll Hub piece

using System;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>Lanterns, sign, icon and no-spawn area of the Troll Hub piece.</summary>
internal static class HubPrefabParts
{
    /// The user's model has four lanterns (prefab Lantern_DN, a dropped item - the build dump only lists pieces)
    /// hanging in the air.
    private const string LanternPrefab = "Lantern_DN";

    internal static int AddLanterns(GameObject go)
    {
        GameObject lantern = KyPrefabs.Get(LanternPrefab);
        if (lantern == null)
        {
            ModLog.Warn("HubPrefabParts: lantern '" + LanternPrefab + "' not found");
            return 0;
        }

        int n = 0;
        foreach (HubData.Part p in HubData.Lanterns)
        {
            int r;
            GameObject copy = BackpackVisual.VisualCopy(lantern, out r);
            copy.transform.SetParent(go.transform, false);
            copy.transform.localPosition = new Vector3(p.X, p.Y, p.Z);
            copy.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
            n++;
        }

        int addLanterns = n;
        if (RuleLog.Due("HubPrefabParts.AddLanterns:150", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPrefabParts.AddLanterns:150", RuleLog.StatusSeconds,
                $"HubPrefabParts.AddLanterns: returns {addLanterns}");
        }

        return addLanterns;
    }

    /// User 2026-11-06 ("similar to workbench, can literally copy the workbench method, just set this range"): the
    /// game's workbench keeps wild creatures from spawning around it with an EffectArea of type PlayerBase (a trigger
    /// sphere child). That child is copied under the hub and its sphere set to `radius` metres. Expected outcome: true
    /// when the area exists.
    internal static bool AddNoSpawnArea(GameObject hub, float radius)
    {
        if (radius <= 0f)
        {
            ModLog.Info($"HubPrefabParts: NoSpawnRadius 0 - no no-spawn area around the hub (tick " +
                        $"{Environment.TickCount})");
            return false;
        }

        GameObject bench = KyPrefabs.Get("piece_workbench");
        EffectArea source = null;
        if (bench != null)
        {
            foreach (EffectArea a in bench.GetComponentsInChildren<EffectArea>(true))
            {
                if ((a.m_type & EffectArea.Type.PlayerBase) != 0)
                {
                    source = a;
                    break;
                }
            }
        }

        if (source == null)
        {
            ModLog.Warn(
                $"HubPrefabParts: the workbench's PlayerBase effect area was not found - no no-spawn area on the hub " +
                $"(tick {Environment.TickCount})");
            return false;
        }

        GameObject copy = Object.Instantiate(source.gameObject, hub.transform);
        copy.name = "hub_no_spawn_area";
        copy.transform.localPosition = Vector3.zero;
        copy.transform.localRotation = Quaternion.identity;
        copy.transform.localScale = Vector3.one;
        // The workbench's area is a trigger of some shape (test run 20261106-112543: no SphereCollider on it).
        // EffectArea only needs A trigger collider on its object, so whatever the copy came with is replaced by one
        // sphere of the wanted radius.
        string had = "";
        foreach (Collider old in copy.GetComponents<Collider>())
        {
            had += old.GetType().Name + " ";
            Object.DestroyImmediate(old);
        }

        SphereCollider sphere = copy.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = radius;
        ModLog.Info("HubPrefabParts: no-spawn area " + radius.ToString("F1", CultureInfo.InvariantCulture)
                                                     + " m from the middle = " +
                                                     (radius - HubData.OuterRadius).ToString("F0",
                                                         CultureInfo.InvariantCulture) +
                                                     " m beyond the hub's outer edge (copy of the workbench's " +
                                                     "PlayerBase area, type " +
                                                     source.m_type +
                                                     ", its own collider: " +
                                                     (had.Length > 0 ? had.Trim() : "none") + ", layer " +
                                                     LayerMask.LayerToName(copy.layer) + ")");
        if (RuleLog.Due("HubPrefabParts.AddNoSpawnArea:202", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPrefabParts.AddNoSpawnArea:202", RuleLog.StatusSeconds,
                $"HubPrefabParts.AddNoSpawnArea: returns true - inputs (hub={hub}, radius={radius})");
        }

        return true;
    }

    internal static Sprite IconOf(string pieceName)
    {
        if (RuleLog.Due("HubPrefabParts.IconOf", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPrefabParts.IconOf", RuleLog.StatusSeconds,
                $"HubPrefabParts.IconOf(pieceName={pieceName})");
        }

        GameObject p = KyPrefabs.Get(pieceName);
        Piece piece = p != null ? p.GetComponent<Piece>() : null;
        Sprite iconOf = piece != null ? piece.m_icon : null;
        if (RuleLog.Due("HubPrefabParts.IconOf:210", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPrefabParts.IconOf:210", RuleLog.StatusSeconds,
                $"HubPrefabParts.IconOf: returns {iconOf}");
        }

        return iconOf;
    }

    // The game's sign, copied under the hub: networking / piece / wear parts out, HubSign in. Its post is not needed:
    // it hangs on the roof beam.
    internal static bool AddSign(GameObject hub)
    {
        GameObject src = KyPrefabs.Get("sign");
        if (src == null)
        {
            ModLog.Warn(
                $"HubPrefabParts: the game's 'sign' prefab was not found - no sign on the hub (tick " +
                $"{Environment.TickCount})");
            return false;
        }

        GameObject copy = Object.Instantiate(src, hub.transform);
        copy.name = "hub_sign";
        foreach (Component c in copy.GetComponents<Component>())
        {
            if (c is Sign || c is ZNetView || c is Piece || c is WearNTear)
            {
                Object.DestroyImmediate(c);
            }
        }

        copy.transform.localPosition = new Vector3(HubData.SignX, HubData.SignY, HubData.SignZ);
        copy.transform.localRotation = Quaternion.Euler(0f, HubData.SignYaw, 0f);
        copy.AddComponent<HubSign>();
        bool addSign = copy.GetComponentInChildren<TMP_Text>(true) != null;
        if (RuleLog.Due("HubPrefabParts.AddSign:236", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPrefabParts.AddSign:236", RuleLog.StatusSeconds,
                $"HubPrefabParts.AddSign: returns {addSign}");
        }

        return addSign;
    }
}
