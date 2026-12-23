// RageOwnerRulesTests.cs - 2026-12-12 (user): a troll rages to protect its owner only when it is within 20 m of ...

using SteveTheTroll.Features.Trolls.Combat.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     2026-12-12 (user): a troll rages to protect its owner only when it is within 20 m of the owner AND the enemy is
///     within 15 m of the owner; an enemy within 15 m of the troll always sends it into rage; a rage that is on keeps
///     the owner's enemies.
/// </summary>
[TestFixture]
public class RageOwnerRulesTests
{
    private const float Range = 15f;
    private const float OwnerRange = 20f;

    [Test]
    public void Protects_EnemyNearOwner_TrollNearOwner_True()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RageRules.Protects(29f, 12f, 17f, Range, OwnerRange, false), Is.True);
            Assert.That(RageRules.Protects(35f, 15f, 20f, Range, OwnerRange, false), Is.True, "exactly on both limits");
        }
    }

    [Test]
    public void Protects_EnemyNearOwner_TrollFarFromOwner_False_UntilRaging()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RageRules.Protects(37f, 12f, 25f, Range, OwnerRange, false), Is.False,
                "the troll is more than 20 m from the owner");
            Assert.That(RageRules.Protects(37f, 12f, 25f, Range, OwnerRange, true), Is.True,
                "a rage that is on keeps the owner's enemies");
        }
    }

    [Test]
    public void Protects_EnemyOutOfBothRanges_False()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RageRules.Protects(17f, 17f, 17f, Range, OwnerRange, false), Is.False, "not calm-start");
            Assert.That(RageRules.Protects(17f, 17f, 17f, Range, OwnerRange, true), Is.False,
                "not while raging either");
        }
    }

    [Test]
    public void Protects_EnemyNearTroll_SelfProtection_True_WhateverTheOwnerDoes()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RageRules.Protects(10f, 60f, 50f, Range, OwnerRange, false), Is.True, "owner far away");
            Assert.That(RageRules.Protects(15f, -1f, -1f, Range, OwnerRange, false), Is.True, "no owner around");
            Assert.That(RageRules.Protects(15.1f, -1f, -1f, Range, OwnerRange, false), Is.False);
        }
    }

    [Test]
    public void Protects_RageOff_OrOwnerRangeOff_OrNoOwner()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RageRules.Protects(5f, 5f, 5f, 0f, OwnerRange, false), Is.False, "RageRange 0 = rage off");
            Assert.That(RageRules.Protects(40f, 5f, 5f, Range, 0f, false), Is.False,
                "RageOwnerRange 0: no owner clause");
            Assert.That(RageRules.Protects(40f, -1f, 5f, Range, OwnerRange, false), Is.False, "no owner around");
            Assert.That(RageRules.Protects(40f, 5f, -1f, Range, OwnerRange, false), Is.False, "troll distance unknown");
        }
    }
}
