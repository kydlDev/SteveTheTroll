// StuckSplitBoundaryTests.cs - 2026-12-12 (test quality G14: StuckRules.Split1.cs mutation score 76.9 %): exact ...

using System;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     2026-12-12 (test quality G14: StuckRules.Split1.cs mutation score 76.9 %): exact boundaries of the three rules
///     in StuckRules.Split1.cs - which side a detour leg goes, when a leg is over, when two trolls are head on. A
///     mutant that moves a boundary (>= to >, - 0.5 to + 0.5, &lt;= to &lt;) must fail one of these.
/// </summary>
public class StuckSplitBoundaryTests
{
    // ---------------------------------------------------------------- HeadOn / HeadOnClear

    private static readonly GroundPoint Origin = new(0f, 0f);

    private static readonly GroundPoint East = new(1f, 0f);
    // ---------------------------------------------------------------- ChooseSide

    [Test]
    public void ChooseSide_PreferredWithGoodLeg_KeepsPreferredAndItsMetres()
    {
        Side side = StuckRules.ChooseSide(Side.Left, StuckRules.GoodLegMetres, 50f, out float metres);
        Assert.That(side, Is.EqualTo(Side.Left));
        Assert.That(metres, Is.EqualTo(StuckRules.GoodLegMetres));
    }

    [Test]
    public void ChooseSide_PreferredJustBelowGood_YieldsToALongerOtherSide()
    {
        float below = StuckRules.GoodLegMetres - 0.01f;
        Side side = StuckRules.ChooseSide(Side.Left, below, below + 0.5f, out float metres);
        Assert.That(side, Is.EqualTo(Side.Right));
        Assert.That(metres, Is.EqualTo(below + 0.5f));
    }

    [Test]
    public void ChooseSide_PreferredAtMinAndEqualOther_KeepsPreferred()
    {
        Side side = StuckRules.ChooseSide(Side.Right, StuckRules.MinLegMetres, StuckRules.MinLegMetres,
            out float metres);
        Assert.That(side, Is.EqualTo(Side.Right));
        Assert.That(metres, Is.EqualTo(StuckRules.MinLegMetres));
    }

    [Test]
    public void ChooseSide_PreferredAtMinAndOtherLonger_TakesTheOtherSide()
    {
        Side side = StuckRules.ChooseSide(Side.Right, StuckRules.MinLegMetres, StuckRules.MinLegMetres + 0.5f,
            out float metres);
        Assert.That(side, Is.EqualTo(Side.Left));
        Assert.That(metres, Is.EqualTo(StuckRules.MinLegMetres + 0.5f));
    }

    [Test]
    public void ChooseSide_PreferredJustBelowMinAndOtherAtMin_TakesTheOtherSide()
    {
        Side side = StuckRules.ChooseSide(Side.Left, StuckRules.MinLegMetres - 0.01f, StuckRules.MinLegMetres,
            out float metres);
        Assert.That(side, Is.EqualTo(Side.Right));
        Assert.That(metres, Is.EqualTo(StuckRules.MinLegMetres));
    }

    [Test]
    public void ChooseSide_BothBelowMin_KeepsPreferredWithZeroMetres()
    {
        float below = StuckRules.MinLegMetres - 0.01f;
        Side side = StuckRules.ChooseSide(Side.Left, below, below, out float metres);
        Assert.That(side, Is.EqualTo(Side.Left));
        Assert.That(metres, Is.EqualTo(0f));
    }

    // ---------------------------------------------------------------- LegDone

    [Test]
    public void LegDone_PlannedJustBelowMin_IsDone()
    {
        Assert.That(StuckRules.LegDone(0f, StuckRules.MinLegMetres - 0.01f, 0f, 0f), Is.True);
        Assert.That(StuckRules.LegDone(0f, StuckRules.MinLegMetres, 0f, 0f), Is.False);
    }

