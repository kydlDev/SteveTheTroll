// TargetRulesTests.cs - D-151: trolls do not share a tree, and walk around a friendly troll standing in their way

using System;
using System.Reflection;

namespace SteveTheTroll.Tests.Unit;

/// <summary>D-151: trolls do not share a tree, and walk around a friendly troll standing in their way.</summary>
[TestFixture]
public class TargetRulesTests
{
    private const string T = "SteveTheTroll.Features.Trolls.Farming.Domain.TargetRules";
    private const string PointType = "SteveTheTroll.Features.Trolls.Farming.Domain.GroundPoint";
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static object P(float x, float z)
    {
        return Activator.CreateInstance(ModAssembly.Type(PointType), Any, null, new object[] { x, z }, null);
    }

    private static float Coord(object point, string name)
    {
        return (float)point.GetType().GetProperty(name, Any).GetValue(point, null);
    }

    // 2026-11-07 (review of full runs 1-3): the tests used their own 3.5 m / 1.8 m / 2.8 m - not the production
    // corridor (5 m / 3.2 m / 4 m) - so they proved a geometry the game never uses
    private static float Prod(string name)
    {
        return (float)ModAssembly.Type(T)
            .GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(null);
    }

    private static bool Blocked(float ox, float oz, float gz = 10f)
    {
        return (bool)ModAssembly.Call(T, "Blocked", P(0f, 0f), P(0f, gz), P(ox, oz), Prod("Ahead"), Prod("HalfWidth"));
    }

    private static bool BlockedAt(object me, object goal, object other, float ahead = float.NaN, float half = float.NaN)
    {
        return (bool)ModAssembly.Call(T, "Blocked", me, goal, other,
            float.IsNaN(ahead) ? Prod("Ahead") : ahead, float.IsNaN(half) ? Prod("HalfWidth") : half);
    }

    // 2026-11-06 (diagnostics review): the live farmer rarely walks the straight line of the fixture - the corridor
    // must hold for any direction and any start point
    [Test]
    public void Blocked_DiagonalApproach_FriendOnTheLine()
    {
        Assert.That(BlockedAt(P(0f, 0f), P(10f, 10f), P(2f, 2f)), Is.True);
    }

    [Test]
    public void NotBlocked_DiagonalApproach_FriendBesideTheLine()
    {
        Assert.That(BlockedAt(P(0f, 0f), P(10f, 10f), P(6f, 0f)), Is.False);
    }

    [Test]
    public void Blocked_OffsetStart_FriendOnTheLine()
    {
        Assert.That(BlockedAt(P(-30f, 47f), P(-30f, 60f), P(-30.5f, 49.5f)), Is.True);
    }

    [Test]
    public void NotBlocked_FriendBehindTheFarmer()
    {
        Assert.That(BlockedAt(P(0f, 0f), P(0f, 10f), P(0f, -2f)), Is.False);
    }

    [Test]
    public void NotBlocked_FriendBeyondTheLookAhead()
    {
        Assert.That(BlockedAt(P(0f, 0f), P(0f, 20f), P(0f, 6f)), Is.False);
    }

    [Test]
    public void NotBlocked_FriendPastTheGoal()
    {
        Assert.That(BlockedAt(P(0f, 0f), P(0f, 2f), P(0f, 3f)), Is.False,
            "a friend past the goal is not in the way (the walker stops at the goal)");
    }

    [Test]
    public void Blocked_IsRotationInvariant_LikeTheFixtureAtEveryAngle()
    {
        for (int deg = 0; deg < 360; deg += 15)
        {
            float a = deg * 0.0174533f;
            float c = (float)Math.Cos(a);
            float s = (float)Math.Sin(a);
            foreach (float[] f in new[]
                     {
                         new[] { 0f, 2f }, new[] { 1.5f, 2f }, new[] { 2.6f, 2f }, new[] { 4f, 2f }, new[] { 0f, -2f },
                         new[] { 0f, 6f }
                     })
            {
                bool straight = BlockedAt(P(0f, 0f), P(0f, 10f), P(f[0], f[1]));
                bool turned = BlockedAt(P(100f, -50f), P(100f + -s * 10f, -50f + c * 10f), P(100f
                    + (c * f[0] - s * f[1]), -50f + (s * f[0] + c * f[1])));
                Assert.That(turned, Is.EqualTo(straight),
                    "friend at (" + f[0] + "," + f[1] + ") turned by " + deg + " degrees");
            }
        }
    }

    [Test]
    public void Blocked_TrollRightAhead()
    {
        Assert.That(Blocked(0f, 2f), Is.True);
    }

