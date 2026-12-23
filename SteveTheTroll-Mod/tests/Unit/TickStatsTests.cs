// TickStatsTests.cs - 2026-11-27: TickStats / TickStatsBook, the per-tick time and allocation statistics the ...

using SteveTheTroll.Core;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     2026-11-27: TickStats / TickStatsBook, the per-tick time and allocation statistics the lab perf suite asserts
///     (p95 / p99, bytes per tick).
/// </summary>
[TestFixture]
public class TickStatsTests
{
    internal static TickStats Filled(params double[] ms)
    {
        var s = new TickStats();
        foreach (double m in ms)
        {
            s.Add(m, 0, false);
        }

        return s;
    }

    [Test]
    public void Empty_AnswersZeroEverywhere()
    {
        var s = new TickStats();
        Assert.That(s.Count, Is.EqualTo(0));
        Assert.That(s.Total, Is.EqualTo(0));
        Assert.That(s.Percentile(95d), Is.EqualTo(0d));
        Assert.That(s.Max, Is.EqualTo(0d));
        Assert.That(s.Mean, Is.EqualTo(0d));
        Assert.That(s.MeanBytes, Is.EqualTo(0d));
        Assert.That(s.MaxBytes, Is.EqualTo(0));
    }

    [TestCase(0, 100d, 0)]
    [TestCase(10, 0d, 0)]
    [TestCase(10, 50d, 4)]
    [TestCase(10, 95d, 9)]
    [TestCase(10, 99d, 9)]
    [TestCase(10, 100d, 9)]
    [TestCase(10, 10d, 0)]
    [TestCase(10, 11d, 1)]
    [TestCase(100, 95d, 94)]
    [TestCase(100, 99d, 98)]
    [TestCase(1, 99d, 0)]
    [TestCase(4, 250d, 3)]
    [TestCase(4, -5d, 0)]
    public void RankIndex_IsTheNearestRankInsideTheList(int n, double percent, int expected)
    {
        Assert.That(TickStats.RankIndex(n, percent), Is.EqualTo(expected));
    }

    [Test]
    public void Percentile_OfOneToHundred_IsTheNearestRank()
    {
        double[] v = new double[100];
        for (int i = 0; i < 100; i++)
        {
            v[i] = 100 - i; // added in descending order: the percentile sorts
        }

        TickStats s = Filled(v);
        Assert.That(s.Percentile(50d), Is.EqualTo(50d));
        Assert.That(s.Percentile(95d), Is.EqualTo(95d));
        Assert.That(s.Percentile(99d), Is.EqualTo(99d));
        Assert.That(s.Percentile(100d), Is.EqualTo(100d));
        Assert.That(s.Max, Is.EqualTo(100d));
    }

    [Test]
    public void MeanAndMax_OfAFewTicks()
    {
        TickStats s = Filled(1d, 2d, 6d);
        Assert.That(s.Mean, Is.EqualTo(3d).Within(1e-9));
        Assert.That(s.Max, Is.EqualTo(6d));
        Assert.That(s.Count, Is.EqualTo(3));
    }

    [Test]
    public void Allocation_IsAveragedAndTheWorstIsKept_NegativeBytesCountAsZero()
    {
        var s = new TickStats();
        s.Add(1d, 100, false);
        s.Add(1d, 300, false);
        s.Add(1d, -5000, true); // the GC freed more than the tick allocated
        Assert.That(s.MeanBytes, Is.EqualTo(400d / 3d).Within(1e-9));
        Assert.That(s.MaxBytes, Is.EqualTo(300));
        Assert.That(s.WithCollection, Is.EqualTo(1));
    }

    [Test]
    public void TheRingKeepsTheLastCapacitySamples()
    {
        var s = new TickStats();
        for (int i = 0; i < TickStats.Capacity + 10; i++)
        {
            s.Add(i < TickStats.Capacity ? 1d : 9d, 0,
                false); // the first 10 overwritten samples are 1 ms, the 10 newest are 9 ms
        }

        Assert.That(s.Total, Is.EqualTo(TickStats.Capacity + 10));
        Assert.That(s.Count, Is.EqualTo(TickStats.Capacity), "never more than the ring holds");
        Assert.That(s.Max, Is.EqualTo(9d));
        Assert.That(s.Mean, Is.EqualTo((9d * 10 + 1d * (TickStats.Capacity - 10)) / TickStats.Capacity).Within(1e-9),
            "the ten oldest samples are gone");
    }

    [Test]
    public void ExactlyCapacitySamples_FillTheRingWithoutWrapping()
    {
        var s = new TickStats();
        for (int i = 0; i < TickStats.Capacity; i++)
        {
            s.Add(2d, 0, false);
        }

        Assert.That(s.Count, Is.EqualTo(TickStats.Capacity));
        Assert.That(s.Mean, Is.EqualTo(2d).Within(1e-9));
    }

    [Test]
    public void Clear_ForgetsEverything()
    {
        TickStats s = Filled(5d, 6d, 7d);
        s.Add(1d, 10, true);
        s.Clear();
        Assert.That(s.Count, Is.EqualTo(0));
        Assert.That(s.Total, Is.EqualTo(0));
        Assert.That(s.WithCollection, Is.EqualTo(0));
        Assert.That(s.Max, Is.EqualTo(0d));
        s.Add(3d, 0, false);
        Assert.That(s.Max, Is.EqualTo(3d), "adding after Clear starts at the front");
        Assert.That(s.Count, Is.EqualTo(1));
    }

    [Test]
    public void ToString_NamesCountPercentilesWorstAndAllocation()
    {
        var s = new TickStats();
        for (int i = 1; i <= 100; i++)
        {
            s.Add(i / 1000d, 100, i == 1);
        }

        Assert.That(s.ToString(),
            Is.EqualTo(
                "100 tick(s): mean 0.051 ms, p50 0.050, p95 0.095, p99 0.099, worst 0.100 ms; allocation per tick: " +
                "mean 100 B, worst 100 B, 1 tick(s) with a GC"));
    }

    [Test]
    public void Book_RecordsPerNameAndForgetsOnReset()
    {
        TickStatsBook.Reset();
        try
        {
            Assert.That(TickStatsBook.Get("nothing"), Is.Null);
            Assert.That(TickStatsBook.Get(null), Is.Null, "a null name is just unknown");
            TickStatsBook.Record("b", 2d, 10, false);
            TickStatsBook.Record("a", 1d, 20, true);
            TickStatsBook.Record("b", 4d, 30, false);
            Assert.That(TickStatsBook.Names(), Is.EqualTo(new[] { "a", "b" }), "sorted");
            Assert.That(TickStatsBook.Get("b").Count, Is.EqualTo(2));
            Assert.That(TickStatsBook.Get("b").Mean, Is.EqualTo(3d).Within(1e-9));
            Assert.That(TickStatsBook.Get("a").WithCollection, Is.EqualTo(1));
            TickStatsBook.Reset();
            Assert.That(TickStatsBook.Names(), Is.Empty);
            Assert.That(TickStatsBook.Get("a"), Is.Null);
        }
        finally
        {
            TickStatsBook.Reset();
        }
    }

    [Test]
    public void Book_IsOffUntilSwitchedOn()
    {
        bool before = TickStatsBook.Enabled;
        try
        {
            TickStatsBook.Enabled = false;
            Assert.That(TickStatsBook.Enabled, Is.False);
            TickStatsBook.Enabled = true;
            Assert.That(TickStatsBook.Enabled, Is.True);
        }
        finally
        {
            TickStatsBook.Enabled = before;
        }
    }
}
