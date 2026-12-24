// TickRunner.cs - Runs the per-frame ticks one by one, measured, and keeps a failing one from stopping the others

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Core;
using Unity.Profiling;
using UnityEngine;

namespace SteveTheTroll.Bootstrap;

/// <summary>Runs the per-frame ticks one by one, measured; a failing one does not stop the others.</summary>
internal static class TickRunner
{
    private const double WorthListingMs = 5.0;
    private const float ErrorPauseSeconds = 60f;
    private const double WorthATenth = 0.1;
    private const float StatsSeconds = 5f;

    // D-139 (user 23:39: "we need to fix the performance hits"): what each per-frame tick of this mod costs, so a hitch
    // can be pinned on it or cleared of it. Every 5 s (debug log): the total ms the ticks took, the most expensive tick
    // and its worst single call; a single call over SlowTickMs is logged at once.
    private const double SlowTickMs = 15.0;

    // D-085 (TEST-037: one exception in TrollZones.Tick, every second, also stopped every tick after it): each tick
    // runs on its own; a failing tick is logged (once per name, then every 60 s) and the others still run.
    private static readonly Dictionary<string, float> TickErrorAt = new();
    private static readonly Dictionary<string, double> TickTotal = new();
    private static readonly Dictionary<string, double> TickWorst = new();
    private static readonly Stopwatch TickClock = new();
    private static float _nextTickStats;

    private static readonly Dictionary<string, ProfilerMarker> Markers = new();

    /// One tick, measured; a failing tick is logged and does not stop the others.
    internal static void Run(string name, Action tick)
    {
        // 2026-11-27: the tick is a ProfilerMarker (visible when a Unity profiler is attached to a development player;
        // a no-op in the release game) and, while the lab asked for it (TickStatsBook.Enabled, stt.tickStatsStart), one
        // sample of TickStats (time, allocated bytes, whether a GC ran). Off: one bool test.
        ProfilerMarker marker = MarkerFor(name);
        bool record = TickStatsBook.Enabled;
        long heapBefore = record ? GC.GetTotalMemory(false) : 0L;
        int collectionsBefore = record ? GC.CollectionCount(0) : 0;
        TickClock.Reset();
        TickClock.Start();
        marker.Begin();
        try
        {
            tick();
            TickClock.Stop();
            marker.End();
            double ms = TickClock.Elapsed.TotalMilliseconds;
            if (record)
            {
                TickStatsBook.Record(name, ms, GC.GetTotalMemory(false) - heapBefore,
                    GC.CollectionCount(0) != collectionsBefore);
            }

            Meter(name, ms);
        }
        catch (Exception e)
        {
            TickClock.Stop();
            marker.End();
            float last;
            if (TickErrorAt.TryGetValue(name, out last) && Time.time - last < ErrorPauseSeconds)
            {
                if (RuleLog.Due("TickRunner.Run:489", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TickRunner.Run:489", RuleLog.StatusSeconds,
                        $"TickRunner.Run: returns - inputs (name={name}, tick={tick})");
                }

                return;
            }

            TickErrorAt[name] = Time.time;
            ModLog.Error("TickRunner: " + name + " failed: " + e.GetType().Name + ": " + e.Message + "\n"
                         + e.StackTrace);
        }
    }

    private static void Meter(string name, double ms)
    {
        double t;
        double w;
        TickTotal.TryGetValue(name, out t);
        TickWorst.TryGetValue(name, out w);
        TickTotal[name] = t + ms;
        if (ms > w)
        {
            TickWorst[name] = ms;
        }

        if (ms > SlowTickMs)
        {
            ModLog.Warn("TickRunner: tick " + name + " took " + ms.ToString("F1", CultureInfo.InvariantCulture)
                        + " ms in one frame");
        }

        if (Time.time < _nextTickStats || !ModLog.DebugOn)
        {
            if (RuleLog.Due("TickRunner.Meter:398", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TickRunner.Meter:398", RuleLog.StatusSeconds,
                    $"TickRunner.Meter: returns - inputs (name={name}, ms={ms})");
            }

            return;
        }

        _nextTickStats = Time.time + StatsSeconds;
        var sb = new StringBuilder();
        double all = 0;
        foreach (KeyValuePair<string, double> kv in TickTotal)
        {
            all += kv.Value;
        }

        foreach (KeyValuePair<string, double> kv in TickTotal)
        {
            if (kv.Value >= all * WorthATenth || TickWorst[kv.Key] > WorthListingMs)
            {
                sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value.ToString("F1", CultureInfo.InvariantCulture))
                    .Append(" ms (worst ")
                    .Append(TickWorst[kv.Key].ToString("F1", CultureInfo.InvariantCulture)).Append(')');
            }
        }

        ModLog.Verbose("TickRunner: ticks of the last 5 s took " + all.ToString("F1", CultureInfo.InvariantCulture)
                                                                 + " ms in total;" + sb);
        TickTotal.Clear();
        TickWorst.Clear();
    }

    private static ProfilerMarker MarkerFor(string name)
    {
        if (RuleLog.Due("TickRunner.MarkerFor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TickRunner.MarkerFor", RuleLog.StatusSeconds,
                $"TickRunner.MarkerFor(name={name}, {Markers.Count} marker(s) made)");
        }

        ProfilerMarker m;
        if (!Markers.TryGetValue(name, out m))
        {
            m = new ProfilerMarker("SteveTheTroll." + name);
            Markers[name] = m;
        }

        ProfilerMarker returnedAtMarker = m;
        if (RuleLog.Due("TickRunner.MarkerFor:ret", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TickRunner.MarkerFor:ret", RuleLog.StatusSeconds,
                $"TickRunner.MarkerFor: returns {returnedAtMarker} (name={name})");
        }

        return returnedAtMarker;
    }
}
