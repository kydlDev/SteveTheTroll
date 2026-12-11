using System;
using System.Collections.Generic;

namespace SteveTheTroll.Core;

/// <summary>
///     2026-11-27 (user: "Stopwatch around each hot path ... assert limits on the p95 and p99 tick time and on
///     allocations per tick"): the game-free statistics of one named tick - a fixed ring of the last
///     <see cref="Capacity" /> samples (milliseconds and allocated bytes), so adding a sample never allocates. The
///     numbers are read OUTSIDE the hot path (a copy is sorted for the percentiles).
/// </summary>
internal sealed class TickStats
{
    internal const int Capacity = 4096;
    private readonly long[] _bytes = new long[Capacity];

    private readonly double[] _ms = new double[Capacity];
    private int _next;

    /// How many samples were added since the last Clear (not capped).
    internal long Total { get; private set; }

    /// Ticks during which a garbage collection ran (the allocation figure of those is not the tick's own).
    internal long WithCollection { get; private set; }

    /// How many samples the ring holds right now (at most Capacity).
    internal int Count => Total < Capacity ? (int)Total : Capacity;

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

            {
                double max = m;
                if (RuleLog.Due("TickStats.Max:94", 2d))
                {
                    RuleLog.Every("TickStats.Max:94", 2d, $"TickStats.Max: returns {max} (line 94)");
                }

                return max;
            }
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
                {
                    double meanResult = 0d;
                    if (RuleLog.Due("TickStats.Mean:106", 2d))
                    {
                        RuleLog.Every("TickStats.Mean:106", 2d, $"TickStats.Mean: returns {meanResult} (line 106)");
                    }

                    return meanResult;
                }
            }

            double sum = 0d;
            for (int i = 0; i < n; i++)
            {
                sum += _ms[i];
            }

            {
                double meanValue = sum / n;
                if (RuleLog.Due("TickStats.Mean:115", 2d))
                {
                    RuleLog.Every("TickStats.Mean:115", 2d, $"TickStats.Mean: returns {meanValue} (line 115)");
                }

                return meanValue;
            }
        }
    }

    /// The mean allocated bytes per held tick (ticks with a collection included: they only ever make it smaller).
    /// Expected outcome: 0 without samples.
    internal double MeanBytes
    {
        get
        {
            int n = Count;
            if (n == 0)
            {
                {
                    double meanBytes = 0d;
                    if (RuleLog.Due("TickStats.MeanBytes:127", 2d))
                    {
                        RuleLog.Every("TickStats.MeanBytes:127", 2d,
                            $"TickStats.MeanBytes: returns {meanBytes} (line 127)");
                    }

                    return meanBytes;
                }
            }

            long sum = 0;
            for (int i = 0; i < n; i++)
            {
                sum += _bytes[i];
            }

            {
                double meanBytesResult = (double)sum / n;
                if (RuleLog.Due("TickStats.MeanBytes:136", 2d))
                {
                    RuleLog.Every("TickStats.MeanBytes:136", 2d,
                        $"TickStats.MeanBytes: returns {meanBytesResult} (line 136)");
                }

                return meanBytesResult;
            }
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

            {
                long maxBytes = m;
                if (RuleLog.Due("TickStats.MaxBytes:154", 2d))
                {
                    RuleLog.Every("TickStats.MaxBytes:154", 2d,
                        $"TickStats.MaxBytes: returns {maxBytes} (line 154)");
                }

                return maxBytes;
            }
        }
    }

    /// Adds one tick. Expected outcome: Count grows by one until the ring is full, then the oldest sample is replaced.
    internal void Add(double ms, long allocatedBytes, bool collected)
    {
        if (RuleLog.Due("TickStats.Add", 5d))
        {
            RuleLog.Every("TickStats.Add", 5d,
                $"TickStats.Add(ms={ms:F3}, allocatedBytes={allocatedBytes}, collected={collected})");
        }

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
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TickStats.Clear: forgets {Count} held tick(s), {Total} added in all");
        }

        _next = 0;
        Total = 0;
        WithCollection = 0;
    }

    /// The tick time under which `percent` per cent of the held ticks ran (nearest rank). Expected outcome: 0 without
    /// samples;
    /// the largest sample at 100.
    internal double Percentile(double percent)
    {
        if (RuleLog.Due("TickStats.Percentile", 5d))
        {
            RuleLog.Every("TickStats.Percentile", 5d, $"TickStats.Percentile(percent={percent}) over {Count} tick(s)");
        }

        int n = Count;
        if (n == 0)
        {
            {
                double percentileResult = 0d;
                if (RuleLog.Due("TickStats.Percentile:58", 2d))
                {
                    RuleLog.Every("TickStats.Percentile:58", 2d,
                        $"TickStats.Percentile: returns {percentileResult} (line 58)");
                }

                return percentileResult;
            }
        }

        double[] copy = new double[n];
        Array.Copy(_ms, copy, n);
        Array.Sort(copy);
        {
            double percentileValue = copy[RankIndex(n, percent)];
            if (RuleLog.Due("TickStats.Percentile:64", 2d))
            {
                RuleLog.Every("TickStats.Percentile:64", 2d,
                    $"TickStats.Percentile: returns {percentileValue} (line 64)");
            }

            return percentileValue;
        }
    }

    /// Nearest-rank index of a percentile in a sorted list of n values: ceil(percent / 100 * n) - 1, kept inside the
    /// list.
    internal static int RankIndex(int n, double percent)
    {
        if (RuleLog.Due("TickStats.RankIndex", 5d))
        {
            RuleLog.Every("TickStats.RankIndex", 5d, $"TickStats.RankIndex(n={n}, percent={percent})");
        }

        if (n <= 0)
        {
            {
                int rankIndex = 0;
                if (RuleLog.Due("TickStats.RankIndex:73", 2d))
                {
                    RuleLog.Every("TickStats.RankIndex:73", 2d,
                        $"TickStats.RankIndex: returns {rankIndex} (line 73)");
                }

                return rankIndex;
            }
        }

        int rank = (int)Math.Ceiling(percent / 100d * n) - 1;
        {
            int max = Math.Max(0, Math.Min(n - 1, rank));
            if (RuleLog.Due("TickStats.RankIndex:77", 2d))
            {
                RuleLog.Every("TickStats.RankIndex:77", 2d, $"TickStats.RankIndex: returns {max} (line 77)");
            }

            return max;
        }
    }

    /// One line for the log. Expected outcome: names count, mean, p50 / p95 / p99, worst and the allocation per tick.
    public override string ToString()
    {
        if (RuleLog.Due("TickStats.ToString", 5d))
        {
            RuleLog.Every("TickStats.ToString", 5d, $"TickStats.ToString: {Count} tick(s) held");
        }

        {
            string toString =
                $"{Count} tick(s): mean {Mean:F3} ms, p50 {Percentile(50d):F3}, p95 {Percentile(95d):F3}, " +
                $"p99 {Percentile(99d):F3}, worst {Max:F3} ms; allocation per tick: mean {MeanBytes:F0} B, " +
                $"worst {MaxBytes} B, {WithCollection} tick(s) with a GC";
            if (RuleLog.Due("TickStats.ToString:162", 2d))
            {
                RuleLog.Every("TickStats.ToString:162", 2d, $"TickStats.ToString: returns {toString} (line 162)");
            }

            return toString;
        }
    }
}

