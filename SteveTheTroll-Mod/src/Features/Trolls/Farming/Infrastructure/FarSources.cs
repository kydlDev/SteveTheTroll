// FarSources.cs - Finds a source outside the loaded area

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

/// <summary>Finds a source outside the loaded area.</summary>
internal static class FarSources
{
    private static readonly Dictionary<long, bool> FarYields = new();

    private static readonly List<ZDO> FarZdos = new();

    private static bool _farWarned;

    internal static bool FarYieldsItem(int hash, string item)
    {
        if (RuleLog.Due("FarSources.FarYieldsItem", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.FarYieldsItem", RuleLog.StatusSeconds,
                $"FarSources.FarYieldsItem(hash={hash}, item={item})");
        }

        long key = ((long)hash << 20) ^ item.GetStableHashCode();
        bool y;
        if (FarYields.TryGetValue(key, out y))
        {
            bool farYieldsItem = y;
            if (RuleLog.Due("FarSources.FarYieldsItem:43", RuleLog.StatusSeconds))
            {
                RuleLog.Every("FarSources.FarYieldsItem:43", RuleLog.StatusSeconds,
                    $"FarSources.FarYieldsItem: returns {farYieldsItem}");
            }

            return farYieldsItem;
        }

        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(hash) : null;
        y = prefab != null && TrollFarming.Yields(prefab, item);
        FarYields[key] = y;
        bool farYieldsItemResult = y;
        if (RuleLog.Due("FarSources.FarYieldsItem:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.FarYieldsItem:58", RuleLog.StatusSeconds,
                $"FarSources.FarYieldsItem: returns {farYieldsItemResult}");
        }

        return farYieldsItemResult;
    }

