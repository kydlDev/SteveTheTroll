// CensusTestHooks.cs - Test hooks: wild trolls, their census and the spawn boost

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

/// <summary>Test hooks: wild trolls, their census and the spawn boost.</summary>
internal static class CensusTestHooks
{
    private const float AboveGround = 0.3f;

    /// A WILD troll `dx`,`dz` m from the player (in front), remembered as test-made so stt.clearTrolls /
    /// stt.clearTrollZdos remove it. Expected outcome: the troll.
    [TestHook("stt.spawnWildTroll")]
    internal static GameObject SpawnWildTroll(float dx, float dz)
    {
        Player p = Player.m_localPlayer;
        Vector3 at = p.transform.position + new Vector3(dx, 0f, dz);
        at.y = ZoneSystem.instance.GetGroundHeight(at) + AboveGround;
        GameObject go = Object.Instantiate(ZNetScene.instance.GetPrefab(TrollTaming.TrollPrefab), at,
            Quaternion.identity);
        ZNetView v = go.GetComponent<ZNetView>();
        if (v != null && v.IsValid())
        {
            SpawnTestHooks.MarkMade(v.GetZDO().m_uid);
        }

        ModLog.Info("CensusTestHooks: wild troll spawned at " + at.ToString("F0", CultureInfo.InvariantCulture) + " (" +
                    new Vector2(dx, dz).magnitude.ToString("F1", CultureInfo.InvariantCulture) + " m from the player)");
        return go;
    }

    [TestHook("stt.isTamed")]
    internal static bool IsTamed(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        return c != null && c.IsTamed();
    }

    /// Removes every troll ZDO within `radius` of the bed (custom spawn point) that is wild or test-made - loaded or
    /// not (the census counts unloaded ones too). Tamed trolls a test did not make are kept. Expected outcome: how many
    /// were removed.
    [TestHook("stt.clearTrollZdos")]
    internal static int ClearTrollZdos(float radius)
    {
        Vector3 bed = Game.instance.GetPlayerProfile().GetCustomSpawnPoint();
        var all = new List<ZDO>();
        int index = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, all, ref index);
        } while (!scanDone);

        int n = 0;
        int kept = 0;
        foreach (ZDO z in all)
        {
            Vector3 d = z.GetPosition() - bed;
            d.y = 0f;
            if (d.magnitude > radius)
            {
                continue;
            }

            if (z.GetBool(ZDOVars.s_tamed) && !SpawnTestHooks.MadeByTest(z.m_uid))
            {
                kept++;
                continue;
            }

            ZNetView v = ZNetScene.instance.FindInstance(z);
            if (v != null)
            {
                v.ClaimOwnership();
                ZNetScene.instance.Destroy(v.gameObject);
            }
            else
            {
                z.SetOwner(ZDOMan.GetSessionID());
                ZDOMan.instance.DestroyZDO(z);
            }

            n++;
        }

        ModLog.Info("CensusTestHooks: " + n + " troll ZDO(s) within "
            + radius.ToString("F0", CultureInfo.InvariantCulture) + " m of the bed removed, " +
                    kept + " tamed troll(s) of the player kept");
        return n;
    }

    /// TrollCensus: trolls within the bed radius at the last count + spawned since (-1 = not counted yet).
    [TestHook("stt.censusCount")]
    internal static int CensusCount()
    {
        return TrollCensus.Count;
    }

    /// Runs the mod's real spawn decision (TrollSpawnBoost.SpawnList prefix) on the nearest loaded SpawnSystem's lists,
    /// reads what it did to the game's Troll entry and puts the entry back (the finalizer). Expected outcome: "vanilla"
    /// (no boost), "boosted max N" or "full (census N)".
    [TestHook("stt.spawnBoostDecision")]
    internal static string SpawnBoostDecision()
    {
        Player p = Player.m_localPlayer;
        SpawnSystem best = Object.FindObjectsByType<SpawnSystem>(FindObjectsSortMode.None)
            .OrderBy(s => Vector3.Distance(s.transform.position, p.transform.position)).FirstOrDefault();
        if (best == null)
        {
            return "no spawn system loaded";
        }

        List<SpawnSystem.SpawnData> spawners = best.m_spawnLists.SelectMany(l => l.m_spawners).ToList();
        SpawnSystem.SpawnData troll = spawners.Find(IsTrollEntry);
        if (troll == null)
        {
            return "no troll entry";
        }

        float chance = troll.m_spawnChance;
        int max = troll.m_maxSpawned;
        string result;
        try
        {
            TrollSpawnBoost.SpawnList.Prefix(best, spawners, false);
            result = "vanilla";
            if (troll.m_spawnChance <= 0f && chance > 0f)
            {
                result = "full (census " + TrollCensus.Count + ")";
            }
            else if (troll.m_maxSpawned != max || !Mathf.Approximately(troll.m_spawnChance, chance))
            {
                result = "boosted max " + troll.m_maxSpawned + " (census " + TrollCensus.Count + ")";
            }
            else
            {
                // nothing else to do for this case
            }
        }
        finally
        {
            TrollSpawnBoost.SpawnList.Finalizer();
        }

        bool restored = Mathf.Approximately(troll.m_spawnChance, chance) && troll.m_maxSpawned == max;
        ModLog.Info("CensusTestHooks: spawn decision of the zone at "
            + best.transform.position.ToString("F0", CultureInfo.InvariantCulture) + " - " +
                    result + ", living tamed trolls " + TrollRegistry.LivingCount() +
                    ", game values restored " + restored);
        return restored ? result : result + " - NOT RESTORED";
    }

    internal static bool IsTrollEntry(SpawnSystem.SpawnData s)
    {
        bool troll = s != null && s.m_enabled && s.m_prefab != null && s.m_prefab.name == TrollTaming.TrollPrefab;
        return RuleLog.Decision("CensusTestHooks.IsTrollEntry", troll);
    }
}
