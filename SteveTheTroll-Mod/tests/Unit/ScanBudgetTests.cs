// ScanBudgetTests.cs - 2026-11-27: ScanBudget, the game-free decisions of the time-budgeted scans ...

using SteveTheTroll.Core;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     2026-11-27: ScanBudget, the game-free decisions of the time-budgeted scans (BackpackPickup drop scan,
///     TrollRegistry / TrollLedger scan, slow-pass warnings).
/// </summary>
[TestFixture]
public class ScanBudgetTests
{
    [Test]
    public void Constants_AreWhatTheScansAssume()
    {
        Assert.That(ScanBudget.CheckEvery, Is.EqualTo(32), "a power of two: the check is a mask");
        Assert.That(ScanBudget.SlowPickupMs, Is.EqualTo(4.0));
        Assert.That(ScanBudget.SlowTickMs, Is.EqualTo(5.0));
    }

    [TestCase(1, 100.0, 6.0)]
    [TestCase(31, 100.0, 6.0)]
    [TestCase(33, 100.0, 6.0)]
    [TestCase(63, 100.0, 6.0)]
    public void ShouldStop_BetweenClockChecks_IsFalseWhateverTheClockSays(int scanned, double elapsed, double budget)
    {
        Assert.That(ScanBudget.ShouldStop(scanned, elapsed, budget), Is.False);
    }

    [TestCase(32)]
    [TestCase(64)]
    [TestCase(3200)]
    public void ShouldStop_AtAClockCheck_StopsExactlyAtTheBudget(int scanned)
    {
        Assert.That(ScanBudget.ShouldStop(scanned, 5.99, 6.0), Is.False, "budget not used up");
        Assert.That(ScanBudget.ShouldStop(scanned, 6.0, 6.0), Is.True, "used up at the budget");
        Assert.That(ScanBudget.ShouldStop(scanned, 6.01, 6.0), Is.True);
    }

    [Test]
    public void ShouldStop_ZeroScanned_IsACheckToo()
    {
        Assert.That(ScanBudget.ShouldStop(0, 7.0, 6.0), Is.True,
            "0 is a multiple of the interval: the clock is looked at");
        Assert.That(ScanBudget.ShouldStop(0, 1.0, 6.0), Is.False);
    }

    [Test]
    public void OutOfTime_IsTrueAtAndAboveTheBudget()
    {
        Assert.That(ScanBudget.OutOfTime(5.99, 6.0), Is.False);
        Assert.That(ScanBudget.OutOfTime(6.0, 6.0), Is.True);
        Assert.That(ScanBudget.OutOfTime(6.5, 6.0), Is.True);
        Assert.That(ScanBudget.OutOfTime(0.0, 0.0), Is.True, "a zero budget is always used up");
    }

    [Test]
    public void IsSlow_IsTrueAtAndAboveTheThreshold()
    {
        Assert.That(ScanBudget.IsSlow(3.99, ScanBudget.SlowPickupMs), Is.False);
        Assert.That(ScanBudget.IsSlow(4.0, ScanBudget.SlowPickupMs), Is.True);
        Assert.That(ScanBudget.IsSlow(4.99, ScanBudget.SlowTickMs), Is.False);
        Assert.That(ScanBudget.IsSlow(5.0, ScanBudget.SlowTickMs), Is.True);
        Assert.That(ScanBudget.IsSlow(15.0, ScanBudget.SlowTickMs), Is.True);
    }

    [Test]
    public void StartIndex_KeepsTheCursorInsideTheList()
    {
        Assert.That(ScanBudget.StartIndex(0, 10), Is.EqualTo(0));
        Assert.That(ScanBudget.StartIndex(7, 10), Is.EqualTo(7));
        Assert.That(ScanBudget.StartIndex(10, 10), Is.EqualTo(0), "the list is exactly as long as the cursor: wrap");
        Assert.That(ScanBudget.StartIndex(23, 10), Is.EqualTo(3), "the list shrank since the last tick");
        Assert.That(ScanBudget.StartIndex(5, 0), Is.EqualTo(0), "empty list");
        Assert.That(ScanBudget.StartIndex(-3, 10), Is.EqualTo(0), "a negative cursor starts at the front");
        Assert.That(ScanBudget.StartIndex(1, 1), Is.EqualTo(0));
    }

    [Test]
    public void NextCursor_GoesOnWhereTheScanStopped()
    {
        Assert.That(ScanBudget.NextCursor(0, 40, 100), Is.EqualTo(40));
        Assert.That(ScanBudget.NextCursor(40, 40, 100), Is.EqualTo(80));
        Assert.That(ScanBudget.NextCursor(80, 40, 100), Is.EqualTo(20),
            "a partial pass runs over the end of the list and goes on at the front");
        Assert.That(ScanBudget.NextCursor(90, 20, 100), Is.EqualTo(10), "a partial pass wraps over the end");
        Assert.That(ScanBudget.NextCursor(30, 99, 100), Is.EqualTo(29));
        Assert.That(ScanBudget.NextCursor(30, 100, 100), Is.EqualTo(0), "everything covered");
        Assert.That(ScanBudget.NextCursor(30, 250, 100), Is.EqualTo(0));
        Assert.That(ScanBudget.NextCursor(0, 0, 100), Is.EqualTo(0), "nothing scanned: the cursor stays");
        Assert.That(ScanBudget.NextCursor(12, 0, 100), Is.EqualTo(12));
        Assert.That(ScanBudget.NextCursor(5, 3, 0), Is.EqualTo(0), "empty list");
    }

    [Test]
    public void Covered_IsTrueWhenEveryItemWasScanned()
    {
        Assert.That(ScanBudget.Covered(99, 100), Is.False);
        Assert.That(ScanBudget.Covered(100, 100), Is.True);
        Assert.That(ScanBudget.Covered(0, 0), Is.True, "an empty list is covered");
        Assert.That(ScanBudget.Covered(150, 100), Is.True);
    }

    [Test]
    public void SliceSize_SpreadsTheListOverTheTicks()
    {
        Assert.That(ScanBudget.SliceSize(100, 10, 1), Is.EqualTo(10));
        Assert.That(ScanBudget.SliceSize(101, 10, 1), Is.EqualTo(11), "rounded up: ten ticks cover all 101");
        Assert.That(ScanBudget.SliceSize(100, 1, 1), Is.EqualTo(100));
        Assert.That(ScanBudget.SliceSize(100, 0, 1), Is.EqualTo(100), "no ticks given: one pass");
        Assert.That(ScanBudget.SliceSize(100, -4, 1), Is.EqualTo(100));
        Assert.That(ScanBudget.SliceSize(100, 100, 8), Is.EqualTo(8), "never below the minimum slice");
        Assert.That(ScanBudget.SliceSize(5, 100, 8), Is.EqualTo(5),
            "a list smaller than the minimum slice is scanned whole");
        Assert.That(ScanBudget.SliceSize(0, 10, 8), Is.EqualTo(0), "empty list");
        Assert.That(ScanBudget.SliceSize(-3, 10, 8), Is.EqualTo(0));
        Assert.That(ScanBudget.SliceSize(1, 1, 1), Is.EqualTo(1));
    }

    [Test]
    public void ACursorScanCoversEveryItemWithinAFewTicks()
    {
        // the BackpackPickup loop in miniature: 100 items, 30 per tick; the cursor must reach every index
        const int total = 100;
        bool[] seen = new bool[total];
        int cursor = 0;
        for (int tick = 0; tick < 4; tick++)
        {
            int start = ScanBudget.StartIndex(cursor, total);
            int scanned = 30;
            for (int i = 0; i < scanned; i++)
            {
                seen[(start + i) % total] = true;
            }

            cursor = ScanBudget.NextCursor(start, scanned, total);
        }

        Assert.That(seen, Has.All.True, "four ticks of 30 cover 100 items without skipping one");
    }
}