    /// Nearest farm source beyond `nearRange` and within `range` of `from` that yields a goal, the goals in priority
    /// order (the first goal that has any source wins). `skip` gets the source's position (no-hit area, hub leash,
    /// positions given up). Expected outcome: true with its position and the item it yields.
    internal static bool FindFar(Vector3 from, TrollFarming.SearchRange band, int tier,
        IEnumerable<TrollFocus.Goal> goals, Func<Vector3, bool> skip, out Vector3 pos, out string item)
    {
        float range = band.Range;
        float nearRange = band.NearRange;
        pos = Vector3.zero;
        item = "";
        bool found = false;
        ZDOMan man = ZDOMan.instance;
        if (man != null && ZNetScene.instance != null && TrollFarming.FindObjectsMethod != null)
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
                TrollFarming.LastFar = FarZdos.Count + " object(s) known, " + sources + " source(s) in "
                    + nearRange.ToString("0", CultureInfo.InvariantCulture) +
                          " .. " + range.ToString("0", CultureInfo.InvariantCulture) + " m, "
                              + ms.ToString("F1", CultureInfo.InvariantCulture) + " ms";
                int win = FarWinner(bestD);
                if (win >= 0)
                {
                    pos = bestP[win];
                    item = gl[win].Item;
                    TrollFarming.LastFar += ", best " + item + " "
                        + Mathf.Sqrt(bestD[win]).ToString("F0", CultureInfo.InvariantCulture) + " m away";
                    found = true;
                }
            }
        }

        if (RuleLog.Due("FarSources.FindFar:106", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.FindFar:106", RuleLog.StatusSeconds,
                $"FarSources.FindFar: returns {found} - inputs (from={from}, tier={tier}) - {TrollFarming.LastFar}");
        }

        return found;
    }

    // Asks the game for the ZDOs of every zone within the range. Returns false (and says so once) when that fails.
    internal static bool LoadFar(ZDOMan man, Vector3 from, float range)
    {
        bool ok = true;
        FarZdos.Clear();
        Vector2s zone = ZoneSystem.GetZone(from);
        int reachZones = Mathf.CeilToInt(range / ZoneSystem.c_ZoneSize);
        // The visited-sector set is HashSet<int> in some game versions and HashSet<ZoneSystem.SectorIndex> in others
        // (TEST-037 again, found by the lab): built from the method's own parameter type so it matches whichever game
        // runs.
        object visited = Activator.CreateInstance(TrollFarming.FindObjectsMethod.GetParameters()[2].ParameterType);
        try
        {
            for (int zx = -reachZones; zx <= reachZones; zx++)
            {
                for (int zy = -reachZones; zy <= reachZones; zy++)
                {
                    TrollFarming.FindObjectsMethod.Invoke(man,
                        new[] { new Vector2s((short)(zone.x + zx), (short)(zone.y + zy)), FarZdos, visited });
                }
            }
        }
        catch (Exception e)
        {
            Exception farError = e.InnerException ?? e;
            TrollFarming.LastFar = $"FAILED: {farError.GetType().FullName}: {farError.Message}";
            if (!_farWarned)
            {
                _farWarned = true;
                ModLog.Warn("FarSources: the long-range search failed once and is skipped: " + TrollFarming.LastFar);
            }

            FarZdos.Clear();
            ok = false;
        }

        if (RuleLog.Due("FarSources.LoadFar:150", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.LoadFar:150", RuleLog.StatusSeconds,
                $"FarSources.LoadFar: returns {ok} - inputs (from={from}, range={range})");
        }

        return ok;
    }

    // The nearest source for every goal within the band; returns how many sources were within it.
    internal static int ScanFar(Vector3 from, TrollFarming.SearchRange band, int tier, List<TrollFocus.Goal> gl,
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
                if (d2 <= r2 && d2 > n2 && FarAccepts(TrollFarming.FarOf(hash), tier, skipYoung))
                {
                    sources++;
                    OfferFar(gl, skip, bestD, bestP, d2, zp, hash);
                }
            }
        }

        if (RuleLog.Due("FarSources.ScanFar:181", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.ScanFar:181", RuleLog.StatusSeconds,
                $"FarSources.ScanFar: returns {sources} - inputs (from={from}, range={range}, tier={tier})");
        }

        return sources;
    }

    // Is the far object a source this troll may farm (tier, young trees, the petrified Gammeltroll)?
    internal static bool FarAccepts(TrollFarming.FarInfo info, int tier, bool skipYoung)
    {
        bool allowed = ModSettings.GammeltrollOn || !BreakRules.PetrifiedGammeltroll(info.Name);
        bool young = info.IsYoung && skipYoung;
        bool ok = info.IsSource && info.NeedTier <= tier && !young && allowed;
        if (RuleLog.Due("FarSources.FarAccepts:194", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.FarAccepts:194", RuleLog.StatusSeconds,
                $"FarSources.FarAccepts: returns {ok} - inputs (tier={tier}, skipYoung={skipYoung})");
        }

        return ok;
    }

    // The source at `zp` becomes the best one of every goal that it yields and that it is nearer than the best so far.
    internal static void OfferFar(List<TrollFocus.Goal> gl, Func<Vector3, bool> skip, float[] bestD, Vector3[] bestP,
        float d2, Vector3 zp, int hash)
    {
        TrollFarming.FarInfo info = TrollFarming.FarOf(hash);
        for (int i = 0; i < gl.Count; i++)
        {
            bool fits = d2 < bestD[i] && FarYieldsItem(hash, gl[i].Item) && TrollFocus.SourceMatches(gl[i], info.Name);
            bool better = fits && (skip == null || !skip(zp));
            if (better)
            {
                bestD[i] = d2;
                bestP[i] = zp;
            }
        }

        if (RuleLog.Due("FarSources.OfferFar:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.OfferFar:0", RuleLog.StatusSeconds,
                $"FarSources.OfferFar: done - d2 {d2} - inputs (zp={zp}, hash={hash})");
        }
    }

    // The index of the first goal that found a source (-1 when none did).
    internal static int FarWinner(float[] bestD)
    {
        int win = -1;
        for (int i = 0; i < bestD.Length; i++)
        {
            if (win < 0 && bestD[i] < float.MaxValue)
            {
                win = i;
            }
        }

        if (RuleLog.Due("FarSources.FarWinner:236", RuleLog.StatusSeconds))
        {
            RuleLog.Every("FarSources.FarWinner:236", RuleLog.StatusSeconds,
                $"FarSources.FarWinner: returns {win} - {bestD.Length} goal(s)");
        }

        return win;
    }
}
