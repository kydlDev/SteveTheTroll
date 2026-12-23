// UpgradeCostTests.cs - UpgradeCost (D-035): every upgrade of the slippers costs the same per resource (2), ...

using System;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     UpgradeCost (D-035): every upgrade of the slippers costs the same per resource (2), unlike vanilla
///     Piece.Requirement.GetAmount (1.0.20), which asked 2 / 4 / 8 at quality 2 / 3 / 4 for 2 per level (the user's
///     TEST-010 report).
/// </summary>
[TestFixture]
public class UpgradeCostTests
{
    private const string T = "SteveTheTroll.Features.Slippers.Domain.UpgradeCost";

    private static int Amount(int quality, int baseAmount, int perLevel, bool upgrader)
    {
        return (int)ModAssembly.Call(T, "Amount", quality, baseAmount, perLevel, upgrader);
    }

    // Vanilla 1.0.20 formula (Cecil dump of Piece/Requirement::GetAmount), only to prove the precondition of the
    // regression.
    private static int Vanilla(int quality, int baseAmount, int perLevel, bool upgrader)
    {
        if (quality <= 1)
        {
            return baseAmount;
        }

        float mult = quality < 4 ? quality - 1 : 4f + (quality - 4) / 2f;
        return (int)Math.Floor(mult * perLevel + (upgrader ? baseAmount : 0));
    }

    [Test]
    public void Vanilla_AsksEightAtQualityFour_Precondition()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(Vanilla(4, 5, 2, false), Is.EqualTo(8));
            Assert.That(Vanilla(3, 5, 2, false), Is.EqualTo(4));
        }
    }

    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void EveryUpgrade_CostsPerLevel(int quality)
    {
        Assert.That(Amount(quality, 5, 2, false), Is.EqualTo(2));
    }

    [Test]
    public void Craft_CostsBaseAmount()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(Amount(1, 5, 2, false), Is.EqualTo(5));
            Assert.That(Amount(0, 6, 2, false), Is.EqualTo(6));
        }
    }

    [Test]
    public void ResourceWithoutUpgradeCost_StaysFree()
    {
        Assert.That(Amount(4, 4, 0, false), Is.EqualTo(0));
    }

    [Test]
    public void UpgraderResource_AddsBaseAmount_AsVanilla()
    {
        Assert.That(Amount(3, 1, 2, true), Is.EqualTo(3));
    }

    [Test]
    public void NegativePerLevel_NeverBelowZero()
    {
        Assert.That(Amount(2, 0, -3, false), Is.EqualTo(0));
    }

    private static int Expected(int[] counts, bool[] registered)
    {
        return (int)ModAssembly.Call(T, "ExpectedRequirements", counts, registered);
    }

    [Test]
    public void ExpectedRequirements_CountsOnlyRegisteredItems()
    {
        // slippers 3 + costume helmet 3 + club 4; in a world with everything registered: 10
        Assert.That(Expected(new[] { 3, 3, 4 }, new[] { true, true, true }), Is.EqualTo(10));
        // only the slippers registered (costume switched off): 3
        Assert.That(Expected(new[] { 3, 3, 4 }, new[] { true, false, false }), Is.EqualTo(3));
    }

    [Test]
    public void ExpectedRequirements_IsZero_WhenNothingIsRegistered()
    {
        // the regression (2026-11-26): main-menu ObjectDB / Enable Mod off -> the old fixed sum said "expected 3" and
        // raised a CHECK OFF
        Assert.That(Expected(new[] { 3 }, new[] { false }), Is.EqualTo(0));
        Assert.That(Expected(new[] { 3, 4 }, new[] { false, false }), Is.EqualTo(0));
    }

    [Test]
    public void ExpectedRequirements_IgnoresBadInput()
    {
        Assert.That(Expected(null, new[] { true }), Is.EqualTo(0));
        Assert.That(Expected(new[] { 3 }, null), Is.EqualTo(0));
        Assert.That(Expected(new[] { 3, 4 }, new[] { true }), Is.EqualTo(3));
        Assert.That(Expected(new[] { -2, 3 }, new[] { true, true }), Is.EqualTo(3));
    }
}
