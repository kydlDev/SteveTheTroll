// ScanBudget.cs - 2026-11-27 (user: "move more decisions into pure classes"): the game-free decisions of ...

using System;

namespace SteveTheTroll.Core;

/// <summary>
///     2026-11-27 (user: "move more decisions into pure classes"): the game-free decisions of the time-budgeted scans
///     (BackpackPickup's drop scan, the TrollRegistry / TrollLedger world scan, the slow-pass warnings). The game
///     classes only read the clock and the game; WHEN to stop, WHERE to go on next tick and WHEN a pass counts as slow
///     are answered here, so unit tests and BenchmarkDotNet can reach them.
/// </summary>
internal static class ScanBudget
{
    private const double LogSeconds = 5d;

    /// The clock is read once per this many scanned items (reading it every item costs more than the item itself). A
    /// power of two: the check is a mask.
    internal const int CheckEvery = 32;

    /// A BackpackPickup pass (all trolls, drop scan and collecting) that took this long is logged once with its stages.
    internal const double SlowPickupMs = 4.0;

    /// A TrollRegistry tick (ledger scan slice, frozen watch, ledger tick, refresh) that took this long is logged once
    /// with its stages.
    internal const double SlowTickMs = 5.0;

    /// Whether the scan has to stop now. `scanned` counts the items looked at so far (this one included). Expected
    /// outcome: false between the clock checks (the clock value is not even looked at), and from a check on true
    /// exactly when the budget is used up.
    internal static bool ShouldStop(int scanned, double elapsedMs, double budgetMs)
    {
        if (RuleLog.Due("ScanBudget.ShouldStop", LogSeconds))
        {
            RuleLog.Every("ScanBudget.ShouldStop", LogSeconds,
                $"ScanBudget.ShouldStop(scanned={scanned}, elapsedMs={elapsedMs:F2}, budgetMs={budgetMs:F2})");
        }

        if ((scanned & (CheckEvery - 1)) != 0)
        {
            const bool shouldStop = false;
            if (RuleLog.Due("ScanBudget.ShouldStop:28", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ScanBudget.ShouldStop:28", RuleLog.StatusSeconds,
                    $"ScanBudget.ShouldStop: returns {shouldStop}");
            }

            return shouldStop;
        }

        bool shouldStopResult = elapsedMs >= budgetMs;
        if (RuleLog.Due("ScanBudget.ShouldStop:31", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ScanBudget.ShouldStop:31", RuleLog.StatusSeconds,
                $"ScanBudget.ShouldStop: returns {shouldStopResult}");
        }

        return shouldStopResult;
    }

    /// Whether the budget is used up (checked between the units of work that are not counted, e.g. one troll's
    /// collect). Expected outcome: true at and above the budget.
    internal static bool OutOfTime(double elapsedMs, double budgetMs)
    {
        if (RuleLog.Due("ScanBudget.OutOfTime", LogSeconds))
        {
            RuleLog.Every("ScanBudget.OutOfTime", LogSeconds,
                $"ScanBudget.OutOfTime(elapsedMs={elapsedMs:F2}, budgetMs={budgetMs:F2})");
        }

        bool outOfTime = elapsedMs >= budgetMs;
        if (RuleLog.Due("ScanBudget.OutOfTime:38", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ScanBudget.OutOfTime:38", RuleLog.StatusSeconds,
                $"ScanBudget.OutOfTime: returns {outOfTime}");
        }

        return outOfTime;
    }

