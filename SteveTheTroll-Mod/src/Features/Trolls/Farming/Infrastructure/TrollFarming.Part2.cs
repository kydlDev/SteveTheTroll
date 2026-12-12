using System;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>Part 2 of TrollFarming (split out so the class stays under the size limit).</summary>
internal static partial class TrollFarming
{
    private static bool FarYieldsItem(int hash, string item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.FarYieldsItem", 2d))
        {
            ModLog.Every("TrollFarming.FarYieldsItem", 2d, $"TrollFarming.FarYieldsItem(hash={hash}, item={item})");
        }

        long key = ((long)hash << 20) ^ item.GetStableHashCode();
        bool y;
        if (FarYields.TryGetValue(key, out y))
        {
            {
                bool farYieldsItem = y;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.FarYieldsItem:43", 2d))
                {
                    ModLog.Every("TrollFarming.FarYieldsItem:31", 2d,
                        $"TrollFarming.FarYieldsItem: returns {farYieldsItem} (line 43)");
                }

                return farYieldsItem;
            }
        }

        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(hash) : null;
        y = prefab != null && Yields(prefab, item);
        FarYields[key] = y;
        {
            bool farYieldsItemResult = y;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.FarYieldsItem:58", 2d))
            {
                ModLog.Every("TrollFarming.FarYieldsItem:37", 2d,
                    $"TrollFarming.FarYieldsItem: returns {farYieldsItemResult} (line 58)");
            }

            return farYieldsItemResult;
        }
    }

