// KeepOutRulesTests.cs - 2026-12-12 (user): no troll walks into the 5 m circle around the player; it stops at ...

using System;
using SteveTheTroll.Features.Trolls.Home.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     2026-12-12 (user): no troll walks into the 5 m circle around the player; it stops at the edge or walks round it,
///     and a troll the player walked up to stays out of the way of nothing - it just does not go deeper in.
/// </summary>
[TestFixture]
public class KeepOutRulesTests
{
    private const float R = 5f;

    private static (bool changed, float x, float z) Go((float X, float Z) troll, (float X, float Z) goal,
        (float X, float Z) player = default, float radius = R, float spread = 0f)
    {
        bool c = KeepOutRules.Detour(new KeepOutRules.Flat(troll.X, troll.Z), new KeepOutRules.Flat(player.X, player.Z),
            new KeepOutRules.Flat(goal.X, goal.Z), radius, spread, out KeepOutRules.Flat walk);
        return (c, walk.X, walk.Z);
    }

    private static float FromPlayer(float x, float z)
    {
        return (float)Math.Sqrt(x * x + z * z);
    }

    [Test]
    public void Detour_FreeWay_GoalUnchanged()
    {
        (bool changed, float x, float z) = Go((20f, 0f), (20f, 15f));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.False);
            Assert.That((x, z), Is.EqualTo((20f, 15f)));
        }
    }

    [Test]
    public void Detour_RadiusZero_IsOff()
    {
        (bool changed, float x, _) = Go((10f, 0f), (-10f, 0f), radius: 0f);
        Assert.That((changed, x), Is.EqualTo((false, -10f)));
    }

    [Test]
    public void Detour_GoalIsThePlayer_StopsAtTheEdgeOnTheTrollsSide()
    {
        (bool changed, float x, float z) = Go((20f, 0f), (0f, 0f));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.True);
            Assert.That(x, Is.EqualTo(6f).Within(0.01f));
            Assert.That(z, Is.EqualTo(0f).Within(0.01f));
        }
    }

    [Test]
    public void Detour_GoalInsideTheCircle_StopsAtTheEdgeTowardsTheGoal()
    {
        (bool changed, float x, float z) = Go((0f, 20f), (3f, 0f));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.True);
            Assert.That(FromPlayer(x, z), Is.EqualTo(6f).Within(0.01f), "on the edge");
            Assert.That(x, Is.GreaterThan(4f), "on the goal's side");
        }
    }

    [Test]
    public void Detour_WayCrossesTheCircle_WalksRoundTheEdge()
    {
        // troll at (-20, 0), goal (20, 0): straight through the player
        (bool changed, float x, float z) = Go((-20f, 0f), (20f, 0f));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.True);
            Assert.That(FromPlayer(x, z), Is.GreaterThanOrEqualTo(5f), "never inside the circle");
            Assert.That(Math.Abs(z), Is.GreaterThan(3f), "to one side");
        }
    }

    [Test]
    public void Detour_NearTheEdge_StepsAlongTheArcTowardsTheGoalSide()
    {
        // troll on the edge at (-6, 0), goal beyond at (20, 4): goes on the +z side
        (bool changed, float x, float z) = Go((-6f, 0f), (20f, 4f));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.True);
            Assert.That(z, Is.GreaterThan(1f));
            Assert.That(FromPlayer(x, z), Is.GreaterThanOrEqualTo(5.9f));
        }
    }

    [Test]
    public void Detour_TrollInsideTheCircle_BacksOutToTheEdge_OrWalksOn()
    {
        (bool deeper, float x, float z) = Go((3f, 0f), (1f, 0f));
        (bool outward, float ox, _) = Go((3f, 0f), (20f, 0f));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(deeper, Is.True, "goal deeper inside: backs out");
            Assert.That(x, Is.EqualTo(6f).Within(0.01f), "to the edge, away from the player");
            Assert.That(z, Is.EqualTo(0f).Within(0.01f));
            Assert.That(outward, Is.False, "goal outside: walks on");
            Assert.That(ox, Is.EqualTo(20f));
        }
    }

    [Test]
    public void Detour_GoalOnTheTrollsSideOfThePlayer_IsFree()
    {
        (bool changed, float x, _) = Go((30f, 0f), (12f, 0f));
        Assert.That((changed, x), Is.EqualTo((false, 12f)));
    }

    [Test]
    public void Detour_Spread_TurnsTheEdgePointAlongTheCircle()
    {
        (_, float x0, float z0) = Go((0f, 20f), (0f, 0f));
        (_, float x1, float z1) = Go((0f, 20f), (0f, 0f), spread: 0.35f);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(FromPlayer(x1, z1), Is.EqualTo(6f).Within(0.01f), "still on the edge");
            Assert.That(Math.Abs(x1 - x0) + Math.Abs(z1 - z0), Is.GreaterThan(1.5f), "another spot");
        }
    }
}
