using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Home.Domain;
using SteveTheTroll.Features.Trolls.Movement.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Domain;

namespace SteveTheTroll.Benchmarks;

/// <summary>
///     Coverage suite (skill `microbenchmarking`, use case 1): the game-free rules that run per tick and per troll.
///     Comparison axis: scale (the number of chests / goals) and, after a change, builds (before / after). Inputs are
///     seeded and kept in fields so the JIT cannot fold them.
/// </summary>
// Runs: every frame
[MemoryDiagnoser]
public class DepotPlannerBenchmarks
{
    private List<DepotCandidate> _chests;

    [Params(8, 64, 512)] public int Chests { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(1234);
        _chests = new List<DepotCandidate>(Chests);
        for (int i = 0; i < Chests; i++)
        {
            _chests.Add(new DepotCandidate(random.Next(3) > 0, random.Next(4) == 0, random.Next(5) == 0,
                (float)(random.NextDouble() * 60.0)));
        }
    }

    [Benchmark]
    public int Choose()
    {
        DepotPlan plan = DepotPlanner.Choose(_chests);
        return plan.Chosen + plan.Skipped;
    }
}

// Runs: every frame
[MemoryDiagnoser]
public class TargetSelectionBenchmarks
{
    private readonly float[] _ranges = { 30f, 80f, 150f };
    private Func<float, int, bool> _findFirst;
    private Func<float, int, bool> _findLast;
    private int[] _goals;

    [Params(10, 100, 1000)] public int Goals { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _goals = new int[Goals];
        for (int i = 0; i < Goals; i++)
        {
            _goals[i] = i;
        }

        int last = Goals - 1;
        _findLast = (range, goal) => range > 100f && goal == last;
        _findFirst = (range, goal) => true;
    }

    /// Worst case: nothing in the first ranges, the last goal of the last range wins.
    [Benchmark(Baseline = true)]
    public int FirstHit_LastGoalWins()
    {
        return TargetSelection.FirstHit(_ranges, _goals, _findLast).IsSuccess ? 1 : 0;
    }

    /// Best case: the first goal of the first range wins.
    [Benchmark]
    public int FirstHit_FirstGoalWins()
    {
        return TargetSelection.FirstHit(_ranges, _goals, _findFirst).IsSuccess ? 1 : 0;
    }
}

// Runs: every frame
public class ExploreRulesBenchmarks
{
    private Func<float, float, bool> _blockedMost;
    private Func<float, float, bool> _blockedNone;
    private float _px;
    private float _pz;
    private float _hx;
    private float _hz;
    private float _heading;
    private float _leash;

    [GlobalSetup]
    public void Setup()
    {
        _px = 310f;
        _pz = -120f;
        _hx = 0f;
        _hz = 0f;
        _heading = 20f;
        _leash = 950f;
        _blockedNone = (x, z) => false;
        _blockedMost = (x, z) => x > 0f;
    }

    [Benchmark(Baseline = true)]
    public float Next_NothingBlocked()
    {
        float tx;
        float tz;
        float used;
        return ExploreRules.Next(new ExploreStart(_px, _pz, _heading), new ExploreHub(_hx, _hz, _leash), _blockedNone,
            out tx, out tz, out used)
            ? tx + tz + used
            : 0f;
    }

    [Benchmark]
    public float Next_MostDirectionsBlocked()
    {
        float tx;
        float tz;
        float used;
        return ExploreRules.Next(new ExploreStart(_px, _pz, _heading), new ExploreHub(_hx, _hz, _leash), _blockedMost,
            out tx, out tz, out used)
            ? tx + tz + used
            : 0f;
    }
}

// Runs: every frame
public class StuckRulesBenchmarks
{
    private float _angle;
    private float _ix;
    private float _iz;
    private List<float> _metres;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(99);
        _metres = new List<float>();
        for (int i = 0; i < 24; i++)
        {
            _metres.Add((float)(random.NextDouble() * 12.0));
        }

        _angle = 37f;
        _ix = 0.6f;
        _iz = 0.8f;
    }

    [Benchmark]
    public int PickCandidate()
    {
        return StuckRules.PickCandidate(_metres);
    }

    [Benchmark]
    public float Rotate()
    {
        float dx;
        float dz;
        StuckRules.Rotate(_ix, _iz, Side.Left, _angle, out dx, out dz);
        return dx + dz;
    }
}

// Runs: every frame
public class ProgressMeterBenchmarks
{
    private float _distance;
    private ProgressMeter _meter;

    [GlobalSetup]
    public void Setup()
    {
        _meter = new ProgressMeter();
        _distance = 120f;
        _meter.Reset(_distance);
    }

    /// One call per tick of a travelling troll; the distance shrinks slowly and starts over, as a walk does.
    [Benchmark]
    public float Update()
    {
        _distance = _distance > 1f ? _distance - 0.01f : 120f;
        _meter.Update(_distance, 0.1f, true);
        return _meter.StuckSeconds;
    }
}

// Runs: every frame
public class PathRulesBenchmarks
{
    private float _metres;
    private float _angle;
    private int _next;
    private string[] _prefabs;

    [GlobalSetup]
    public void Setup()
    {
        _prefabs = new[] { "Birch1", "stone_wall_2x1", "Rock_3", "Greydwarf", "wood_floor", "Pickable_Stone" };
        _metres = 4.5f;
        _angle = 25f;
    }

    [Benchmark]
    public bool PushThrough()
    {
        _next = (_next + 1) % _prefabs.Length;
        return PathRules.PushThrough(_prefabs[_next], true, _next % 2 == 0, _next % 3 == 0, _next % 4 == 0,
            _next % 5 == 0);
    }

    [Benchmark]
    public float FeelerScore()
    {
        return PathRules.FeelerScore(_metres, _angle, false);
    }
}

/// <summary>
///     Keep-out detour (2.0.5): runs per tick for every troll that stands inside the keep-out circle, so its cost is
///     the per-tick price of the feature. Comparison axis: the troll is outside the circle (early exit) or inside it.
/// </summary>
// Runs: every frame
[MemoryDiagnoser]
public class KeepOutRulesBenchmarks
{
    private KeepOutRules.Flat _goal;
    private KeepOutRules.Flat _inside;
    private KeepOutRules.Flat _outside;
    private KeepOutRules.Flat _player;

    [GlobalSetup]
    public void Setup()
    {
        _player = new KeepOutRules.Flat(100f, 100f);
        _goal = new KeepOutRules.Flat(130f, 100f);
        _outside = new KeepOutRules.Flat(60f, 100f);
        _inside = new KeepOutRules.Flat(102f, 101f);
    }

    [Benchmark(Baseline = true)]
    public bool Detour_Outside()
    {
        return KeepOutRules.Detour(_outside, _player, _goal, 4.7f, 0.5f, out _);
    }

    [Benchmark]
    public bool Detour_Inside()
    {
        return KeepOutRules.Detour(_inside, _player, _goal, 4.7f, 0.5f, out _);
    }
}