    [Test]
    public void Blocked_TrollAheadAndSlightlyAside_StillInTheWay()
    {
        Assert.That(Blocked(1.5f, 2f), Is.True);
    }

    [Test]
    public void NotBlocked_TrollWellBesideTheLine()
    {
        Assert.That(Blocked(4f, 2f), Is.False);
    }

    [Test]
    public void Blocked_TrollTwoPointSixBesideTheLine_TwoBodiesWouldTouch()
    {
        Assert.That(Blocked(2.6f, 2f), Is.True);
    }

    // 2026-11-07 (agent24-ffd4): the 4 m sideways leg took about 1.8 s at troll speed but had a fixed 1.5 s and ended
    // 0.7 m short, 3.3 m beside the friend
    [Test]
    public void LegSeconds_SidewaysLeg_LongEnoughForATrollToArrive()
    {
        Assert.That((float)ModAssembly.Call(T, "LegSeconds", Prod("Side")),
            Is.GreaterThanOrEqualTo(Prod("Side") / 2.2f));
    }

    [Test]
    public void LegSeconds_ShortOrNegativeLeg_NeverBelowTheFloor()
    {
        Assert.That((float)ModAssembly.Call(T, "LegSeconds", 0.5f), Is.EqualTo(Prod("MinLegSeconds")));
        Assert.That((float)ModAssembly.Call(T, "LegSeconds", -3f), Is.EqualTo(Prod("MinLegSeconds")));
    }

    [Test]
    public void LegSeconds_LongerLeg_TakesLonger()
    {
        Assert.That((float)ModAssembly.Call(T, "LegSeconds", 10f),
            Is.GreaterThan((float)ModAssembly.Call(T, "LegSeconds", 5f)));
    }

    [Test]
    public void NotBlocked_TrollBehind()
    {
        Assert.That(Blocked(0f, -2f), Is.False);
    }

    [Test]
    public void NotBlocked_TrollTooFarAhead()
    {
        Assert.That(Blocked(0f, 6f), Is.False);
    }

    [Test]
    public void NotBlocked_TrollBeyondTheGoal()
    {
        Assert.That(Blocked(0f, 12f), Is.False);
    }

    [Test]
    public void NotBlocked_TrollAtTheGoal_ItWorksThereAndTheReservationDecidesWho()
    {
        Assert.That(Blocked(0f, 9.8f), Is.False);
    }

    [Test]
    public void NotBlocked_AlreadyAtTheGoal()
    {
        Assert.That(Blocked(0f, 1f, 0.2f), Is.False);
    }

    private static float[] Way(float ox, float oz)
    {
        object way = ModAssembly.Call(T, "Waypoint", P(0f, 0f), P(0f, 10f), P(ox, oz), Prod("Side"));
        return new[] { Coord(way, "X"), Coord(way, "Z") };
    }

    [Test]
    public void Waypoint_OtherSlightlyRight_GoesLeftOfIt()
    {
        float[] w = Way(0.5f, 2f);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(w[0], Is.LessThan(0.5f - 2f));
            Assert.That(w[1], Is.EqualTo(3f).Within(1e-3f));
        }
    }

    [Test]
    public void Waypoint_OtherSlightlyLeft_GoesRightOfIt()
    {
        float[] w = Way(-0.5f, 2f);
        Assert.That(w[0], Is.GreaterThan(-0.5f + 2f));
    }

    [Test]
    public void Waypoint_OtherExactlyOnTheLine_TakesTheWalkersRight()
    {
        float[] w = Way(0f, 2f);
        Assert.That(w[0], Is.LessThan(-2f));
    }

    [Test]
    public void Waypoint_IsBesideTheOther_NotOnTheLine()
    {
        float[] w = Way(0f, 2f);
        Assert.That(Math.Abs(w[0]), Is.GreaterThan(Prod("HalfWidth")));
    }

    private static bool Held(int holder, float at, int me, float now)
    {
        return (bool)ModAssembly.Call(T, "HeldByOther", holder, at, me, now, 6f);
    }

    [Test]
    public void Held_ByAnotherTrollRecently()
    {
        Assert.That(Held(7, 10f, 5, 12f), Is.True);
    }

    [Test]
    public void NotHeld_ByMyself()
    {
        Assert.That(Held(5, 10f, 5, 12f), Is.False);
    }

    [Test]
    public void NotHeld_AfterTheHoldTime()
    {
        Assert.That(Held(7, 10f, 5, 17f), Is.False);
    }

    [Test]
    public void NotHeld_ByNobody()
    {
        Assert.That(Held(0, 0f, 5, 1f), Is.False);
    }
}
