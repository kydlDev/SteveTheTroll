using System;

namespace SteveTheTroll.Core;

/// <summary>
///     2026-11-27 (user: "move more decisions into pure classes"): the game-free decisions of the time-budgeted scans (BackpackPickup's drop scan, the
///     TrollRegistry / TrollLedger world scan, the slow-pass warnings). The game classes only read the clock and the game; WHEN to stop, WHERE to go on
///     next tick and WHEN a pass counts as slow are answered here, so unit tests and BenchmarkDotNet can reach them.
/// </summary>
internal static class ScanBudget
{
    /// The clock is read once per this many scanned items (reading it every item costs more than the item itself). A power of two: the check is a mask.
    internal const int CheckEvery = 32;

    /// A BackpackPickup pass (all trolls, drop scan and collecting) that took this long is logged once with its stages.
    internal const double SlowPickupMs = 4.0;

    /// A TrollRegistry tick (ledger scan slice, frozen watch, ledger tick, refresh) that took this long is logged once with its stages.
    internal const double SlowTickMs = 5.0;

    /// Whether the scan has to stop now. `scanned` counts the items looked at so far (this one included). Expected outcome: false between the clock checks
    /// (the clock value is not even looked at), and from a check on true exactly when the budget is used up.
    internal static bool ShouldStop(int scanned, double elapsedMs, double budgetMs)
    {
        if (RuleLog.Due("ScanBudget.ShouldStop", 5d)) RuleLog.Every("ScanBudget.ShouldStop", 5d, $"ScanBudget.ShouldStop(scanned={scanned}, elapsedMs={elapsedMs:F2}, budgetMs={budgetMs:F2})");
        if ((scanned & (CheckEvery - 1)) != 0)
        {
            { var returnedAt28 = false; if (RuleLog.Due("ScanBudget.ShouldStop:28", 2d)) RuleLog.Every("ScanBudget.ShouldStop:28", 2d, $"ScanBudget.ShouldStop: returns {returnedAt28} (line 28)"); return returnedAt28; }
        }

        { var returnedAt31 = elapsedMs >= budgetMs; if (RuleLog.Due("ScanBudget.ShouldStop:31", 2d)) RuleLog.Every("ScanBudget.ShouldStop:31", 2d, $"ScanBudget.ShouldStop: returns {returnedAt31} (line 31)"); return returnedAt31; }
    }

    /// Whether the budget is used up (checked between the units of work that are not counted, e.g. one troll's collect). Expected outcome: true at and above the budget.
    internal static bool OutOfTime(double elapsedMs, double budgetMs)
    {
        if (RuleLog.Due("ScanBudget.OutOfTime", 5d)) RuleLog.Every("ScanBudget.OutOfTime", 5d, $"ScanBudget.OutOfTime(elapsedMs={elapsedMs:F2}, budgetMs={budgetMs:F2})");
        { var returnedAt38 = elapsedMs >= budgetMs; if (RuleLog.Due("ScanBudget.OutOfTime:38", 2d)) RuleLog.Every("ScanBudget.OutOfTime:38", 2d, $"ScanBudget.OutOfTime: returns {returnedAt38} (line 38)"); return returnedAt38; }
    }

    /// Whether a pass of `totalMs` is worth a warning. Expected outcome: true at and above the threshold.
    internal static bool IsSlow(double totalMs, double thresholdMs)
    {
        if (RuleLog.Due("ScanBudget.IsSlow", 5d)) RuleLog.Every("ScanBudget.IsSlow", 5d, $"ScanBudget.IsSlow(totalMs={totalMs:F2}, thresholdMs={thresholdMs:F2})");
        { var returnedAt45 = totalMs >= thresholdMs; if (RuleLog.Due("ScanBudget.IsSlow:45", 2d)) RuleLog.Every("ScanBudget.IsSlow:45", 2d, $"ScanBudget.IsSlow: returns {returnedAt45} (line 45)"); return returnedAt45; }
    }

