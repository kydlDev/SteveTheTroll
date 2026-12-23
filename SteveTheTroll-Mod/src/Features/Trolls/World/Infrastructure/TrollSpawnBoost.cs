// TrollSpawnBoost.cs - D-042 / D-084: within SpawnBedRadius (500 m) of the local slipper wearer's bed (cap 2 ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

/// <summary>
///     D-042 / D-084: within SpawnBedRadius (500 m) of the local slipper wearer's bed (cap 2 with the slippers and 0-1
///     tamed trolls, 6 with the set and up to 5; TamingRules.SpawnCap), its Troll spawn entries try every
///     SpawnBoostSeconds with 100 % chance, day and night (D-059, TamingRules) and the trolls spawned that way get the
///     game's "Log" item set (the troll's random sets: 2x Unarmed, 1x Log); D-121: with the set power 50 % of them get
///     "Unarmed" instead. Runs where the game spawns: the owner of the zone's SpawnSystem. The SpawnData values are
///     changed only for the duration of SpawnSystem.UpdateSpawnList and put back in a finalizer.
/// </summary>
internal static partial class TrollSpawnBoost
{
    private const string LogSet = "Log";
    private const float PendingSeconds = 10f;
    private const float PendingMatchMetres = 3f;

    /// D-063: the item set a troll must keep, saved in its ZDO ("Log" = Steve's club). The game picks the set again on
    /// every load from the troll's seed; a set we forced (boosted spawn) or a tamed Steve lost its log after leaving
    /// the loaded area (TEST-027).
    internal const string SetKey = "stt_set";

    private static readonly List<Saved> Changed = new();
    private static readonly List<KeyValuePair<Vector3, float>> Pending = new();
    private static bool _active;
    private static bool _loggedEntry;

    private static float _nextLog;
    private static Vector3 _bed;
    private static int _ringRejects;
    private static int _ringOk;

    /// D-094: every land biome (not the ocean) - boosted trolls spawn wherever the bed is; the ring around the bed
    /// decides where.
    private static readonly Heightmap.Biome AnyLand = LandBiomes();

