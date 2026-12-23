// FirstTrollRulesTests.cs - / D-237: the first wild troll - fires once on crossing 200 m from the bed with no ...

using System;
using SteveTheTroll.Features.Trolls.World.Domain;

namespace SteveTheTroll.Tests.Unit;

/// D-237: the first wild troll - fires once on crossing 200 m from the bed with no tamed troll, and stands 50 m ahead.
public class FirstTrollRulesTests
{
    [TestCase(true, 0, 199.9f, false, false, true)] // inside: no spawn, armed
    [TestCase(false, 0, 10f, false, false, true)] // inside arms it
    [TestCase(true, 0, 200f, true, true, false)] // exactly on the circle counts as outside: spawn, disarmed
    [TestCase(true, 0, 500f, true, true, false)]
    [TestCase(false, 0, 500f, false, false, false)] // never inside since the last spawn: no second spawn
    [TestCase(true, 1, 500f, false, false, true)] // a tamed troll: nothing, stays armed
    [TestCase(true, 0, -1f, false, false, true)] // no bed: nothing, armed unchanged
    [TestCase(false, 0, -1f, false, false, false)]
    public void Step(bool armed, int tamed, float distance, bool expectSpawn, bool unused, bool expectArmed)
    {
        bool spawn = FirstTrollRules.Step(armed, tamed, distance, 200f, out bool armedAfter);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(spawn, Is.EqualTo(expectSpawn));
            Assert.That(armedAfter, Is.EqualTo(expectArmed));
        }
    }

    [Test]
    public void Step_RadiusZero_IsOff()
    {
        bool spawn = FirstTrollRules.Step(true, 0, 900f, 0f, out bool armedAfter);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(spawn, Is.False);
            Assert.That(armedAfter, Is.True);
        }
    }

    [Test]
    public void Step_AfterTheSpawn_NeedsAWayBackInsideBeforeTheNextOne()
    {
        bool armed = true;
        Assert.That(FirstTrollRules.Step(armed, 0, 250f, 200f, out armed), Is.True);
        Assert.That(FirstTrollRules.Step(armed, 0, 300f, 200f, out armed), Is.False, "still outside, no second troll");
        Assert.That(FirstTrollRules.Step(armed, 0, 50f, 200f, out armed), Is.False, "back inside arms it");
        Assert.That(FirstTrollRules.Step(armed, 0, 260f, 200f, out armed), Is.True,
            "crossing again with no tamed troll");
    }

    [TestCase(0f, 0f, 0f, 1f, 0f, 0f, 50f)] // facing +Z: 50 m north
    [TestCase(0f, 0f, 1f, 0f, 0f, 50f, 0f)] // facing +X
    [TestCase(10f, -20f, 0f, 5f, 0f, 10f, 30f)] // forward is normalised
    [TestCase(0f, 0f, 0f, 0f, 0f, 0f, 50f)] // no direction: north
    [TestCase(0f, 0f, 0f, 1f, 90f, 50f, 0f)] // turned 90 degrees to the right: +X
    [TestCase(0f, 0f, 0f, 1f, -90f, -50f, 0f)] // turned 90 degrees to the left: -X
    public void AheadPoint(float x, float z, float fx, float fz, float turn, float expectX, float expectZ)
    {
        FirstTrollRules.AheadPoint(new AheadStart(x, z, fx, fz), 50f, turn, out float ox, out float oz);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ox, Is.EqualTo(expectX).Within(0.01f));
            Assert.That(oz, Is.EqualTo(expectZ).Within(0.01f));
        }
    }

    [Test]
    public void AheadPoint_IsAlwaysTheAskedDistanceAway()
    {
        foreach (float turn in FirstTrollRules.HeadingTurns)
        {
            FirstTrollRules.AheadPoint(new AheadStart(100f, 200f, 3f, -4f), 50f, turn, out float ox, out float oz);
            double d = Math.Sqrt((ox - 100f) * (ox - 100f) + (oz - 200f) * (oz - 200f));
            Assert.That(d, Is.EqualTo(50d).Within(0.01), "turn " + turn);
        }
    }
}
