using System;
using System.Collections.Generic;

namespace SteveTheTroll.Core;

/// <summary>
///     2026-11-27 (user: "Stopwatch around each hot path ... assert limits on the p95 and p99 tick time and on allocations per tick"): the game-free statistics of one
///     named tick - a fixed ring of the last <see cref="Capacity"/> samples (milliseconds and allocated bytes), so adding a sample never allocates. The numbers are read
///     OUTSIDE the hot path (a copy is sorted for the percentiles).
/// </summary>
internal sealed class TickStats
{
    internal const int Capacity = 4096;

    private readonly double[] _ms = new double[Capacity];
    private readonly long[] _bytes = new long[Capacity];
    private int _next;

    /// How many samples were added since the last Clear (not capped).
    internal long Total { get; private set; }

    /// Ticks during which a garbage collection ran (the allocation figure of those is not the tick's own).
    internal long WithCollection { get; private set; }

    /// How many samples the ring holds right now (at most <see cref="Capacity"/>).
    internal int Count => Total < Capacity ? (int)Total : Capacity;

    /// Adds one tick. Expected outcome: Count grows by one until the ring is full, then the oldest sample is replaced.
    internal void Add(double ms, long allocatedBytes, bool collected)
    {
        if (RuleLog.Due("TickStats.Add", 5d)) RuleLog.Every("TickStats.Add", 5d, $"TickStats.Add(ms={ms:F3}, allocatedBytes={allocatedBytes}, collected={collected})");
        _ms[_next] = ms;
        _bytes[_next] = allocatedBytes < 0 ? 0 : allocatedBytes;
        _next = (_next + 1) % Capacity;
        Total++;
        if (collected)
        {
            WithCollection++;
        }
    }

    /// Forgets every sample. Expected outcome: Count 0.
    internal void Clear()
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TickStats.Clear: forgets {Count} held tick(s), {Total} added in all");
        _next = 0;
        Total = 0;
        WithCollection = 0;
    }

    /// The tick time under which `percent` per cent of the held ticks ran (nearest rank). Expected outcome: 0 without samples; the largest sample at 100.
    internal double Percentile(double percent)
    {
        if (RuleLog.Due("TickStats.Percentile", 5d)) RuleLog.Every("TickStats.Percentile", 5d, $"TickStats.Percentile(percent={percent}) over {Count} tick(s)");
        int n = Count;
        if (n == 0)
        {
            { var returnedAt58 = 0d; if (RuleLog.Due("TickStats.Percentile:58", 2d)) RuleLog.Every("TickStats.Percentile:58", 2d, $"TickStats.Percentile: returns {returnedAt58} (line 58)"); return returnedAt58; }
        }

        double[] copy = new double[n];
        Array.Copy(_ms, copy, n);
        Array.Sort(copy);
        { var returnedAt64 = copy[RankIndex(n, percent)]; if (RuleLog.Due("TickStats.Percentile:64", 2d)) RuleLog.Every("TickStats.Percentile:64", 2d, $"TickStats.Percentile: returns {returnedAt64} (line 64)"); return returnedAt64; }
    }

    /// Nearest-rank index of a percentile in a sorted list of n values: ceil(percent / 100 * n) - 1, kept inside the list.
    internal static int RankIndex(int n, double percent)
    {
        if (RuleLog.Due("TickStats.RankIndex", 5d)) RuleLog.Every("TickStats.RankIndex", 5d, $"TickStats.RankIndex(n={n}, percent={percent})");
        if (n <= 0)
        {
            { var returnedAt73 = 0; if (RuleLog.Due("TickStats.RankIndex:73", 2d)) RuleLog.Every("TickStats.RankIndex:73", 2d, $"TickStats.RankIndex: returns {returnedAt73} (line 73)"); return returnedAt73; }
        }

        int rank = (int)Math.Ceiling(percent / 100d * n) - 1;
        { var returnedAt77 = Math.Max(0, Math.Min(n - 1, rank)); if (RuleLog.Due("TickStats.RankIndex:77", 2d)) RuleLog.Every("TickStats.RankIndex:77", 2d, $"TickStats.RankIndex: returns {returnedAt77} (line 77)"); return returnedAt77; }
    }

    /// The slowest held tick (ms). Expected outcome: 0 without samples.
    internal double Max
    {
        get
        {
            double m = 0d;
            for (int i = 0; i < Count; i++)
            {
                if (_ms[i] > m)
                {
                    m = _ms[i];
                }
            }

            { var returnedAt94 = m; if (RuleLog.Due("TickStats.Max:94", 2d)) RuleLog.Every("TickStats.Max:94", 2d, $"TickStats.Max: returns {returnedAt94} (line 94)"); return returnedAt94; }
        }
    }

    /// The mean tick time (ms) of the held ticks. Expected outcome: 0 without samples.
    internal double Mean
    {
        get
        {
            int n = Count;
            if (n == 0)
            {
                { var returnedAt106 = 0d; if (RuleLog.Due("TickStats.Mean:106", 2d)) RuleLog.Every("TickStats.Mean:106", 2d, $"TickStats.Mean: returns {returnedAt106} (line 106)"); return returnedAt106; }
            }

            double sum = 0d;
            for (int i = 0; i < n; i++)
            {
                sum += _ms[i];
            }

            { var returnedAt115 = sum / n; if (RuleLog.Due("TickStats.Mean:115", 2d)) RuleLog.Every("TickStats.Mean:115", 2d, $"TickStats.Mean: returns {returnedAt115} (line 115)"); return returnedAt115; }
        }
    }

    /// The mean allocated bytes per held tick (ticks with a collection included: they only ever make it smaller). Expected outcome: 0 without samples.
    internal double MeanBytes
    {
        get
        {
            int n = Count;
            if (n == 0)
            {
                { var returnedAt127 = 0d; if (RuleLog.Due("TickStats.MeanBytes:127", 2d)) RuleLog.Every("TickStats.MeanBytes:127", 2d, $"TickStats.MeanBytes: returns {returnedAt127} (line 127)"); return returnedAt127; }
            }

            long sum = 0;
            for (int i = 0; i < n; i++)
            {
                sum += _bytes[i];
            }

            { var returnedAt136 = (double)sum / n; if (RuleLog.Due("TickStats.MeanBytes:136", 2d)) RuleLog.Every("TickStats.MeanBytes:136", 2d, $"TickStats.MeanBytes: returns {returnedAt136} (line 136)"); return returnedAt136; }
        }
    }

    /// The most bytes one held tick allocated. Expected outcome: 0 without samples.
    internal long MaxBytes
    {
        get
        {
            long m = 0;
            for (int i = 0; i < Count; i++)
            {
                if (_bytes[i] > m)
                {
                    m = _bytes[i];
                }
            }

            { var returnedAt154 = m; if (RuleLog.Due("TickStats.MaxBytes:154", 2d)) RuleLog.Every("TickStats.MaxBytes:154", 2d, $"TickStats.MaxBytes: returns {returnedAt154} (line 154)"); return returnedAt154; }
        }
    }

    /// One line for the log. Expected outcome: names count, mean, p50 / p95 / p99, worst and the allocation per tick.
    public override string ToString()
    {
        if (RuleLog.Due("TickStats.ToString", 5d)) RuleLog.Every("TickStats.ToString", 5d, $"TickStats.ToString: {Count} tick(s) held");
        { var returnedAt162 = $"{Count} tick(s): mean {Mean:F3} ms, p50 {Percentile(50d):F3}, p95 {Percentile(95d):F3}, p99 {Percentile(99d):F3}, worst {Max:F3} ms; allocation per tick: mean {MeanBytes:F0} B, worst {MaxBytes} B, {WithCollection} tick(s) with a GC"; if (RuleLog.Due("TickStats.ToString:162", 2d)) RuleLog.Every("TickStats.ToString:162", 2d, $"TickStats.ToString: returns {returnedAt162} (line 162)"); return returnedAt162; }
    }
}

