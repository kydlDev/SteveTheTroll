// SpawnTestHooks.cs - Test hooks: makes and moves trolls

using System.Linq;
using SteveTheTroll.Core;
using System.Collections.Generic;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Hub.Registration;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>Test hooks: makes and moves trolls.</summary>
internal static class SpawnTestHooks
{
    private const float HalfMetre = 0.5f;
    // D-172 (user 2026-11-02: "spawn trolls further from me (not behind me) so that they don't walk into player"): at
    // least 16 m (was 12) and in FRONT of the player (stt.reset faces the player along world +z, so a test's dz > 0 is
    // in front). A troll offset behind the player fails the step loudly instead of being moved silently.
    private const float MinFromPlayer = 16f;
    private static readonly HashSet<ZDOID> Made = new();

    /// D-171 (user: "sometimes troll walks into me ... spawn him further from player"): a tamed troll `dx`,`dz` metres
    /// from the player AS IT STANDS NOW (the lab's own position argument was relative to the test's start, so after
    /// stt.arenaFurther the troll appeared 100 m back at the bed), pushed out to at least MinFromPlayer m.
    [TestHook("stt.spawnTroll")]
    internal static GameObject SpawnTroll(float dx, float dz)
    {
        return TestHooks.Spawn(dx, dz, MinFromPlayer);
    }

    /// Like stt.spawnTroll but as close as asked (only for tests about a troll right next to the player: hold-look,
    /// nohit-zone) - still in front.
    [TestHook("stt.spawnTrollNear")]
    internal static GameObject SpawnTrollNear(float dx, float dz)
    {
        TestProximityWatch.Expected = true;
        return TestHooks.Spawn(dx, dz, 0f);
    }

    /// D-172: trolls a test hook made (stt.clearTrolls removes these wherever they walked). D-177: a troll another hook
    /// file made (a wild troll for the taming test) is removed by stt.clearTrolls like the others.
    internal static void MarkMade(ZDOID id)
    {
        Made.Add(id);
    }

    internal static bool MadeByTest(ZDOID id)
    {
        return Made.Contains(id);
    }

    internal static GameObject SpawnTrollAt(Vector3 position)
    {
        GameObject prefab = ZNetScene.instance.GetPrefab(TrollTaming.TrollPrefab);
        if (prefab == null)
        {
            throw new InvalidOperationException("Troll prefab missing");
        }

        GameObject go = Object.Instantiate(prefab, position, Quaternion.identity);
        Tameable tame = go.GetComponent<Tameable>();
        if (tame == null)
        {
            throw new InvalidOperationException("the troll has no Tameable (taming not installed)");
        }

        AccessTools.Method(typeof(Tameable), "Tame").Invoke(tame, null);
        Character c = go.GetComponent<Character>();
        if (!TrollTaming.SetOwner(c, Player.m_localPlayer))
        {
            throw new InvalidOperationException("owner not set");
        }

        ZNetView mv = go.GetComponent<ZNetView>();
        if (mv != null && mv.IsValid())
        {
            Made.Add(mv.GetZDO().m_uid);
        }

        return go;
    }

    /// A tamed troll `dx`,`dz` metres from the player, set on the ground there (far spawns: the player's own height may
    /// be far from the ground at that place).
    [TestHook("stt.spawnTrollFar")]
    internal static GameObject SpawnTrollFar(float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        at.y = ZoneSystem.instance.GetGroundHeight(at) + HalfMetre;
        return SpawnTrollAt(at);
    }

    /// Moves a troll `dx`,`dz` metres from the player onto the ground there (a troll made far away is removed by the
    /// game at once; one that is moved there is kept by TrollZones, like a real one).
    [TestHook("stt.moveTrollFar")]
    internal static string MoveTrollFar(GameObject troll, float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        at.y = ZoneSystem.instance.GetGroundHeight(at) + HalfMetre;
        troll.transform.position = at;
        return at.ToString("F0", CultureInfo.InvariantCulture);
    }

    [TestHook("stt.moveTroll")]
    internal static string MoveTroll(GameObject troll, Vector3 position)
    {
        if (troll == null)
        {
            throw new InvalidOperationException("no troll");
        }

        troll.transform.position = position;
        return position.ToString("F0", CultureInfo.InvariantCulture);
    }
}
