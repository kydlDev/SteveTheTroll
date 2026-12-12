using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

/// <summary>
///     D-042 / D-084: within SpawnBedRadius (500 m) of the local slipper wearer's bed (cap 2 with the slippers and 0-1
///     tamed trolls, 6 with the set and up to 5; TamingRules.SpawnCap), its Troll spawn entries try every
///     SpawnBoostSeconds with 100 % chance, day and night (D-059, TamingRules) and the trolls spawned that way get the
///     game's "Log" item set (the troll's random sets: 2x Unarmed, 1x Log); D-121: with the set power 50 % of them get
///     "Unarmed" instead. Runs where the game spawns: the owner of the zone's SpawnSystem. The SpawnData values are
///     changed only for the duration of SpawnSystem.UpdateSpawnList and put back in a finalizer.
/// </summary>
internal static class TrollSpawnBoost
{
    private const string LogSet = "Log";
    private const float PendingSeconds = 10f, PendingMatchMetres = 3f;

    /// D-063: the item set a troll must keep, saved in its ZDO ("Log" = Steve's club). The game picks the set again on
    /// every load from the troll's seed; a set we forced (boosted spawn) or a tamed Steve lost its log after leaving
    /// the loaded area (TEST-027).
    internal const string SetKey = "stt_set";

    private static readonly List<Saved> Changed = new();
    private static readonly List<KeyValuePair<Vector3, float>> Pending = new();
    private static bool _active, _loggedEntry;

    private static float _nextLog;
    private static Vector3 _bed;
    private static int _ringRejects, _ringOk;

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