/// <summary>
///     The named <see cref="TickStats"/> of every hot path (Plugin.Run records each tick here while <see cref="Enabled"/>). Off by default: the production path pays one
///     bool test.
/// </summary>
internal static class TickStatsBook
{
    private static readonly Dictionary<string, TickStats> Books = new Dictionary<string, TickStats>();

    /// Whether Plugin.Run records. Set by the test hooks (stt.tickStatsStart / Stop).
    internal static bool Enabled { get; set; }

    /// Records one tick of `name`. Expected outcome: the stats of `name` (created at the first tick) hold the sample.
    internal static void Record(string name, double ms, long allocatedBytes, bool collected)
    {
        if (RuleLog.Due("TickStatsBook.Record", 5d)) RuleLog.Every("TickStatsBook.Record", 5d, $"TickStatsBook.Record(name={name}, ms={ms:F3}, allocatedBytes={allocatedBytes}, collected={collected})");
        TickStats s;
        if (!Books.TryGetValue(name, out s))
        {
            s = new TickStats();
            Books[name] = s;
        }

        s.Add(ms, allocatedBytes, collected);
    }

    /// The stats of `name`, null when it never ticked. Expected outcome: null for an unknown name.
    internal static TickStats Get(string name)
    {
        if (RuleLog.Due("TickStatsBook.Get", 5d)) RuleLog.Every("TickStatsBook.Get", 5d, $"TickStatsBook.Get(name={name})");
        TickStats s;
        { var returnedAt196 = Books.TryGetValue(name ?? "", out s) ? s : null; if (RuleLog.Due("TickStatsBook.Get:196", 2d)) RuleLog.Every("TickStatsBook.Get:196", 2d, $"TickStatsBook.Get: returns {returnedAt196} (line 196)"); return returnedAt196; }
    }

    /// The names recorded so far, sorted. Expected outcome: empty after Reset.
    internal static List<string> Names()
    {
        if (RuleLog.Due("TickStatsBook.Names", 5d)) RuleLog.Every("TickStatsBook.Names", 5d, $"TickStatsBook.Names: {Books.Count} name(s)");
        var names = new List<string>(Books.Keys);
        names.Sort(StringComparer.Ordinal);
        { var returnedAt205 = names; if (RuleLog.Due("TickStatsBook.Names:205", 2d)) RuleLog.Every("TickStatsBook.Names:205", 2d, $"TickStatsBook.Names: returns {returnedAt205} (line 205)"); return returnedAt205; }
    }

    /// Forgets every recorded tick (the names too). Expected outcome: no names left.
    internal static void Reset()
    {
        if (RuleLog.Due("TickStatsBook.Reset", 5d)) RuleLog.Every("TickStatsBook.Reset", 5d, $"TickStatsBook.Reset: forgets {Books.Count} name(s)");
        Books.Clear();
    }
}
