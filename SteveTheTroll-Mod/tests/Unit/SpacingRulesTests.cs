// SpacingRulesTests.cs - / D-237: following trolls keep ~3 m from the player and from each other

using System;
using SteveTheTroll.Features.Trolls.Home.Domain;

namespace SteveTheTroll.Tests.Unit;

/// D-237: following trolls keep ~3 m from the player and from each other.
public class SpacingRulesTests
{
    private static bool Push(float x, float z, float[] ox, float[] oz, int tie, out float dx, out float dz)
    {
        return SpacingRules.Push(x, z, new SpacingNeighbours(ox, oz, ox.Length), tie, out dx, out dz);
    }

    [Test]
    public void Nobody_NoPush()
    {
        Assert.That(Push(0f, 0f, new float[0], new float[0], 1, out float dx, out float dz), Is.False);
        Assert.That(dx, Is.EqualTo(0f));
        Assert.That(dz, Is.EqualTo(0f));
    }

    [TestCase(3f)]
    [TestCase(2.8f)] // inside Spacing but within the slack: stays put (no jitter at the edge)
    [TestCase(10f)]
    public void FarEnough_NoPush(float distance)
    {
        Assert.That(Push(0f, 0f, new[] { distance }, new[] { 0f }, 1, out _, out _), Is.False);
    }

    [Test]
    public void TooClose_StepsAwayFromTheOther()
    {
        Assert.That(Push(0f, 0f, new[] { 1f }, new[] { 0f }, 1, out float dx, out float dz), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(dx, Is.EqualTo(-1f).Within(0.001f));
            Assert.That(dz, Is.EqualTo(0f).Within(0.001f));
        }
    }

    [Test]
    public void TwoOnOppositeSides_CancelOut()
    {
        Assert.That(Push(0f, 0f, new[] { 1f, -1f }, new[] { 0f, 0f }, 1, out _, out _), Is.False);
    }

    [Test]
    public void TheCloserOneCountsMore()
    {
        Push(0f, 0f, new[] { 0.5f, -2f }, new[] { 0f, 0f }, 1, out float dx, out _);
        Assert.That(dx, Is.LessThan(0f), "pushed away from the one at +0.5 m (to -x), the one at -2 m pulls less");
    }

    [Test]
    public void DirectionIsAUnitVector()
    {
        Push(0f, 0f, new[] { 1f, 0f }, new[] { 1f, 2f }, 1, out float dx, out float dz);
        Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.EqualTo(1d).Within(0.001));
    }

    [Test]
    public void OnTopOfEachOther_TheTieBreakPicksTheWay()
    {
        Assert.That(Push(5f, 5f, new[] { 5f }, new[] { 5f }, 1, out float ax, out float az), Is.True);
        Assert.That(Push(5f, 5f, new[] { 5f }, new[] { 5f }, 2, out float bx, out float bz), Is.True);
        Assert.That(Math.Abs(ax - bx) + Math.Abs(az - bz), Is.GreaterThan(0f),
            "different ids leave in different directions");
    }

    [Test]
    public void CountLimitsTheOthersRead()
    {
        // the second entry is stale data beyond `count`
        Assert.That(
            SpacingRules.Push(0f, 0f, new SpacingNeighbours(new[] { 10f, 1f }, new[] { 0f, 0f }, 1), 1, out _, out _),
            Is.False);
    }
}
