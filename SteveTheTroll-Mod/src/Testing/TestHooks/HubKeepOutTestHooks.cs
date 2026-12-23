// HubKeepOutTestHooks.cs - Hooks for the hub landing tests (user 2026-12-11): a REAL Troll Hub (the prefab with ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     Hooks for the hub landing tests (user 2026-12-11): a REAL Troll Hub (the prefab with its stone colliders), a
///     troll put inside its stone, and the troll's height over it.
/// </summary>
internal static partial class TestHooks
{
    private const float CentimetresPerMetre = 100f;
    private const float OutsideHubMetres = 16f;

    /// A real Troll Hub on the ground `dx`,`dz` metres from the player (in front, at least 16 m: nothing may touch the
    /// player). Removed again by stt.removeBuiltHub.
    [TestHook("stt.buildHub")]
    private static GameObject BuildHub(float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        var off = new Vector3(dx, 0f, dz);
        Vector3 fwd = p.GetLookDir();
        fwd.y = 0f;
        if (Vector3.Dot(off, fwd) <= 0f || off.magnitude < OutsideHubMetres)
        {
            throw new InvalidOperationException("hub offset (" + dx + ", " + dz +
                                                ") must be in front of the player and at least 16 m away");
        }

        GameObject prefab = ZNetScene.instance.GetPrefab(HubData.PrefabName);
        if (prefab == null)
        {
            throw new InvalidOperationException(HubData.PrefabName + " prefab missing");
        }

        Vector3 at = p.transform.position + off;
        at.y = ZoneSystem.instance.GetGroundHeight(at);
        GameObject hub = Object.Instantiate(prefab, at, Quaternion.identity);
        ModLog.Info("TestHooks: real hub built at " + at.ToString("F1", CultureInfo.InvariantCulture));
        return hub;
    }

    /// A tamed troll of the player, put `east` metres from the hub's middle at 0.3 m above its lowest stairs: under the
    /// stone floors (y 0.5 .. 1.5).
    [TestHook("stt.spawnTrollInHub")]
    private static GameObject SpawnTrollInHub(GameObject hub, float east)
    {
        Vector3 at = hub.transform.position + new Vector3(east, 0.3f, 0f);
        ModLog.Info("TestHooks: troll put inside the hub stone at " + at.ToString("F1", CultureInfo.InvariantCulture));
        return SpawnTestHooks.SpawnTrollAt(at);
    }

    /// The troll's height over the hub's lowest stairs in centimetres (the top platform measured about 200).
    [TestHook("stt.heightOverHubCm")]
    private static int HeightOverHubCm(GameObject troll, GameObject hub)
    {
        return Mathf.RoundToInt((troll.transform.position.y - hub.transform.position.y) * CentimetresPerMetre);
    }

    /// How many trolls HubKeepOut has lifted out of a hub since the game started.
    [TestHook("stt.hubKeepOutLifts")]
    private static int HubKeepOutLifts()
    {
        return HubKeepOut.Lifts;
    }

    /// Removes a hub stt.buildHub made.
    [TestHook("stt.removeBuiltHub")]
    private static string RemoveBuiltHub(GameObject hub)
    {
        ZNetView view = hub.GetComponent<ZNetView>();
        if (view != null && view.IsValid())
        {
            ZNetScene.instance.Destroy(hub);
            return "hub removed";
        }

        Object.Destroy(hub);
        return "hub object destroyed";
    }
}
