// PerfTestHooks.cs - User 2026-11-10 ("I want this mod to reach at least 140 fps on all high ... vsync on, ...

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     User 2026-11-10 ("I want this mod to reach at least 140 fps on all high ... vsync on, debug log off ... getting
///     90 fps is too bad"; about 160 fps without the mod): a frame meter the lab can start and read, so the cost of the
///     mod's work is a NUMBER per scene - the same scene first without trolls (the baseline), then with working trolls,
///     then while riding. Inert until a test calls stt.perfStart (the counter object exists only between perfStart and
///     perfStop / the reset).
/// </summary>
internal static class PerfTestHooks
{
    private const float MillisecondsPerSecond = 1000f;
    private const float ShortestFrame = 0.0001f;
    private const double NinetyFive = 95d;
    private const double NinetyNine = 99d;

    private const double MicrosecondsPerMs = 1000d;

    private static PerfMeter _meter;
    private static float _baselineFps;

    /// Starts (or restarts) the frame meter. Expected outcome: 0 frames counted.
    [TestHook("stt.perfStart")]
    private static int Start()
    {
        if (_meter == null)
        {
            var host = new GameObject("STT_PerfMeter");
            Object.DontDestroyOnLoad(host);
            _meter = host.AddComponent<PerfMeter>();
        }

        _meter.Frames.Clear();
        _meter.Elapsed = 0f;
        _meter.Worst = 0f;
        ModLog.Info(
            $"PerfTestHooks: frame meter started - vsync count {QualitySettings.vSyncCount}, target frame " +
            $"rate {Application.targetFrameRate}, " +
            $"display {Screen.currentResolution.width}x{Screen.currentResolution.height} " +
            $"at {Screen.currentResolution.refreshRateRatio.value:F0} Hz, " +
            $"window {Screen.width}x{Screen.height}, quality " +
            $"level {QualitySettings.GetQualityLevel()} " +
            $"({QualitySettings.names[QualitySettings.GetQualityLevel()]}), debug " +
            $"log {(ModLog.DebugOn ? "ON (its lines cost frames)" : "off")}");
        return _meter.Frames.Count;
    }

    private static float AverageFps()
    {
        return _meter != null && _meter.Elapsed > 0f ? _meter.Frames.Count / _meter.Elapsed : 0f;
    }

    /// The frames-per-second under which the slowest 1 % of the measured frames ran.
    private static float OnePercentLowFps()
    {
        if (_meter == null || _meter.Frames.Count == 0)
        {
            return 0f;
        }

        var sorted = new List<float>(_meter.Frames);
        sorted.Sort();
        float slow = sorted[Mathf.Min(sorted.Count - 1, Mathf.FloorToInt(sorted.Count * 0.99f))];
        return slow > 0f ? 1f / slow : 0f;
    }

    /// Reads the meter: the average fps since stt.perfStart (whole number). `what` names the scene in the log line.
    /// Expected outcome: above 0 once frames were counted.
    [TestHook("stt.perfFps")]
    private static int Fps(string what = "")
    {
        float fps = AverageFps();
        ModLog.Info(
            $"PerfTestHooks: {(what.Length > 0 ? what : "measurement")} - average {fps:F1} fps, 1 % " +
            $"low {OnePercentLowFps():F1} fps, worst frame {(_meter != null ? _meter.Worst * MillisecondsPerSecond : 0f):F0} " +
            $"ms, {(_meter != null ? _meter.Frames.Count : 0)} frames " +
            $"in {(_meter != null ? _meter.Elapsed : 0f):F1} s, " +
            $"baseline {(_baselineFps > 0f ? _baselineFps.ToString("F1", CultureInfo.InvariantCulture) + " fps" : "not set")}, " +
            $"debug log {(ModLog.DebugOn ? "ON" : "off")}, vsync " +
            $"count {QualitySettings.vSyncCount}");
        return Mathf.RoundToInt(fps);
    }

    /// Stores the current average as the baseline (the scene without working trolls). Expected outcome: the stored fps.
    [TestHook("stt.perfBaseline")]
    private static int Baseline()
    {
        _baselineFps = AverageFps();
        ModLog.Info($"PerfTestHooks: baseline stored - {_baselineFps:F1} fps");
        return Mathf.RoundToInt(_baselineFps);
    }

    /// The current average as a percentage of the stored baseline (100 = as fast as the scene without working trolls;
    /// -1 = no baseline). `what` names the scene in the log.
    [TestHook("stt.perfPercentOfBaseline")]
    private static int PercentOfBaseline(string what = "")
    {
        float fps = AverageFps();
        int percent = _baselineFps > 0f ? Mathf.RoundToInt(fps / _baselineFps * 100f) : -1;
        ModLog.Info(
            $"PerfTestHooks: {(what.Length > 0 ? what : "measurement")} - {fps:F1} fps = {percent} % of the " +
            $"baseline {_baselineFps:F1} fps (1 % low {OnePercentLowFps():F1} fps, worst " +
            $"frame {(_meter != null ? _meter.Worst * MillisecondsPerSecond : 0f):F0} ms)");
        return percent;
    }

    /// Removes the meter. Expected outcome: true when none is left.
    [TestHook("stt.perfStop")]
    private static bool Stop()
    {
        if (_meter != null)
        {
            Object.Destroy(_meter.gameObject);
            _meter = null;
        }

        return _meter == null;
    }

    // ---- 2026-11-27 (user: p95 / p99 tick time and allocations per tick asserted by a lab suite): the per-tick
    // statistics TickRunner.Run records while this is on ----

    /// Starts recording every TickRunner.Run tick (TickStats: time, allocated bytes, GC flag) from a clean book. Expected
    /// outcome: 0 names recorded.
    [TestHook("stt.tickStatsStart")]
    private static int TickStatsStart()
    {
        TickStatsBook.Reset();
        TickStatsBook.Enabled = true;
        ModLog.Info(
            $"PerfTestHooks: tick statistics started - every TickRunner.Run tick is recorded now (ring " +
            $"of {TickStats.Capacity} per tick name)");
        return TickStatsBook.Names().Count;
    }

    /// Stops recording (the numbers stay readable). Expected outcome: true.
    [TestHook("stt.tickStatsStop")]
    private static bool TickStatsStop()
    {
        TickStatsBook.Enabled = false;
        return !TickStatsBook.Enabled;
    }

    /// Writes one line per recorded tick name (count, mean, p50 / p95 / p99, worst, allocation per tick) to the log.
    /// `what` names the scene. Expected outcome: the number of names.
    [TestHook("stt.tickStatsLog")]
    private static int TickStatsLog(string what = "")
    {
        List<string> names = TickStatsBook.Names();
        ModLog.Info(
            $"PerfTestHooks: tick statistics - {(what.Length > 0 ? what : "measurement")} ({names.Count} tick " +
            $"name(s), {Mathf.RoundToInt(1f / Mathf.Max(ShortestFrame, Time.smoothDeltaTime))} fps now)");
        foreach (string n in names)
        {
            ModLog.Info($"PerfTestHooks: tick {n}: {TickStatsBook.Get(n)}");
        }

        return names.Count;
    }

    /// Ticks recorded for `tick` (0 when it never ran). Expected outcome: above 0 for a tick the mod runs.
    [TestHook("stt.tickCount")]
    private static int TickCount(string tick)
    {
        TickStats s = TickStatsBook.Get(tick);
        return s == null ? 0 : s.Count;
    }

    /// The 95th percentile tick time of `tick` in MICROSECONDS (-1 when it never ran).
    [TestHook("stt.tickP95Us")]
    private static int TickP95Us(string tick)
    {
        TickStats s = TickStatsBook.Get(tick);
        return s == null ? -1 : (int)(s.Percentile(NinetyFive) * MicrosecondsPerMs);
    }

    /// The 99th percentile tick time of `tick` in MICROSECONDS (-1 when it never ran).
    [TestHook("stt.tickP99Us")]
    private static int TickP99Us(string tick)
    {
        TickStats s = TickStatsBook.Get(tick);
        return s == null ? -1 : (int)(s.Percentile(NinetyNine) * MicrosecondsPerMs);
    }

    /// The slowest recorded tick of `tick` in MICROSECONDS (-1 when it never ran).
    [TestHook("stt.tickMaxUs")]
    private static int TickMaxUs(string tick)
    {
        TickStats s = TickStatsBook.Get(tick);
        return s == null ? -1 : (int)(s.Max * MicrosecondsPerMs);
    }

    /// The mean bytes `tick` allocated per tick (-1 when it never ran). A tick during which the GC ran can show less,
    /// never more.
    [TestHook("stt.tickAllocMeanBytes")]
    private static int TickAllocMeanBytes(string tick)
    {
        TickStats s = TickStatsBook.Get(tick);
        return s == null ? -1 : (int)s.MeanBytes;
    }

    internal sealed class PerfMeter : MonoBehaviour
    {
        internal readonly List<float> Frames = new(16384);
        internal float Elapsed;
        internal float Worst;

        internal void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Elapsed += dt;
            Worst = Mathf.Max(Worst, dt);
            if (Frames.Count < Frames.Capacity)
            {
                Frames.Add(dt); // never grows while measuring (no allocation in the measured frames)
            }
        }
    }
}