    /// Whether a pass of `totalMs` is worth a warning. Expected outcome: true at and above the threshold.
    internal static bool IsSlow(double totalMs, double thresholdMs)
    {
        if (RuleLog.Due("ScanBudget.IsSlow", LogSeconds))
        {
            RuleLog.Every("ScanBudget.IsSlow", LogSeconds,
                $"ScanBudget.IsSlow(totalMs={totalMs:F2}, thresholdMs={thresholdMs:F2})");
        }

        bool isSlow = totalMs >= thresholdMs;
        if (RuleLog.Due("ScanBudget.IsSlow:45", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ScanBudget.IsSlow:45", RuleLog.StatusSeconds, $"ScanBudget.IsSlow: returns {isSlow}");
        }

        return isSlow;
    }

    /// The index a scan over `total` items starts at this tick, given where the last one stopped. A list that shrank or
    /// grew since then keeps the start inside it. Expected outcome: 0 for an empty list or a start of 0; otherwise the
    /// cursor modulo the list size.
    internal static int StartIndex(int cursor, int total)
    {
        if (RuleLog.Due("ScanBudget.StartIndex", LogSeconds))
        {
            RuleLog.Every("ScanBudget.StartIndex", LogSeconds,
                $"ScanBudget.StartIndex(cursor={cursor}, total={total})");
        }

        if (total <= 0 || cursor <= 0)
        {
            const int startIndex = 0;
            if (RuleLog.Due("ScanBudget.StartIndex:55", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ScanBudget.StartIndex:55", RuleLog.StatusSeconds,
                    $"ScanBudget.StartIndex: returns {startIndex}");
            }

            return startIndex;
        }

        int startIndexResult = cursor % total;
        if (RuleLog.Due("ScanBudget.StartIndex:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ScanBudget.StartIndex:58", RuleLog.StatusSeconds,
                $"ScanBudget.StartIndex: returns {startIndexResult}");
        }

        return startIndexResult;
    }

    /// The cursor for the next tick after `scanned` items were looked at from `start` in a list of `total`. A pass that
    /// covered the whole list starts again at 0. Expected outcome: (start + scanned) modulo total, and 0 when
    /// everything was covered or the list is empty.
    internal static int NextCursor(int start, int scanned, int total)
    {
        if (RuleLog.Due("ScanBudget.NextCursor", LogSeconds))
        {
            RuleLog.Every("ScanBudget.NextCursor", LogSeconds,
                $"ScanBudget.NextCursor(start={start}, scanned={scanned}, total={total})");
        }

        if (total <= 0 || scanned >= total)
        {
            const int nextCursor = 0;
            if (RuleLog.Due("ScanBudget.NextCursor:68", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ScanBudget.NextCursor:68", RuleLog.StatusSeconds,
                    $"ScanBudget.NextCursor: returns {nextCursor}");
            }

            return nextCursor;
        }

        int nextCursorResult = (start + scanned) % total;
        if (RuleLog.Due("ScanBudget.NextCursor:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ScanBudget.NextCursor:71", RuleLog.StatusSeconds,
                $"ScanBudget.NextCursor: returns {nextCursorResult}");
        }

        return nextCursorResult;
    }

    /// Whether the scan covered every item of the list this tick (then the per-tick results are complete). Expected
    /// outcome: true when scanned reaches the list size.
    internal static bool Covered(int scanned, int total)
    {
        if (RuleLog.Due("ScanBudget.Covered", LogSeconds))
        {
            RuleLog.Every("ScanBudget.Covered", LogSeconds, $"ScanBudget.Covered(scanned={scanned}, total={total})");
        }

        bool coveredResult = scanned >= total;
        if (RuleLog.Due("ScanBudget.Covered:78", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ScanBudget.Covered:78", RuleLog.StatusSeconds,
                $"ScanBudget.Covered: returns {coveredResult}");
        }

        return coveredResult;
    }

    /// How many items the scan may look at this tick when it is spread over `ticksPerPass` ticks (event-driven / sliced
    /// polling instead of one big pass). Expected outcome: ceil(total / ticksPerPass), at least `minSlice` (or the
    /// whole list when it is smaller), never above the list size.
    internal static int SliceSize(int total, int ticksPerPass, int minSlice)
    {
        if (RuleLog.Due("ScanBudget.SliceSize", LogSeconds))
        {
            RuleLog.Every("ScanBudget.SliceSize", LogSeconds,
                $"ScanBudget.SliceSize(total={total}, ticksPerPass={ticksPerPass}, minSlice={minSlice})");
        }

        if (total <= 0)
        {
            const int sliceSize = 0;
            if (RuleLog.Due("ScanBudget.SliceSize:88", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ScanBudget.SliceSize:88", RuleLog.StatusSeconds,
                    $"ScanBudget.SliceSize: returns {sliceSize}");
            }

            return sliceSize;
        }

        int ticks = Math.Max(1, ticksPerPass);
        int slice = (total + ticks - 1) / ticks;
        int min = Math.Min(total, Math.Max(slice, minSlice));
        if (RuleLog.Due("ScanBudget.SliceSize:93", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ScanBudget.SliceSize:93", RuleLog.StatusSeconds, $"ScanBudget.SliceSize: returns {min}");
        }

        return min;
    }
}