    [Test]
    public void LegDone_WalkedHalfAMetreShortOfPlanned_IsDone()
    {
        Assert.That(StuckRules.LegDone(3.5f, 4f, 0f, 0f), Is.True);
        Assert.That(StuckRules.LegDone(3.49f, 4f, 0f, 0f), Is.False);
    }

    [Test]
    public void LegDone_LegSecondsAtTheLimit_IsDone()
    {
        float limit = StuckRules.LegSeconds(4f);
        Assert.That(StuckRules.LegDone(0f, 4f, limit, 0f), Is.True);
        Assert.That(StuckRules.LegDone(0f, 4f, limit - 0.01f, 0f), Is.False);
    }

    [Test]
    public void LegDone_StalledForTheStallSeconds_IsDone()
    {
        Assert.That(StuckRules.LegDone(0f, 4f, 0f, StuckRules.LegStallSeconds), Is.True);
        Assert.That(StuckRules.LegDone(0f, 4f, 0f, StuckRules.LegStallSeconds - 0.01f), Is.False);
    }

    [Test]
    public void HeadOn_OtherAheadAndFacingBack_IsHeadOn()
    {
        Assert.That(StuckRules.HeadOn(Origin, East, new GroundPoint(2f, 0f), new GroundPoint(-1f, 0f)), Is.True);
    }

    [Test]
    public void HeadOn_OtherAheadAndFacingTheSameWay_IsNotHeadOn()
    {
        Assert.That(StuckRules.HeadOn(Origin, East, new GroundPoint(2f, 0f), new GroundPoint(1f, 0f)), Is.False);
    }

    [Test]
    public void HeadOn_OtherBehind_IsNotHeadOn()
    {
        Assert.That(StuckRules.HeadOn(Origin, East, new GroundPoint(-2f, 0f), new GroundPoint(-1f, 0f)), Is.False);
    }

    [Test]
    public void HeadOn_OtherFarToTheSide_IsNotHeadOn()
    {
        Assert.That(StuckRules.HeadOn(Origin, East, new GroundPoint(2f, 3f), new GroundPoint(-1f, 0f)), Is.False);
    }

    [Test]
    public void HeadOn_OtherTooFarAhead_IsNotHeadOn()
    {
        Assert.That(StuckRules.HeadOn(Origin, East, new GroundPoint(8f, 0f), new GroundPoint(-1f, 0f)), Is.False);
    }

    [Test]
    public void HeadOn_FacingDotExactlyAtTheLimit_IsHeadOn_JustAboveIsNot()
    {
        // my facing (1, 0): the dot product is the other's X
        float x = StuckRules.HeadOnOpposed;
        float z = (float)Math.Sqrt(1f - x * x);
        Assert.That(StuckRules.HeadOn(Origin, East, new GroundPoint(2f, 0f), new GroundPoint(x, z)), Is.True);
        float above = x + 0.02f;
        float zAbove = (float)Math.Sqrt(1f - above * above);
        Assert.That(StuckRules.HeadOn(Origin, East, new GroundPoint(2f, 0f), new GroundPoint(above, zAbove)),
            Is.False);
    }

    [Test]
    public void HeadOn_FacingNorth_LooksAlongZ()
    {
        var north = new GroundPoint(0f, 1f);
        Assert.That(StuckRules.HeadOn(Origin, north, new GroundPoint(0f, 2f), new GroundPoint(0f, -1f)), Is.True);
        Assert.That(StuckRules.HeadOn(Origin, north, new GroundPoint(2f, 0f), new GroundPoint(0f, -1f)), Is.False);
    }

    [Test]
    public void HeadOnClear_AtTheClearDistance_IsClear()
    {
        Assert.That(StuckRules.HeadOnClear(StuckRules.HeadOnClearMetres), Is.True);
        Assert.That(StuckRules.HeadOnClear(StuckRules.HeadOnClearMetres - 0.01f), Is.False);
    }
}