        {
            var landBiomes = (Heightmap.Biome)mask;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost.LandBiomes:69", 2d))
            {
                ModLog.Every("TrollSpawnBoost.LandBiomes:57", 2d,
                    $"TrollSpawnBoost.LandBiomes: returns {landBiomes} (line 69)");
            }

            return landBiomes;
        }
    }

    /// D-084 (user: 500 m around the bed - 2 with the slippers and 0 or 1 tamed troll, 6 with the whole set and up to 5
    /// tamed trolls, outside that the game's own rates): the local wearer when this zone is within SpawnBedRadius of
    /// its bed, with the cap for the zone. Expected outcome: that wearer (cap 2 / 6), or null (cap 0 = vanilla). Only
    /// the local player's bed is known here (multiplayer: each player's own client boosts the zones it runs).
    private static Player BoostingWearer(Vector3 zone, out int cap, out string why)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost.BoostingWearer", 2d))
        {
            ModLog.Every("TrollSpawnBoost.BoostingWearer", 2d, $"TrollSpawnBoost.BoostingWearer(zone={zone})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost.BoostingWearer:103", 2d))
        {
            ModLog.Every("TrollSpawnBoost.BoostingWearer:0", 2d,
                $"TrollSpawnBoost.BoostingWearer: returns {boostingWearer} (line 103) - why {why}");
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
            why = "bed " + flat.magnitude.ToString("0") + " m (radius " + ModSettings.SpawnBedRadius.Value + "), set " +
                  set + ", tamed " + tamed;
            result = cap > 0 ? p : null;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost.WithBed:137", 2d))
        {
            ModLog.Every("TrollSpawnBoost.WithBed:0", 2d,
                $"TrollSpawnBoost.WithBed: returns {result} (line 137) - cap {cap}, why {why}");
        }

        return result;
    }

    /// At taming: remember the troll's set (a troll_log item -> "Log"). Expected outcome: the stored set name ("" =
    /// nothing stored).
    internal static string Remember(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost.Remember", 2d))
        {
            ModLog.Every("TrollSpawnBoost.Remember", 2d, $"TrollSpawnBoost.Remember(troll={troll})");
        }

        var h = troll as Humanoid;
        ZDO zdo = TrollTaming.Zdo(troll);
        if (h == null || zdo == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost.Remember:160", 2d))
                {
                    ModLog.Every("TrollSpawnBoost.Remember:103", 2d,
                        $"TrollSpawnBoost.Remember: returns \"\" (line 160) - inputs (troll={troll})");
                }

                return "";
            }
        }

        bool log = false;
        foreach (ItemDrop.ItemData it in h.GetInventory().GetAllItems())
        {
            if (it.m_dropPrefab != null && it.m_dropPrefab.name.StartsWith("troll_log"))
            {
                log = true;
            }
        }

        if (log)
        {
            zdo.Set(SetKey, LogSet);
        }

        {
            string rememberResult = log ? LogSet : "";
            if (RuleLog.IsOn() && ModLog.IsDue("TrollSpawnBoost.Remember:186", 2d))
            {
                ModLog.Every("TrollSpawnBoost.Remember:120", 2d,
                    $"TrollSpawnBoost.Remember: returns {rememberResult} (line 186)");
            }

            return rememberResult;
        }
    }

    // The game's values of one boosted entry, put back in the finalizer.
    private sealed class Saved
    {
        internal Heightmap.BiomeArea Area;
        internal Heightmap.Biome Biome;
        internal SpawnSystem.SpawnData Data;
        internal bool Day, Night;
        internal float Interval, Chance;
        internal int Max;
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWorldPatches.cs, TrollSpawnBoost_SpawnList (MIGRATION_DECISIONS A5)
    internal static class SpawnList
    {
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

            if (RuleLog.IsOn() && ModLog.IsDue("SpawnList.Prefix:0", 2d))
            {
                ModLog.Every("SpawnList.Prefix:0", 2d,
                    $"SpawnList.Prefix: done - inputs (__instance={__instance}, " +
                    $"spawners={spawners}, eventSpawners={eventSpawners}, eligible={eligible})");
            }
        }

        // Is the entry an enabled troll spawn?
        private static bool IsTrollEntry(SpawnSystem.SpawnData s)
        {
            bool yes = s != null && s.m_enabled && s.m_prefab != null && s.m_prefab.name == TrollTaming.TrollPrefab;
            if (RuleLog.IsOn() && ModLog.IsDue("SpawnList.IsTrollEntry:232", 2d))
            {
                ModLog.Every("SpawnList.IsTrollEntry:232", 2d, $"SpawnList.IsTrollEntry: returns {yes} (line 232) - inputs (s={s})");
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

            if (RuleLog.IsOn() && ModLog.IsDue("SpawnList.HasTroll:248", 2d))
            {
                ModLog.Every("SpawnList.HasTroll:248", 2d, $"SpawnList.HasTroll: returns {has} (line 248) - inputs (spawners={spawners.Count})");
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

            if (RuleLog.IsOn() && ModLog.IsDue("SpawnList.BoostZone:0", 2d))
            {
                ModLog.Every("SpawnList.BoostZone:0", 2d, $"SpawnList.BoostZone: done - inputs (zone={zone}, cap={cap}, count={count})");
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
            // D-077 (TEST-032: no troll spawned with the set): the game counts the wearer's tamed trolls nearby
            // against max spawned (1)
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

            if (RuleLog.IsOn() && ModLog.IsDue("SpawnList.BoostEntry:0", 2d))
            {
                ModLog.Every("SpawnList.BoostEntry:0", 2d, $"SpawnList.BoostEntry: done - inputs (s={s}, cap={cap}, full={full}, f={f})");
            }
        }

        private static void LogZone(SpawnSystem zone, Player wearer, string why, int cap, int count, bool full)
        {
            if (Time.time >= _nextLog && Changed.Count > 0)
            {
                _nextLog = Time.time + 30f;
                ModLog.Verbose("TrollSpawnBoost: zone at " + zone.transform.position.ToString("F0") +
                               ", wearer " + wearer.GetPlayerName() + " (" + why + ", cap " + cap +
                               ", trolls around the bed " + count + (full ? " - FULL, no troll spawns" : "") + "): "
                               + Changed.Count + " troll entr(y/ies) boosted (first: interval " + Changed[0].Interval +
                               " -> " + Changed[0].Data.m_spawnInterval + " s, chance "
                               + Changed[0].Chance + " -> " + Changed[0].Data.m_spawnChance + " %, max spawned " +
                               Changed[0].Max + " -> " + Changed[0].Data.m_maxSpawned + ", day and night)");
            }

            if (RuleLog.IsOn() && ModLog.IsDue("SpawnList.LogZone:0", 2d))
            {
                ModLog.Every("SpawnList.LogZone:0", 2d, $"SpawnList.LogZone: done - inputs (zone={zone}, cap={cap}, count={count}, full={full})");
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
        internal static void Postfix(SpawnSystem.SpawnData spawn, ref Vector3 spawnPoint, ref bool __result)
        {
            if (!__result || !_active || spawn == null || spawn.m_prefab == null ||
                spawn.m_prefab.name != TrollTaming.TrollPrefab)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("SpawnRing.Postfix:396", 2d))
                    {
                        ModLog.Every("SpawnRing.Postfix:270", 2d,
                            $"SpawnRing.Postfix: returns (line 396) - inputs (spawn={spawn}, " +
                            $"spawnPoint={spawnPoint}, __result={__result})");
                    }

                    return;
                }
            }

            Vector3 flat = spawnPoint - _bed;
            flat.y = 0f;
            if (TamingRules.InSpawnRing(flat.magnitude, ModSettings.SpawnBedMinRadius.Value,
                    ModSettings.SpawnBedRadius.Value))
            {
                _ringOk++;
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("SpawnRing.Postfix:414", 2d))
                    {
                        ModLog.Every("SpawnRing.Postfix:279", 2d,
                            $"SpawnRing.Postfix: returns (line 414) - inputs (spawn={spawn}, " +
                            $"spawnPoint={spawnPoint}, __result={__result})");
                    }

                    return;
                }
            }

            __result = false;
            if (++_ringRejects % 50 == 1)
            {
                ModLog.Verbose("TrollSpawnBoost: spawn point " + spawnPoint.ToString("F0") + " is " +
                               flat.magnitude.ToString("0") + " m from the bed - outside "
                               + ModSettings.SpawnBedMinRadius.Value.ToString("0") + " .. " +
                               ModSettings.SpawnBedRadius.Value.ToString("0") + " m (" + _ringRejects + " rejected, " +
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
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("SpawnOne.Prefix:447", 2d))
                    {
                        ModLog.Every("SpawnOne.Prefix:303", 2d,
                            $"SpawnOne.Prefix: returns (line 447) - inputs (critter={critter}, " +
                            $"spawnPoint={spawnPoint})");
                    }

                    return;
                }
            }

            Pending.Add(new KeyValuePair<Vector3, float>(spawnPoint, Time.time));
            TrollCensus.Spawned(); // D-085: counted at once (bursts)
            ModLog.Info("TrollSpawnBoost: boosted troll spawn at " + spawnPoint.ToString("F0") + " in " +
                        (WorldGenerator.instance != null
                            ? WorldGenerator.instance.GetBiome(spawnPoint).ToString()
                            : "?") + " (item set picked when it gets its items)");
        }
    }

    // Harmony hook: src/Integrations/Harmony/TrollsWorldPatches.cs, TrollSpawnBoost_LogForBoosted (MIGRATION_DECISIONS
    // A5)
    internal static class LogForBoosted
    {
        internal static void Prefix(Humanoid __instance)
        {
            if (TrollTaming.IsTroll(__instance))
            {
                Apply(__instance);
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.Prefix:0", 2d))
            {
                ModLog.Every("LogForBoosted.Prefix:0", 2d, $"LogForBoosted.Prefix: done - inputs (__instance={__instance})");
            }
        }

        // Gives the troll its item set: the stored one, or the one of a boosted spawn; nothing when it has none.
        private static void Apply(Humanoid inst)
        {
            ZDO zdo = TrollTaming.Zdo(inst);
            string want = StoredSet(zdo);
            bool boosted = false;
            if (want.Length == 0)
            {
                want = TakePending(inst, out boosted);
            }

            if (want.Length > 0)
            {
                Restrict(inst, zdo, want, boosted);
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.Apply:0", 2d))
            {
                ModLog.Every("LogForBoosted.Apply:0", 2d, $"LogForBoosted.Apply: done - set '{want}', boosted {boosted} - inputs (inst={inst})");
            }
        }

        // The set stored in the ZDO; a Steve tamed before D-063 has none: his name says he had the log.
        private static string StoredSet(ZDO zdo)
        {
            string want = zdo != null ? zdo.GetString(SetKey) : "";
            if (want.Length == 0 && zdo != null && zdo.GetString(ZDOVars.s_tamedName).StartsWith("Steve"))
            {
                want = LogSet;
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.StoredSet:513", 2d))
            {
                ModLog.Every("LogForBoosted.StoredSet:513", 2d, $"LogForBoosted.StoredSet: returns '{want}' (line 513) - inputs (zdo={zdo})");
            }

            return want;
        }

        // A troll that spawned at a boosted spawn point takes the pending boost: its set ("" when none).
        private static string TakePending(Humanoid inst, out bool boosted)
        {
            string want = "";
            boosted = false;
            if (Pending.Count > 0)
            {
                Pending.RemoveAll(p => Time.time - p.Value > PendingSeconds);
                int hit = Pending.FindIndex(p =>
                    Vector3.Distance(p.Key, inst.transform.position) <= PendingMatchMetres);
                if (hit >= 0)
                {
                    Pending.RemoveAt(hit);
                    // D-121: no set power -> the club (Log); set power -> 50 % Unarmed / 50 % Log
                    bool setOn = Player.m_localPlayer != null && TrollTaming.TrollLimit(Player.m_localPlayer) > 1;
                    want = BreakRules.BoostedSet(setOn, Random.value);
                    boosted = true;
                    ModLog.Verbose("TrollSpawnBoost: boosted spawn, set power " + setOn + " -> item set " + want);
                }
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.TakePending:542", 2d))
            {
                ModLog.Every("LogForBoosted.TakePending:542", 2d, $"LogForBoosted.TakePending: returns '{want}' (line 542) - boosted {boosted} - inputs (inst={inst})");
            }

            return want;
        }

        // The troll keeps only the wanted item set (this instance only), remembers it in the ZDO and, for a boosted
        // spawn, gets its star level.
        private static void Restrict(Humanoid inst, ZDO zdo, string want, bool boosted)
        {
            Humanoid.ItemSet[] sets = inst.m_randomSets;
            Humanoid.ItemSet[] keep = sets != null
                ? Array.FindAll(sets, s => s != null && s.m_name == want)
                : new Humanoid.ItemSet[0];
            if (keep.Length == 0)
            {
                ModLog.Warn("TrollSpawnBoost: " + TrollTaming.Tag(inst) + " has no '" + want + "' item set (" +
                            (sets != null ? sets.Length : 0) + " set(s)) - spawns as usual");
            }
            else
            {
                inst.m_randomSets = keep; // the prefab keeps its array
                StoreSet(inst, zdo, want, boosted);
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.Restrict:0", 2d))
            {
                ModLog.Every("LogForBoosted.Restrict:0", 2d, $"LogForBoosted.Restrict: done - kept {keep.Length} set(s) - inputs (inst={inst}, want={want})");
            }
        }

        // The wanted set is stored in the ZDO and, for a boosted spawn, the troll gets its star level.
        private static void StoreSet(Humanoid inst, ZDO zdo, string want, bool boosted)
        {
            if (zdo != null && zdo.GetString(SetKey) != want &&
                (boosted || inst.GetComponent<ZNetView>().IsOwner()))
            {
                zdo.Set(SetKey, want);
            }

            if (boosted)
            {
                int stars = TamingRules.BoostedStars(Random.value); // D-068: 50 % none, 25 % one, 25 % two stars
                int before = inst.GetLevel();
                inst.SetLevel(stars + 1);
                ModLog.Info("TrollSpawnBoost: " + TrollTaming.Tag(inst) + " boosted spawn level " + before +
                            " -> " + (stars + 1) + " (" + stars + " star(s))");
            }

            ModLog.Info("TrollSpawnBoost: " + TrollTaming.Tag(inst) + " at " +
                        inst.transform.position.ToString("F0") + " gets the " + want + " set (" +
                        (boosted ? "boosted spawn" : "kept from its ZDO") + ")");
            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.StoreSet:0", 2d))
            {
                ModLog.Every("LogForBoosted.StoreSet:0", 2d, $"LogForBoosted.StoreSet: done - boosted {boosted} - inputs (inst={inst}, want={want})");
            }
        }
    }
}
