// DecisionEdgeTests.cs - The exact limits of the hub, defence and swim rules, and the debug line of each decision

using System;
using System.Collections.Generic;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Combat.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>The exact limits of the hub, defence and swim rules, and the debug line of each decision.</summary>
[TestFixture]
public class DecisionEdgeTests
{
    [SetUp]
    public void Capture()
    {
        _oldSink = RuleLog.Sink;
        _oldDebugOn = RuleLog.DebugOn;
        _lines.Clear();
        RuleLog.Sink = _lines.Add;
        RuleLog.DebugOn = () => true;
        RuleLog.ForgetPacing();
    }

    [TearDown]
    public void Back()
    {
        RuleLog.Sink = _oldSink;
        RuleLog.DebugOn = _oldDebugOn;
    }

    private readonly List<string> _lines = new();
    private Func<bool> _oldDebugOn;
    private Action<string> _oldSink;

    [Test]
    public void TwoHubsOnOneSpot_HaveNoGap_AndAreTooClose()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(HubRules.EdgeToEdge(0f), Is.Zero);
            Assert.That(HubRules.Check(0, 0f), Is.EqualTo(HubRules.Verdict.TooClose));
        }
    }

    [TestCase(2, 0f, 3, 5f, false, 2, "HubRules.Pick:157: returns 2")]
    [TestCase(0, 5f, 3, 5f, true, 3, "HubRules.Pick:165: returns 3")]
    [TestCase(0, -1f, 3, 0f, true, 3, "HubRules.Pick:165: returns 3")]
    [TestCase(0, -1f, 3, 5f, false, 0, "HubRules.Pick:162: returns 0")]
    public void Pick_AtTheLimits_AndItsLine(int manual, float manualDistance, int nearest, float nearestDistance,
        bool auto, int expected, string line)
    {
        int picked = HubRules.Pick(manual, manualDistance, nearest, nearestDistance, auto);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(picked, Is.EqualTo(expected));
            Assert.That(_lines, Has.Some.StartsWith(line));
        }
    }

    [TestCase(false, 100f, 2f, "HubRules.SpeedFactor:133: returns 2")]
    [TestCase(true, 100f, 1.5f, "HubRules.SpeedFactor:138: returns 1")]
    [TestCase(true, 2100f, 2f, "HubRules.SpeedFactor:143: returns 2")]
    [TestCase(true, 5000f, 1f, "HubRules.SpeedFactor:146: returns 1")]
    public void SpeedFactor_EveryDistance_AndItsLine(bool hubsOn, float nearest, float expected, string line)
    {
        float factor = HubRules.SpeedFactor(2f, hubsOn, true, nearest);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(factor, Is.EqualTo(expected));
            Assert.That(_lines, Has.Some.StartsWith(line));
        }
    }

    [Test]
    public void NearestOwned_ListsOfDifferentLength_ReadOnlyWhatBothHave()
    {
        long[] oneOwner = { 7L };
        long[] threeOwners = { 7L, 7L, 7L };
        float[] oneDistance = { 4f };
        float[] threeDistances = { 4f, 1f, 2f };
        using (Assert.EnterMultipleScope())
        {
            Assert.That(HubRules.NearestOwned(7L, oneOwner, threeDistances, out float first), Is.Zero);
            Assert.That(first, Is.EqualTo(4f));
            Assert.That(HubRules.NearestOwned(7L, threeOwners, oneDistance, out float second), Is.Zero);
            Assert.That(second, Is.EqualTo(4f));
        }
    }

    [Test]
    public void NearestOwned_StandingOnIt_Counts_AndTheFirstOfTwoEqualOnesWins()
    {
        long[] owners = { 7L, 7L };
        float[] onIt = { 0f, 3f };
        float[] equal = { 3f, 3f };
        using (Assert.EnterMultipleScope())
        {
            Assert.That(HubRules.NearestOwned(7L, owners, onIt, out float distance), Is.Zero);
            Assert.That(distance, Is.Zero);
            Assert.That(HubRules.NearestOwned(7L, owners, equal, out _), Is.Zero);
        }
    }

    [TestCase(false, 5f, true, DefencePolicy.NoSlippers, "DefencePolicy.WhyNot.NoSlippers: returns ")]
    [TestCase(true, 30.5f, true, DefencePolicy.TooFar, "DefencePolicy.WhyNot.TooFar: returns ")]
    [TestCase(true, 30f, false, DefencePolicy.NotOwner, "DefencePolicy.WhyNot.NotOwner: returns ")]
    public void Defence_EveryRefusal_AndItsLine(bool wears, float toOwner, bool trollOwner, string why, string line)
    {
        string answer = DefencePolicy.WhyNot(new DefenceInput(trollOwner, wears, false, toOwner, 30f));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(answer, Is.EqualTo(why));
            Assert.That(_lines, Has.Some.EqualTo(line + why));
        }
    }

    [Test]
    public void Defence_ExactlyAtTheRange_StillDefends()
    {
        Assert.That(DefencePolicy.WhyNot(new DefenceInput(true, true, false, 30f, 30f)), Is.Empty);
    }

    [Test]
    public void SwimSpeed_NotFollowing_IsTheLimit_AndSaysSo()
    {
        float speed = BreakRules.SwimSpeed(2f, 6f, 1f, false, 4f);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(speed, Is.EqualTo(6f));
            Assert.That(_lines, Has.Some.StartsWith("BreakRules.SwimSpeed.Alone: returns 6"));
        }
    }
}
