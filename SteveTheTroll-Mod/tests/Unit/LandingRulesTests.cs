// LandingRulesTests.cs - / A troll brought to a player who stands on a Troll Hub lands on the hub's top platform

using SteveTheTroll.Features.Hubs.Domain;

namespace SteveTheTroll.Tests.Unit;

/// A troll brought to a player who stands on a Troll Hub lands on the hub's top platform.
public class LandingRulesTests
{
    [Test]
    public void SurfaceFound_StandsOnIt_EvenAboveTheTerrain()
    {
        Assert.That(LandingRules.StandY(true, 108.5f, 100f, 108.5f), Is.EqualTo(108.7f).Within(0.001f),
            "hub platform 8.5 m above the ground");
    }

    [Test]
    public void NoSurface_OldRule_TerrainOrTwoMetresBelowThePlayer()
    {
        Assert.That(LandingRules.StandY(false, 0f, 100f, 101f), Is.EqualTo(100.2f).Within(0.001f));
        Assert.That(LandingRules.StandY(false, 0f, 90f, 101f), Is.EqualTo(99.2f).Within(0.001f),
            "player on a ledge: not further down than 2 m below the feet");
    }

    [Test]
    public void OldRule_WouldHaveLetItFall_WhenThePlatformIsHigherThanTwoMetresBelowThePlayer()
    {
        // the player at the hub's platform edge (y 108.5) and the spot over the platform: the old rule put the troll at
        // 106.7, inside the hub
        Assert.That(LandingRules.StandY(false, 0f, 100f, 108.5f), Is.EqualTo(106.7f).Within(0.001f));
        Assert.That(LandingRules.StandY(true, 108.5f, 100f, 108.5f), Is.GreaterThan(108.5f));
    }

    [Test]
    public void PlatformY_RayHit_StandsOnTheFloor_ElseTheHubDataHeight()
    {
        Assert.That(LandingRules.PlatformY(true, 101.5f, 100f), Is.EqualTo(101.8f).Within(0.001f));
        Assert.That(LandingRules.PlatformY(false, 0f, 100f), Is.EqualTo(102.3f).Within(0.001f));
    }

    [Test]
    public void NeedsLift_OnlyForAFloorJustOverTheFeet()
    {
        Assert.That(LandingRules.NeedsLift(true, 101.5f, 100.2f), Is.True, "under the platform");
        Assert.That(LandingRules.NeedsLift(true, 100.05f, 100f), Is.False, "standing on it");
        Assert.That(LandingRules.NeedsLift(true, 104f, 100f), Is.False, "a roof or beam far above");
        Assert.That(LandingRules.NeedsLift(false, 101.5f, 100f), Is.False, "no hit");
    }
}