/// <summary>
///     The named <see cref="TickStats" /> of every hot path (Plugin.Run records each tick here while
///     <see cref="Enabled" />). Off by default: the production path pays one bool test.
/// </summary>
internal static class TickStatsBook
{
    private static readonly Dictionary<string, TickStats> Books = new();

    /// Whether Plugin.Run records. Set by the test hooks (stt.tickStatsStart / Stop).
    internal static bool Enabled { get; set; }

    /// Records one tick of `name`. Expected outcome: the stats of `name` (created at the first tick) hold the sample.
    internal static void Record(string name, double ms, long allocatedBytes, bool collected)
    {
        if (RuleLog.Due("TickStatsBook.Record", 5d))
        {
            RuleLog.Every("TickStatsBook.Record", 5d,
                $"TickStatsBook.Record(name={name}, ms={ms:F3}, allocatedBytes={allocatedBytes}, " +
                $"collected={collected})");
        }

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
        if (RuleLog.Due("TickStatsBook.Get", 5d))
        {
            RuleLog.Every("TickStatsBook.Get", 5d, $"TickStatsBook.Get(name={name})");
        }

        TickStats s;
        {
            TickStats getResult = Books.TryGetValue(name ?? "", out s) ? s : null;
            if (RuleLog.Due("TickStatsBook.Get:196", 2d))
            {
                RuleLog.Every("TickStatsBook.Get:196", 2d, $"TickStatsBook.Get: returns {getResult} (line 196)");
            }

            return getResult;
        }
    }

    /// The names recorded so far, sorted. Expected outcome: empty after Reset.
    internal static List<string> Names()
    {
        if (RuleLog.Due("TickStatsBook.Names", 5d))
        {
            RuleLog.Every("TickStatsBook.Names", 5d, $"TickStatsBook.Names: {Books.Count} name(s)");
        }

        var names = new List<string>(Books.Keys);
        names.Sort(StringComparer.Ordinal);
        {
            List<string> namesResult = names;
            if (RuleLog.Due("TickStatsBook.Names:205", 2d))
            {
                RuleLog.Every("TickStatsBook.Names:205", 2d,
                    $"TickStatsBook.Names: returns {namesResult} (line 205)");
            }

            return namesResult;
        }
    }

    /// Forgets every recorded tick (the names too). Expected outcome: no names left.
    internal static void Reset()
    {
        if (RuleLog.Due("TickStatsBook.Reset", 5d))
        {
            RuleLog.Every("TickStatsBook.Reset", 5d, $"TickStatsBook.Reset: forgets {Books.Count} name(s)");
        }

        Books.Clear();
    }
}