    /// The index a scan over `total` items starts at this tick, given where the last one stopped. A list that shrank or grew since then keeps the start inside it.
    /// Expected outcome: 0 for an empty list or a start of 0; otherwise the cursor modulo the list size.
    internal static int StartIndex(int cursor, int total)
    {
        if (RuleLog.Due("ScanBudget.StartIndex", 5d)) RuleLog.Every("ScanBudget.StartIndex", 5d, $"ScanBudget.StartIndex(cursor={cursor}, total={total})");
        if (total <= 0 || cursor <= 0)
        {
            { var returnedAt55 = 0; if (RuleLog.Due("ScanBudget.StartIndex:55", 2d)) RuleLog.Every("ScanBudget.StartIndex:55", 2d, $"ScanBudget.StartIndex: returns {returnedAt55} (line 55)"); return returnedAt55; }
        }

        { var returnedAt58 = cursor % total; if (RuleLog.Due("ScanBudget.StartIndex:58", 2d)) RuleLog.Every("ScanBudget.StartIndex:58", 2d, $"ScanBudget.StartIndex: returns {returnedAt58} (line 58)"); return returnedAt58; }
    }

    /// The cursor for the next tick after `scanned` items were looked at from `start` in a list of `total`. A pass that covered the whole list starts again at 0.
    /// Expected outcome: (start + scanned) modulo total, and 0 when everything was covered or the list is empty.
    internal static int NextCursor(int start, int scanned, int total)
    {
        if (RuleLog.Due("ScanBudget.NextCursor", 5d)) RuleLog.Every("ScanBudget.NextCursor", 5d, $"ScanBudget.NextCursor(start={start}, scanned={scanned}, total={total})");
        if (total <= 0 || scanned >= total)
        {
            { var returnedAt68 = 0; if (RuleLog.Due("ScanBudget.NextCursor:68", 2d)) RuleLog.Every("ScanBudget.NextCursor:68", 2d, $"ScanBudget.NextCursor: returns {returnedAt68} (line 68)"); return returnedAt68; }
        }

        { var returnedAt71 = (start + scanned) % total; if (RuleLog.Due("ScanBudget.NextCursor:71", 2d)) RuleLog.Every("ScanBudget.NextCursor:71", 2d, $"ScanBudget.NextCursor: returns {returnedAt71} (line 71)"); return returnedAt71; }
    }

    /// Whether the scan covered every item of the list this tick (then the per-tick results are complete). Expected outcome: true when scanned reaches the list size.
    internal static bool Covered(int scanned, int total)
    {
        if (RuleLog.Due("ScanBudget.Covered", 5d)) RuleLog.Every("ScanBudget.Covered", 5d, $"ScanBudget.Covered(scanned={scanned}, total={total})");
        { var returnedAt78 = scanned >= total; if (RuleLog.Due("ScanBudget.Covered:78", 2d)) RuleLog.Every("ScanBudget.Covered:78", 2d, $"ScanBudget.Covered: returns {returnedAt78} (line 78)"); return returnedAt78; }
    }

    /// How many items the scan may look at this tick when it is spread over `ticksPerPass` ticks (event-driven / sliced polling instead of one big pass).
    /// Expected outcome: ceil(total / ticksPerPass), at least `minSlice` (or the whole list when it is smaller), never above the list size.
    internal static int SliceSize(int total, int ticksPerPass, int minSlice)
    {
        if (RuleLog.Due("ScanBudget.SliceSize", 5d)) RuleLog.Every("ScanBudget.SliceSize", 5d, $"ScanBudget.SliceSize(total={total}, ticksPerPass={ticksPerPass}, minSlice={minSlice})");
        if (total <= 0)
        {
            { var returnedAt88 = 0; if (RuleLog.Due("ScanBudget.SliceSize:88", 2d)) RuleLog.Every("ScanBudget.SliceSize:88", 2d, $"ScanBudget.SliceSize: returns {returnedAt88} (line 88)"); return returnedAt88; }
        }

        int ticks = Math.Max(1, ticksPerPass);
        int slice = (total + ticks - 1) / ticks;
        { var returnedAt93 = Math.Min(total, Math.Max(slice, minSlice)); if (RuleLog.Due("ScanBudget.SliceSize:93", 2d)) RuleLog.Every("ScanBudget.SliceSize:93", 2d, $"ScanBudget.SliceSize: returns {returnedAt93} (line 93)"); return returnedAt93; }
    }
}