    /// Nearest farm source beyond `nearRange` and within `range` of `from` that yields a goal, the goals in priority
    /// order (the first goal that has any source wins). `skip` gets the source's position (no-hit area, hub leash,
    /// positions given up). Expected outcome: true with its position and the item it yields.
    internal static bool FindFar(Vector3 from, SearchRange band, int tier,
        IEnumerable<TrollFocus.Goal> goals, Func<Vector3, bool> skip, out Vector3 pos, out string item)
    {
        float range = band.Range, nearRange = band.NearRange;
        pos = Vector3.zero;
        item = "";
        bool found = false;
        ZDOMan man = ZDOMan.instance;
        if (man != null && ZNetScene.instance != null && FindObjectsMethod != null)
        {
            var gl = new List<TrollFocus.Goal>(goals);
            float[] bestD = new float[gl.Count];
            var bestP = new Vector3[gl.Count];
            for (int i = 0; i < bestD.Length; i++)
            {
                bestD[i] = float.MaxValue;
            }

            long t0 = Stopwatch.GetTimestamp();
            if (LoadFar(man, from, range))
            {
                int sources = ScanFar(from, band, tier, gl, skip, bestD, bestP);
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                LastFar = FarZdos.Count + " object(s) known, " + sources + " source(s) in " + nearRange.ToString("0") +
                          " .. " + range.ToString("0") + " m, " + ms.ToString("F1") + " ms";
                int win = FarWinner(bestD);
                if (win >= 0)
                {
                    pos = bestP[win];
                    item = gl[win].Item;
                    LastFar += ", best " + item + " " + Mathf.Sqrt(bestD[win]).ToString("F0") + " m away";
                    found = true;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.FindFar:106", 2d))
        {
            ModLog.Every("TrollFarming.FindFar:106", 2d, $"TrollFarming.FindFar: returns {found} (line 106) - inputs (from={from}, tier={tier}) - {LastFar}");
        }

        return found;
    }

    // Asks the game for the ZDOs of every zone within the range. Returns false (and says so once) when that fails.
    private static bool LoadFar(ZDOMan man, Vector3 from, float range)
    {
        bool ok = true;
        FarZdos.Clear();
        Vector2s zone = ZoneSystem.GetZone(from);
        int reachZones = Mathf.CeilToInt(range / ZoneSystem.c_ZoneSize);
        // The visited-sector set is HashSet<int> in some game versions and HashSet<ZoneSystem.SectorIndex> in others
        // (TEST-037 again, found by the lab): built from the method's own parameter type so it matches whichever game
        // runs.
        object visited = Activator.CreateInstance(FindObjectsMethod.GetParameters()[2].ParameterType);
        try
        {
            for (int zx = -reachZones; zx <= reachZones; zx++)
            {
                for (int zy = -reachZones; zy <= reachZones; zy++)
                {
                    FindObjectsMethod.Invoke(man,
                        new[] { new Vector2s((short)(zone.x + zx), (short)(zone.y + zy)), FarZdos, visited });
                }
            }
        }
        catch (Exception e)
        {
            Exception farError = e.InnerException ?? e;
            LastFar = $"FAILED: {farError.GetType().FullName}: {farError.Message}";
            if (!_farWarned)
            {
                _farWarned = true;
                ModLog.Warn("TrollFarming: the long-range search failed once and is skipped: " + LastFar);
            }

            FarZdos.Clear();
            ok = false;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.LoadFar:150", 2d))
        {
            ModLog.Every("TrollFarming.LoadFar:150", 2d, $"TrollFarming.LoadFar: returns {ok} (line 150) - inputs (from={from}, range={range})");
        }

        return ok;
    }

    // The nearest source for every goal within the band; returns how many sources were within it.
    private static int ScanFar(Vector3 from, SearchRange band, int tier, List<TrollFocus.Goal> gl,
        Func<Vector3, bool> skip, float[] bestD, Vector3[] bestP)
    {
        float range = band.Range, nearRange = band.NearRange;
        float r2 = range * range, n2 = nearRange * nearRange;
        bool skipYoung = ModSettings.FarmSkipYoung.Value;
        int sources = 0;
        foreach (ZDO z in FarZdos)
        {
            if (z != null)
            {
                Vector3 zp = z.GetPosition();
                float dx = zp.x - from.x, dz = zp.z - from.z, d2 = dx * dx + dz * dz;
                int hash = z.GetPrefab();
                if (d2 <= r2 && d2 > n2 && FarAccepts(FarOf(hash), tier, skipYoung))
                {
                    sources++;
                    OfferFar(gl, skip, bestD, bestP, d2, zp, hash);
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.ScanFar:181", 2d))
        {
            ModLog.Every("TrollFarming.ScanFar:181", 2d, $"TrollFarming.ScanFar: returns {sources} (line 181) - inputs (from={from}, range={range}, tier={tier})");
        }

        return sources;
    }

    // Is the far object a source this troll may farm (tier, young trees, the petrified Gammeltroll)?
    private static bool FarAccepts(FarInfo info, int tier, bool skipYoung)
    {
        bool ok = info.IsSource && info.NeedTier <= tier && !(info.IsYoung && skipYoung) &&
                  (ModSettings.GammeltrollOn || !BreakRules.PetrifiedGammeltroll(info.Name));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.FarAccepts:194", 2d))
        {
            ModLog.Every("TrollFarming.FarAccepts:194", 2d, $"TrollFarming.FarAccepts: returns {ok} (line 194) - inputs (tier={tier}, skipYoung={skipYoung})");
        }

        return ok;
    }

    // The source at `zp` becomes the best one of every goal that it yields and that it is nearer than the best so far.
    private static void OfferFar(List<TrollFocus.Goal> gl, Func<Vector3, bool> skip, float[] bestD, Vector3[] bestP,
        float d2, Vector3 zp, int hash)
    {
        FarInfo info = FarOf(hash);
        for (int i = 0; i < gl.Count; i++)
        {
            bool better = d2 < bestD[i] && FarYieldsItem(hash, gl[i].Item) && TrollFocus.SourceMatches(gl[i], info.Name) &&
                          !(skip != null && skip(zp));
            if (better)
            {
                bestD[i] = d2;
                bestP[i] = zp;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.OfferFar:0", 2d))
        {
            ModLog.Every("TrollFarming.OfferFar:0", 2d, $"TrollFarming.OfferFar: done - d2 {d2} - inputs (zp={zp}, hash={hash})");
        }
    }

    // The index of the first goal that found a source (-1 when none did).
    private static int FarWinner(float[] bestD)
    {
        int win = -1;
        for (int i = 0; i < bestD.Length; i++)
        {
            if (win < 0 && bestD[i] < float.MaxValue)
            {
                win = i;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.FarWinner:236", 2d))
        {
            ModLog.Every("TrollFarming.FarWinner:236", 2d, $"TrollFarming.FarWinner: returns {win} (line 236) - {bestD.Length} goal(s)");
        }

        return win;
    }

    // The source data of a networked object (null = not a farm source), cached per object.
    private static FarmSourceCache Source(ZNetView v)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Source", 2d))
        {
            ModLog.Every("TrollFarming.Source", 2d, $"TrollFarming.Source(v={v})");
        }

        int id = v.GetInstanceID();
        FarmSourceCache c;
        if (!Known.TryGetValue(id, out c))
        {
            c = Classify(v, id);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Source:259", 2d))
        {
            ModLog.Every("TrollFarming.Source:259", 2d, $"TrollFarming.Source: returns {c} (line 259) - inputs (v={v})");
        }

        return c;
    }

    // First sight of a source: tree, log, rock or other destructible gets a cache, anything else is remembered as null.
    private static FarmSourceCache Classify(ZNetView v, int id)
    {
        GameObject g = v.gameObject;
        bool tree = g.GetComponent<TreeBase>() != null, log = g.GetComponent<TreeLog>() != null;
        bool rock = g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null;
        bool other = !tree && !log && !rock && g.GetComponent<Destructible>() != null;
        if (Known.Count > 20000)
        {
            Known.Clear();
        }

        FarmSourceCache c = null;
        if (tree || log || rock || other)
        {
            c = g.GetComponent<FarmSourceCache>();
            if (c == null)
            {
                c = g.AddComponent<FarmSourceCache>();
            }

            c.Collider = Biggest(g);
            c.IsTree = tree;
            c.PrefabName = Utils.GetPrefabName(g);
            c.MinTier = MinTier(g);
            c.Young = !log && !rock && TamingRules.IsYoungGrowth(c.PrefabName);
            c.Tier = TamingRules.Tier(log, rock, tree, c.Collider != null ? c.Collider.bounds.size.y : 0f, MinOtherHeight);
        }

        Known[id] = c;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Classify:297", 2d))
        {
            ModLog.Every("TrollFarming.Classify:297", 2d, $"TrollFarming.Classify: returns {c} (line 297) - inputs (v={v})");
        }

        return c;
    }

    /// D-082 (TEST-035: Steve 4 circled a silver vein - the game said 'Minerock hit has no collider or invalid hit
    /// area'): for a MineRock5 (veins, big rocks) the nearest hit area that still has health, else null (then the
    /// source's biggest collider is used).
    internal static Collider LiveArea(GameObject source, Vector3 from)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.LiveArea", 2d))
        {
            ModLog.Every("TrollFarming.LiveArea", 2d, $"TrollFarming.LiveArea(source={source}, from={from})");
        }

        MineRock5 mr = source != null ? source.GetComponentInParent<MineRock5>() : null;
        var list = mr != null && HitAreas != null ? HitAreas.GetValue(mr) as IList : null;
        Collider best = null;
        if (list != null)
        {
            float bestD = float.MaxValue;
            foreach (object a in list)
            {
                Collider col = LiveCollider(a);
                if (col != null && (col.bounds.center - from).sqrMagnitude < bestD)
                {
                    bestD = (col.bounds.center - from).sqrMagnitude;
                    best = col;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.LiveArea:332", 2d))
        {
            ModLog.Every("TrollFarming.LiveArea:332", 2d, $"TrollFarming.LiveArea: returns {best} (line 332) - inputs (source={source}, from={from})");
        }

        return best;
    }

    // The collider of a rock's hit area when it is enabled and the area still has health; else null.
    private static Collider LiveCollider(object a)
    {
        Collider col = null;
        if (a != null)
        {
            Type t = a.GetType();
            FieldInfo colField = AccessTools.Field(t, "m_collider");
            FieldInfo hpField = AccessTools.Field(t, "m_health");
            Collider c = colField != null ? colField.GetValue(a) as Collider : null;
            float hp = hpField != null ? (float)hpField.GetValue(a) : 1f;
            if (c != null && c.enabled && hp > 0f)
            {
                col = c;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.LiveCollider:357", 2d))
        {
            ModLog.Every("TrollFarming.LiveCollider:357", 2d, $"TrollFarming.LiveCollider: returns {col} (line 357) - inputs (a={a})");
        }

        return col;
    }

    internal static Collider Biggest(GameObject g)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Biggest", 2d))
        {
            ModLog.Every("TrollFarming.Biggest", 2d, $"TrollFarming.Biggest(g={g})");
        }

        Collider best = null;
        float size = -1f;
        foreach (Collider col in g.GetComponentsInChildren<Collider>())
        {
            if (col == null || col.isTrigger)
            {
                continue;
            }

            float sz = col.bounds.size.sqrMagnitude;
            if (sz > size)
            {
                size = sz;
                best = col;
            }
        }

        {
            Collider biggestResult = best;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarming.Biggest:392", 2d))
            {
                ModLog.Every("TrollFarming.Biggest:265", 2d,
                    $"TrollFarming.Biggest: returns {biggestResult} (line 392)");
            }

            return biggestResult;
        }
    }

    /// D-084 performance: one farm-source candidate near a troll (gathered once per search, then filtered per goal /
    /// range).
    internal struct Candidate
    {
        internal GameObject G;
        internal FarmSourceCache Src;
        internal Vector3 Pos;
    }

    // ---- Long range (user 2026-10-31: "increase troll search for material (long range) at 500 m, keep the immediate
    // search at 20 m") ---- The loaded objects (Instances) only reach as far as the loaded area; beyond it the search
    // walks the game's ZDO list (every object this session knows about, in zones that need not be loaded) and returns
    // the POSITION of the nearest source: the troll walks there, the zone loads around it, and the normal search takes
    // over.
    internal struct FarInfo
    {
        internal bool IsSource, IsYoung;
        internal string Name;
        internal int NeedTier;
    }

    // Harmony hook: src/Integrations/Harmony/TrollsFarmingPatches.cs, TrollFarming_Steer (MIGRATION_DECISIONS A5)
    internal static class Steer
    {
        // D-048: a PREFIX now - while the troll farms, the game's AI step (idle wandering, the feeding animation, its
        // own attack timer) is skipped completely; it runs again when farming hands back (fight, follow order, nothing
        // to farm).
        internal static bool Prefix(MonsterAI __instance, float dt, ref bool __result)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix", 2d))
            {
                ModLog.Every("Steer.Prefix", 2d,
                    $"Steer.Prefix(__instance={__instance}, dt={dt}, __result={__result})");
            }

            if (__instance == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:441", 2d))
                    {
                        ModLog.Every("Steer.Prefix:296", 2d,
                            $"Steer.Prefix: returns true (line 441) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return true;
                }
            }

            // performance: this prefix runs for every creature's AI step; everything below (slam, rage, chase, guard,
            // hold, return, farmer) exists on trolls only, so a boar or a greydwarf leaves here after one table lookup
            // instead of nine component searches
            if (!TrollTaming.IsTroll(__instance))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:458", 2d))
                    {
                        ModLog.Every("Steer.Prefix:303", 2d,
                            $"Steer.Prefix: returns true (line 458) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return true;
                }
            }

            ZNetView view0 = __instance.GetComponent<ZNetView>();
            if (view0 == null || !view0.IsValid() || !view0.IsOwner())
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:473", 2d))
                    {
                        ModLog.Every("Steer.Prefix:309", 2d,
                            $"Steer.Prefix: returns true (line 473) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return true;
                }
            }

            // T-217 R1: a ridden troll has no autonomous driver; RidingPatch_SkipAi (Priority.First) already skips the
            // game's AI and normally this prefix with it - the gate holds whatever the patch order is
            if (RiddenGate.Refuses(__instance.GetComponent<Character>(), "TrollFarming.Steer"))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:489", 2d))
                    {
                        ModLog.Every("Steer.Prefix:315", 2d,
                            $"Steer.Prefix: returns true (line 489) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return true;
                }
            }

            TrollSlam slam = __instance.GetComponent<TrollSlam>();
            if (slam != null && slam.Step(__instance))
            {
                __result = true;
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:505", 2d))
                    {
                        ModLog.Every("Steer.Prefix:322", 2d,
                            $"Steer.Prefix: returns false (line 505) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return false;
                }
            } // D-065: ground slams first

            TrollRage rage = __instance.GetComponent<TrollRage>();
            if (rage != null && rage.Step(__instance, dt))
            {
                __result = true;
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:521", 2d))
                    {
                        ModLog.Every("Steer.Prefix:329", 2d,
                            $"Steer.Prefix: returns false (line 521) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return false;
                }
            } // D-082: rage while the player is hit

            TrollChase chase = __instance.GetComponent<TrollChase>();
            if (chase != null && chase.Step(__instance, dt))
            {
                __result = true;
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:537", 2d))
                    {
                        ModLog.Every("Steer.Prefix:336", 2d,
                            $"Steer.Prefix: returns false (line 537) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return false;
                }
            } // D-084: goes for the one that hit it

            Character self = __instance.GetComponent<Character>();
            if (TrollCounter.Ignoring(self) && !TrollGuard.HasForced(self) &&
                __instance.GetComponent<TrollFarmer>() != null)
            {
                TrollGuard.ClearTarget(__instance); // D-084: hits ignored, keeps farming
            }

            TrollGuard.Keep(__instance); // D-066: the forced target stays
            if (TrollHold.Holds(__instance))
            {
                __instance.StopMoving();
                __result = true;
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:561", 2d))
                    {
                        ModLog.Every("Steer.Prefix:351", 2d,
                            $"Steer.Prefix: returns false (line 561) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return false;
                }
            } // D-063

            if (TrollSpacing.Step(__instance, dt))
            {
                __result = true;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"Steer.Prefix: returns false (D-237 spacing) - inputs (__instance={__instance}, dt={dt})");
                }

                return false; // D-237: a following troll steps away from someone closer than 3 m
            }

            TrollReturn back = __instance.GetComponent<TrollReturn>();
            if (back != null && back.Step(__instance, dt))
            {
                __result = true;
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:589", 2d))
                    {
                        ModLog.Every("Steer.Prefix:358", 2d,
                            $"Steer.Prefix: returns false (line 589) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return false;
                }
            } // D-162: past the hub's reach, no follow order - walks back

            TrollFarmer f = __instance.GetComponent<TrollFarmer>();
            if (f == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:604", 2d))
                    {
                        ModLog.Every("Steer.Prefix:364", 2d,
                            $"Steer.Prefix: returns true (line 604) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return true;
                }
            }

            ZNetView view = __instance.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner())
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:619", 2d))
                    {
                        ModLog.Every("Steer.Prefix:370", 2d,
                            $"Steer.Prefix: returns true (line 619) - inputs (__instance={__instance}, dt={dt}, " +
                            $"__result={__result})");
                    }

                    return true;
                }
            }

            bool drove = f.Step(__instance, dt); // D-170: the farmer moves through its TrollContext capability
            if (drove)
            {
                __result = true;
            }

            {
                bool prefixResult = !drove;
                if (RuleLog.IsOn() && ModLog.IsDue("Steer.Prefix:636", 2d))
                {
                    ModLog.Every("Steer.Prefix:636", 2d, $"Steer.Prefix: returns {prefixResult} (line 636)");
                }

                return prefixResult;
            }
        }
    }
}
