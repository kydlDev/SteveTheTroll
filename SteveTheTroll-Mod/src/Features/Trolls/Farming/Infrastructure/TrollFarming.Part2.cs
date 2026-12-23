// TrollFarming.Part2.cs - Part 2 of TrollFarming (split out so the class stays under the size limit)

using System.Collections.Generic;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>Part 2 of TrollFarming (split out so the class stays under the size limit).</summary>
internal static partial class TrollFarming
{
    private const int MostKnown = 20000;

    private static bool FarYieldsItem(int hash, string item)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.FarYieldsItem", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.FarYieldsItem", RuleLog.StatusSeconds, $"TrollFarming.FarYieldsItem(hash={hash}, item={item})");
        }

        long key = ((long)hash << 20) ^ item.GetStableHashCode();
        bool y;
        if (FarYields.TryGetValue(key, out y))
        {
            bool farYieldsItem = y;
            if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.FarYieldsItem:43", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollFarming.FarYieldsItem:43", RuleLog.StatusSeconds,
                    $"TrollFarming.FarYieldsItem: returns {farYieldsItem}");
            }

            return farYieldsItem;
        }

        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(hash) : null;
        y = prefab != null && Yields(prefab, item);
        FarYields[key] = y;
        bool farYieldsItemResult = y;
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.FarYieldsItem:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.FarYieldsItem:58", RuleLog.StatusSeconds,
                $"TrollFarming.FarYieldsItem: returns {farYieldsItemResult}");
        }

        return farYieldsItemResult;
    }

    /// Nearest farm source beyond `nearRange` and within `range` of `from` that yields a goal, the goals in priority
    /// order (the first goal that has any source wins). `skip` gets the source's position (no-hit area, hub leash,
    /// positions given up). Expected outcome: true with its position and the item it yields.
    internal static bool FindFar(Vector3 from, SearchRange band, int tier,
        IEnumerable<TrollFocus.Goal> goals, Func<Vector3, bool> skip, out Vector3 pos, out string item)
    {
        float range = band.Range;
        float nearRange = band.NearRange;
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
                LastFar = FarZdos.Count + " object(s) known, " + sources + " source(s) in " + nearRange.ToString("0", CultureInfo.InvariantCulture) +
                          " .. " + range.ToString("0", CultureInfo.InvariantCulture) + " m, " + ms.ToString("F1", CultureInfo.InvariantCulture) + " ms";
                int win = FarWinner(bestD);
                if (win >= 0)
                {
                    pos = bestP[win];
                    item = gl[win].Item;
                    LastFar += ", best " + item + " " + Mathf.Sqrt(bestD[win]).ToString("F0", CultureInfo.InvariantCulture) + " m away";
                    found = true;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.FindFar:106", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.FindFar:106", RuleLog.StatusSeconds,
                $"TrollFarming.FindFar: returns {found} - inputs (from={from}, tier={tier}) - {LastFar}");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.LoadFar:150", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.LoadFar:150", RuleLog.StatusSeconds,
                $"TrollFarming.LoadFar: returns {ok} - inputs (from={from}, range={range})");
        }

        return ok;
    }

    // The nearest source for every goal within the band; returns how many sources were within it.
    private static int ScanFar(Vector3 from, SearchRange band, int tier, List<TrollFocus.Goal> gl,
        Func<Vector3, bool> skip, float[] bestD, Vector3[] bestP)
    {
        float range = band.Range;
        float nearRange = band.NearRange;
        float r2 = range * range;
        float n2 = nearRange * nearRange;
        bool skipYoung = ModSettings.FarmSkipYoung.Value;
        int sources = 0;
        foreach (ZDO z in FarZdos)
        {
            if (z != null)
            {
                Vector3 zp = z.GetPosition();
                float dx = zp.x - from.x;
                float dz = zp.z - from.z;
                float d2 = dx * dx + dz * dz;
                int hash = z.GetPrefab();
                if (d2 <= r2 && d2 > n2 && FarAccepts(FarOf(hash), tier, skipYoung))
                {
                    sources++;
                    OfferFar(gl, skip, bestD, bestP, d2, zp, hash);
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.ScanFar:181", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.ScanFar:181", RuleLog.StatusSeconds,
                $"TrollFarming.ScanFar: returns {sources} - inputs (from={from}, range={range}, " +
                $"tier={tier})");
        }

        return sources;
    }

    // Is the far object a source this troll may farm (tier, young trees, the petrified Gammeltroll)?
    private static bool FarAccepts(FarInfo info, int tier, bool skipYoung)
    {
        bool ok = info.IsSource && info.NeedTier <= tier && !(info.IsYoung && skipYoung) &&
                  (ModSettings.GammeltrollOn || !BreakRules.PetrifiedGammeltroll(info.Name));
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.FarAccepts:194", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.FarAccepts:194", RuleLog.StatusSeconds,
                $"TrollFarming.FarAccepts: returns {ok} - inputs (tier={tier}, skipYoung={skipYoung})");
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
            bool better = d2 < bestD[i] && FarYieldsItem(hash, gl[i].Item) &&
                          TrollFocus.SourceMatches(gl[i], info.Name) &&
                          !(skip != null && skip(zp));
            if (better)
            {
                bestD[i] = d2;
                bestP[i] = zp;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.OfferFar:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.OfferFar:0", RuleLog.StatusSeconds,
                $"TrollFarming.OfferFar: done - d2 {d2} - inputs (zp={zp}, hash={hash})");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.FarWinner:236", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.FarWinner:236", RuleLog.StatusSeconds,
                $"TrollFarming.FarWinner: returns {win} - {bestD.Length} goal(s)");
        }

        return win;
    }

    // The source data of a networked object (null = not a farm source), cached per object.
    private static FarmSourceCache Source(ZNetView v)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.Source", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Source", RuleLog.StatusSeconds, $"TrollFarming.Source(v={v})");
        }

        int id = v.GetInstanceID();
        FarmSourceCache c;
        if (!Known.TryGetValue(id, out c))
        {
            c = Classify(v, id);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.Source:259", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Source:259", RuleLog.StatusSeconds,
                $"TrollFarming.Source: returns {c} - inputs (v={v})");
        }

        return c;
    }

    // First sight of a source: tree, log, rock or other destructible gets a cache, anything else is remembered as null.
    private static FarmSourceCache Classify(ZNetView v, int id)
    {
        GameObject g = v.gameObject;
        bool tree = g.GetComponent<TreeBase>() != null;
        bool log = g.GetComponent<TreeLog>() != null;
        bool rock = g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null;
        bool other = !tree && !log && !rock && g.GetComponent<Destructible>() != null;
        if (Known.Count > MostKnown)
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
            c.Tier = TamingRules.Tier(log, rock, tree, c.Collider != null ? c.Collider.bounds.size.y : 0f,
                MinOtherHeight);
        }

        Known[id] = c;
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.Classify:297", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Classify:297", RuleLog.StatusSeconds,
                $"TrollFarming.Classify: returns {c} - inputs (v={v})");
        }

        return c;
    }

    /// D-082 (TEST-035: Steve 4 circled a silver vein - the game said 'Minerock hit has no collider or invalid hit
    /// area'): for a MineRock5 (veins, big rocks) the nearest hit area that still has health, else null (then the
    /// source's biggest collider is used).
    internal static Collider LiveArea(GameObject source, Vector3 from)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.LiveArea", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.LiveArea", RuleLog.StatusSeconds, $"TrollFarming.LiveArea(source={source}, from={from})");
        }

        MineRock5 mr = source != null ? source.GetComponentInParent<MineRock5>() : null;
        IList list = mr != null && HitAreas != null ? HitAreas.GetValue(mr) as IList : null;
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.LiveArea:332", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.LiveArea:332", RuleLog.StatusSeconds,
                $"TrollFarming.LiveArea: returns {best} - inputs (source={source}, from={from})");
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

        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.LiveCollider:357", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.LiveCollider:357", RuleLog.StatusSeconds,
                $"TrollFarming.LiveCollider: returns {col} - inputs (a={a})");
        }

        return col;
    }

    internal static Collider Biggest(GameObject g)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.Biggest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Biggest", RuleLog.StatusSeconds, $"TrollFarming.Biggest(g={g})");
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

        Collider biggestResult = best;
        if (RuleLog.IsOn() && RuleLog.Due("TrollFarming.Biggest:392", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Biggest:392", RuleLog.StatusSeconds,
                $"TrollFarming.Biggest: returns {biggestResult}");
        }

        return biggestResult;
    }

    /// D-084 performance: one farm-source candidate near a troll (gathered once per search, then filtered per goal /
    /// range).
    internal record struct Candidate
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
    internal record struct FarInfo
    {
        internal bool IsSource;
        internal bool IsYoung;
        internal string Name;
        internal int NeedTier;
    }
}