    private static Heightmap.Biome LandBiomes()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSpawnBoost.LandBiomes: entered (tick {Environment.TickCount})");
        }

        int mask = 0;
        foreach (Heightmap.Biome b in Enum.GetValues(typeof(Heightmap.Biome)))
        {
            if (b != Heightmap.Biome.None && b != Heightmap.Biome.Ocean && (int)b > 0 && ((int)b & ((int)b - 1)) == 0)
            {
                mask |= (int)b; // single flags only
            }
        }

        var landBiomes = (Heightmap.Biome)mask;
        if (RuleLog.IsOn() && RuleLog.Due("TrollSpawnBoost.LandBiomes:69", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSpawnBoost.LandBiomes:69", RuleLog.StatusSeconds,
                $"TrollSpawnBoost.LandBiomes: returns {landBiomes}");
        }

        return landBiomes;
    }

    /// D-084 (user: 500 m around the bed - 2 with the slippers and 0 or 1 tamed troll, 6 with the whole set and up to 5
    /// tamed trolls, outside that the game's own rates): the local wearer when this zone is within SpawnBedRadius of
    /// its bed, with the cap for the zone. Expected outcome: that wearer (cap 2 / 6), or null (cap 0 = vanilla). Only
    /// the local player's bed is known here (multiplayer: each player's own client boosts the zones it runs).
    private static Player BoostingWearer(Vector3 zone, out int cap, out string why)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollSpawnBoost.BoostingWearer", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSpawnBoost.BoostingWearer", RuleLog.StatusSeconds, $"TrollSpawnBoost.BoostingWearer(zone={zone})");
        }

        cap = 0;
        why = "";
        Player p = Player.m_localPlayer;
        Player boostingWearer = null;
        if (p == null || p.IsDead() || !TrollTaming.Wears(p))
        {
            why = "no local slipper wearer";
        }
        else
        {
            boostingWearer = WithBed(p, zone, out cap, out why);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSpawnBoost.BoostingWearer:103", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSpawnBoost.BoostingWearer:103", RuleLog.StatusSeconds,
                $"TrollSpawnBoost.BoostingWearer: returns {boostingWearer} - why {why}");
        }

        return boostingWearer;
    }

    // The wearer's bed decides: the spawn cap for this zone (TamingRules.SpawnCap). Expected outcome: the wearer when
    // the cap is above 0, else null; `why` says what was measured.
    private static Player WithBed(Player p, Vector3 zone, out int cap, out string why)
    {
        cap = 0;
        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        Player result = null;
        if (profile == null || !profile.HaveCustomSpawnPoint())
        {
            why = "no bed";
        }
        else
        {
            Vector3 bed = profile.GetCustomSpawnPoint();
            _bed = bed;
            Vector3 flat = zone - bed;
            flat.y = 0f;
            bool set = TrollTaming.TrollLimit(p) > 1;
            int tamed = TrollRegistry.LivingCount();
            cap = TamingRules.SpawnCap(true, set, tamed, flat.magnitude, ModSettings.SpawnBedRadius.Value);
            why = "bed " + flat.magnitude.ToString("0", CultureInfo.InvariantCulture) + " m (radius " + ModSettings.SpawnBedRadius.Value + "), set " +
                  set + ", tamed " + tamed;
            result = cap > 0 ? p : null;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSpawnBoost.WithBed:137", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSpawnBoost.WithBed:137", RuleLog.StatusSeconds,
                $"TrollSpawnBoost.WithBed: returns {result} - cap {cap}, why {why}");
        }

        return result;
    }

    /// At taming: remember the troll's set (a troll_log item -> "Log"). Expected outcome: the stored set name ("" =
    /// nothing stored).
    internal static string Remember(Character troll)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollSpawnBoost.Remember", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSpawnBoost.Remember", RuleLog.StatusSeconds, $"TrollSpawnBoost.Remember(troll={troll})");
        }

        var h = troll as Humanoid;
        ZDO zdo = TrollTaming.Zdo(troll);
        if (h == null || zdo == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollSpawnBoost.Remember:160", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollSpawnBoost.Remember:160", RuleLog.StatusSeconds,
                    $"TrollSpawnBoost.Remember: returns \"\" - inputs (troll={troll})");
            }

            return "";
        }

        bool log = false;
        foreach (ItemDrop.ItemData it in h.GetInventory().GetAllItems())
        {
            if (it.m_dropPrefab != null && it.m_dropPrefab.name.StartsWith("troll_log", StringComparison.Ordinal))
            {
                log = true;
            }
        }

        if (log)
        {
            zdo.Set(SetKey, LogSet);
        }

        string rememberResult = log ? LogSet : "";
        if (RuleLog.IsOn() && RuleLog.Due("TrollSpawnBoost.Remember:186", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSpawnBoost.Remember:186", RuleLog.StatusSeconds,
                $"TrollSpawnBoost.Remember: returns {rememberResult}");
        }

        return rememberResult;
    }

    // The game's values of one boosted entry, put back in the finalizer.
    private sealed class Saved
    {
        internal Heightmap.BiomeArea Area;
        internal Heightmap.Biome Biome;
        internal SpawnSystem.SpawnData Data;
        internal bool Day;
        internal bool Night;
        internal float Interval;
        internal float Chance;
        internal int Max;
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWorldPatches.cs, TrollSpawnBoost_SpawnList (MIGRATION_DECISIONS A5)
    internal static class SpawnList
    {
        private const float LogPause = 30f;

        internal static void Prefix(SpawnSystem __instance, List<SpawnSystem.SpawnData> spawners, bool eventSpawners)
        {
            Changed.Clear();
            _active = false;
            bool eligible = ModSettings.On && !eventSpawners && spawners != null &&
                            ModSettings.SpawnBoostSeconds.Value > 0f && HasTroll(spawners);
            if (eligible)
            {
                BoostZone(__instance, spawners);
            }

            if (RuleLog.IsOn() && RuleLog.Due("SpawnList.Prefix:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SpawnList.Prefix:0", RuleLog.StatusSeconds,
                    $"SpawnList.Prefix: done - inputs (__instance={__instance}, " +
                    $"spawners={spawners}, eventSpawners={eventSpawners}, eligible={eligible})");
            }
        }

        // Is the entry an enabled troll spawn?
        private static bool IsTrollEntry(SpawnSystem.SpawnData s)
        {
            bool yes = s != null && s.m_enabled && s.m_prefab != null && s.m_prefab.name == TrollTaming.TrollPrefab;
            if (RuleLog.IsOn() && RuleLog.Due("SpawnList.IsTrollEntry:232", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SpawnList.IsTrollEntry:232", RuleLog.StatusSeconds,
                    $"SpawnList.IsTrollEntry: returns {yes} - inputs (s={s})");
            }

            return yes;
        }

        private static bool HasTroll(List<SpawnSystem.SpawnData> spawners)
        {
            bool has = false;
            foreach (SpawnSystem.SpawnData s in spawners)
            {
                has = has || IsTrollEntry(s);
            }

            if (RuleLog.IsOn() && RuleLog.Due("SpawnList.HasTroll:248", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SpawnList.HasTroll:248", RuleLog.StatusSeconds,
                    $"SpawnList.HasTroll: returns {has} - inputs (spawners={spawners.Count})");
            }

            return has;
        }

        // A zone with a troll entry near a boosting wearer: boosts each troll entry (or shuts them off when the troll
        // cap around the bed is reached). D-085: the cap counts EVERY troll within the bed radius (TrollCensus), not
        // only the ones near this spawn zone; not counted yet (< 0): the game's own rates.
        private static void BoostZone(SpawnSystem zone, List<SpawnSystem.SpawnData> spawners)
        {
            int cap;
            string why;
            Player wearer = BoostingWearer(zone.transform.position, out cap, out why);
            int count = TrollCensus.Count;
            if (wearer != null && count >= 0)
            {
                bool full = !TamingRules.SpawnAllowed(count, cap);
                float f = ModSettings.SpawnBoostSeconds.Value;
                foreach (SpawnSystem.SpawnData s in spawners)
                {
                    if (IsTrollEntry(s))
                    {
                        BoostEntry(s, cap, full, f);
                    }
                }

                _active = Changed.Count > 0 && !full;
                LogZone(zone, wearer, why, cap, count, full);
            }

            if (RuleLog.IsOn() && RuleLog.Due("SpawnList.BoostZone:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SpawnList.BoostZone:0", RuleLog.StatusSeconds,
                    $"SpawnList.BoostZone: done - inputs (zone={zone}, cap={cap}, count={count})");
            }
        }

        // Remembers the entry's own values (to put back), then boosts it, or switches it off when the cap is reached.
        private static void BoostEntry(SpawnSystem.SpawnData s, int cap, bool full, float f)
        {
            if (!_loggedEntry)
            {
                _loggedEntry = true;
                ModLog.Info("TrollSpawnBoost: the game's troll entry: biome " + s.m_biome + " / area " +
                            s.m_biomeArea + ", interval " + s.m_spawnInterval + " s, chance " + s.m_spawnChance +
                            " %, max spawned " + s.m_maxSpawned
                            + ", day " + s.m_spawnAtDay + " / night " + s.m_spawnAtNight + ", global key '" +
                            s.m_requiredGlobalKey + "', environments " +
                            (s.m_requiredEnvironments != null ? s.m_requiredEnvironments.Count : 0)
                            + ", spawn distance " + s.m_spawnDistance + " m, radius " + s.m_spawnRadiusMin +
                            " .. " + s.m_spawnRadiusMax + " m, in forest " + s.m_inForest + " / outside " +
                            s.m_outsideForest);
            }

            Changed.Add(new Saved
            {
                Data = s,
                Interval = s.m_spawnInterval,
                Chance = s.m_spawnChance,
                Day = s.m_spawnAtDay,
                Night = s.m_spawnAtNight,
                Max = s.m_maxSpawned,
                Biome = s.m_biome,
                Area = s.m_biomeArea
            });
            // D-077 (TEST-032: no troll spawned with the set): the game counts the wearer's tamed trolls nearby against
            // max spawned (1)
            if (full)
            {
                s.m_spawnChance = 0f; // D-085: cap reached around the bed - no troll spawns here
            }
            else
            {
                s.m_maxSpawned = cap; // D-084: 2 / 6 around the bed
                s.m_spawnInterval = TamingRules.BoostedInterval(s.m_spawnInterval, f);
                s.m_spawnChance = TamingRules.BoostedChance(s.m_spawnChance, f);
                s.m_spawnAtDay = true;
                s.m_spawnAtNight = true;
                s.m_biome = AnyLand;
                s.m_biomeArea = Heightmap.BiomeArea.Everything; // D-094: any land biome, the ring decides (SpawnRing)
            }

            if (RuleLog.IsOn() && RuleLog.Due("SpawnList.BoostEntry:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SpawnList.BoostEntry:0", RuleLog.StatusSeconds,
                    $"SpawnList.BoostEntry: done - inputs (s={s}, cap={cap}, full={full}, f={f})");
            }
        }

        private static void LogZone(SpawnSystem zone, Player wearer, string why, int cap, int count, bool full)
        {
            if (Time.time >= _nextLog && Changed.Count > 0)
            {
                _nextLog = Time.time + LogPause;
                ModLog.Verbose("TrollSpawnBoost: zone at " + zone.transform.position.ToString("F0", CultureInfo.InvariantCulture) +
                               ", wearer " + wearer.GetPlayerName() + " (" + why + ", cap " + cap +
                               ", trolls around the bed " + count + (full ? " - FULL, no troll spawns" : "") + "): "
                               + Changed.Count + " troll entr(y/ies) boosted (first: interval " + Changed[0].Interval +
                               " -> " + Changed[0].Data.m_spawnInterval + " s, chance "
                               + Changed[0].Chance + " -> " + Changed[0].Data.m_spawnChance + " %, max spawned " +
                               Changed[0].Max + " -> " + Changed[0].Data.m_maxSpawned + ", day and night)");
            }

            if (RuleLog.IsOn() && RuleLog.Due("SpawnList.LogZone:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SpawnList.LogZone:0", RuleLog.StatusSeconds,
                    $"SpawnList.LogZone: done - inputs (zone={zone}, cap={cap}, count={count}, full={full})");
            }
        }

        internal static void Finalizer()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"SpawnList.Finalizer: entered (tick {Environment.TickCount})");
            }

            foreach (Saved c in Changed)
            {
                c.Data.m_spawnInterval = c.Interval;
                c.Data.m_spawnChance = c.Chance;
                c.Data.m_spawnAtDay = c.Day;
                c.Data.m_spawnAtNight = c.Night;
                c.Data.m_maxSpawned = c.Max;
                c.Data.m_biome = c.Biome;
                c.Data.m_biomeArea = c.Area;
            }

            Changed.Clear();
            _active = false;
        }
    }

    /// D-094 (user: "yes, but not closer than 200m, don't want them to come ruining my house"): while the boost runs, a
    /// troll spawn point must lie SpawnBedMinRadius .. SpawnBedRadius (200 .. 500 m) from the bed, flat. The game picks
    /// points 40 - 80 m from a player, so trolls appear while the wearer is out in that ring (or near it), never next
    /// to the house.
    // Harmony hook: src/Integrations/Harmony/TrollsWorldPatches.cs, TrollSpawnBoost_SpawnRing (MIGRATION_DECISIONS A5)
    internal static class SpawnRing
    {
        private const int LogEveryRejects = 50;

        internal static void Postfix(SpawnSystem.SpawnData spawn, ref Vector3 spawnPoint, ref bool __result)
        {
            if (!__result || !_active || spawn == null || spawn.m_prefab == null ||
                spawn.m_prefab.name != TrollTaming.TrollPrefab)
            {
                if (RuleLog.IsOn() && RuleLog.Due("SpawnRing.Postfix:396", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("SpawnRing.Postfix:396", RuleLog.StatusSeconds,
                        $"SpawnRing.Postfix: returns - inputs (spawn={spawn}, " +
                        $"spawnPoint={spawnPoint}, __result={__result})");
                }

                return;
            }

            Vector3 flat = spawnPoint - _bed;
            flat.y = 0f;
            if (TamingRules.InSpawnRing(flat.magnitude, ModSettings.SpawnBedMinRadius.Value,
                    ModSettings.SpawnBedRadius.Value))
            {
                _ringOk++;
                if (RuleLog.IsOn() && RuleLog.Due("SpawnRing.Postfix:414", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("SpawnRing.Postfix:414", RuleLog.StatusSeconds,
                        $"SpawnRing.Postfix: returns - inputs (spawn={spawn}, " +
                        $"spawnPoint={spawnPoint}, __result={__result})");
                }

                return;
            }

            __result = false;
            _ringRejects++;
            if (_ringRejects % LogEveryRejects == 1)
            {
                ModLog.Verbose("TrollSpawnBoost: spawn point " + spawnPoint.ToString("F0", CultureInfo.InvariantCulture) + " is " +
                               flat.magnitude.ToString("0", CultureInfo.InvariantCulture) + " m from the bed - outside "
                               + ModSettings.SpawnBedMinRadius.Value.ToString("0", CultureInfo.InvariantCulture) + " .. " +
                               ModSettings.SpawnBedRadius.Value.ToString("0", CultureInfo.InvariantCulture) + " m (" + _ringRejects + " rejected, " +
                               _ringOk + " good so far)");
            }
        }
    }

    // A boosted troll spawn: remember where, so Humanoid.GiveDefaultItems of that new troll picks the Log set. Harmony
    // hook: src/Integrations/Harmony/TrollsWorldPatches.cs, TrollSpawnBoost_SpawnOne (MIGRATION_DECISIONS A5)
    internal static class SpawnOne
    {
        internal static void Prefix(SpawnSystem.SpawnData critter, Vector3 spawnPoint)
        {
            if (!_active || critter == null || critter.m_prefab == null ||
                critter.m_prefab.name != TrollTaming.TrollPrefab)
            {
                if (RuleLog.IsOn() && RuleLog.Due("SpawnOne.Prefix:447", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("SpawnOne.Prefix:447", RuleLog.StatusSeconds,
                        $"SpawnOne.Prefix: returns - inputs (critter={critter}, " +
                        $"spawnPoint={spawnPoint})");
                }

                return;
            }

            Pending.Add(new KeyValuePair<Vector3, float>(spawnPoint, Time.time));
            TrollCensus.Spawned(); // D-085: counted at once (bursts)
            ModLog.Info("TrollSpawnBoost: boosted troll spawn at " + spawnPoint.ToString("F0", CultureInfo.InvariantCulture) + " in " +
                        (WorldGenerator.instance != null
                            ? WorldGenerator.instance.GetBiome(spawnPoint).ToString()
                            : "?") + " (item set picked when it gets its items)");
        }
    }
}
