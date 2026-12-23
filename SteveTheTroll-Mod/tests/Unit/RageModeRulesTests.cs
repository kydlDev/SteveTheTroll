// RageModeRulesTests.cs - D-238 (user 2026-12-11): the rage clock of a tamed troll. 10 s at first, +5 s while an ...

using SteveTheTroll.Features.Trolls.Combat.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     D-238 (user 2026-12-11): the rage clock of a tamed troll. 10 s at first, +5 s while an enemy is still near or
///     another one comes near, at most 30 s in total, then 30 s of calm; when the time is up and no enemy is near, calm
///     and the same 30 s lock (D-240).
/// </summary>
[TestFixture]
public class RageModeRulesTests
{
    private const float Extend = 5f;
    private const float Max = 30f;
    private const float Lock = 30f;

    private static RageState Raging(float startedAt, float endsAt)
    {
        return new RageState { Raging = true, StartedAt = startedAt, EndsAt = endsAt };
    }

    [TestCase(15f, 99f, 15f, true)]
    [TestCase(15.1f, 99f, 15f, false)]
    [TestCase(99f, 15f, 15f, true)]
    [TestCase(99f, 15.1f, 15f, false)]
    [TestCase(99f, -1f, 15f, false)]
    [TestCase(1f, 1f, 0f, false)]
    [TestCase(0f, 0f, 0f, false)]
    [TestCase(99f, 0f, 15f, true)]
    public void InRange_TheTrollOrItsOwnerIsClose(float toTroll, float toOwner, float range, bool expected)
    {
        Assert.That(RageRules.InRange(toTroll, toOwner, range), Is.EqualTo(expected));
    }

    [Test]
    public void CanBegin_OnlyWhenCalmAndNotLocked()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RageRules.CanBegin(new RageState(), 0f), Is.True, "a troll that never raged");
            Assert.That(RageRules.CanBegin(new RageState { LockedUntil = 60f }, 59.9f), Is.False, "locked");
            Assert.That(RageRules.CanBegin(new RageState { LockedUntil = 60f }, 60f), Is.True, "lock over");
            Assert.That(RageRules.CanBegin(Raging(0f, 10f), 99f), Is.False, "already raging");
        }
    }

    [Test]
    public void Begin_StartsTheClock()
    {
        RageState state = RageRules.Begin(new RageState { LockedUntil = 5f }, 100f, 10f);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(state.Raging, Is.True);
            Assert.That(state.StartedAt, Is.EqualTo(100f));
            Assert.That(state.EndsAt, Is.EqualTo(110f));
            Assert.That(state.LockedUntil, Is.EqualTo(5f), "the old lock is kept (it is over by now)");
        }
    }

    [Test]
    public void Advance_CalmStaysCalm()
    {
        RageState state = new() { LockedUntil = 7f };
        RageState next = RageRules.Advance(state, 100f, true, true, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(next.Raging, Is.False);
            Assert.That(next.LockedUntil, Is.EqualTo(7f));
        }
    }

    [Test]
    public void Advance_NoEnemyNear_KeepsRagingUntilTheTimeIsUp()
    {
        RageState next = RageRules.Advance(Raging(0f, 10f), 3f, false, false, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(next.Raging, Is.True, "D-240: the rage runs out its time even when the enemies are gone");
            Assert.That(next.EndsAt, Is.EqualTo(10f));
        }
    }

    [Test]
    public void Advance_TimeUpWithNoEnemy_CalmsAndLocks()
    {
        RageState next = RageRules.Advance(Raging(0f, 10f), 10f, false, false, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(next.Raging, Is.False);
            Assert.That(next.LockedUntil, Is.EqualTo(40f), "30 s after it ended");
            Assert.That(RageRules.CanBegin(next, 39f), Is.False);
            Assert.That(RageRules.CanBegin(next, 40f), Is.True);
        }
    }

    [Test]
    public void Advance_EnemyStillNear_KeepsTheTenSeconds()
    {
        RageState next = RageRules.Advance(Raging(0f, 10f), 9.9f, true, false, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(next.Raging, Is.True);
            Assert.That(next.EndsAt, Is.EqualTo(10f));
        }
    }

    [Test]
    public void Advance_TimeUpWithEnemyNear_AddsFiveSeconds()
    {
        RageState next = RageRules.Advance(Raging(0f, 10f), 10f, true, false, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(next.Raging, Is.True);
            Assert.That(next.EndsAt, Is.EqualTo(15f));
        }
    }

    [Test]
    public void Advance_LateLook_ExtendsFromNow()
    {
        RageState next = RageRules.Advance(Raging(0f, 10f), 12f, true, false, Extend, Max, Lock);
        Assert.That(next.EndsAt, Is.EqualTo(17f), "never an end time that is already in the past");
    }

    [Test]
    public void Advance_NewEnemy_AddsFiveSeconds()
    {
        RageState next = RageRules.Advance(Raging(0f, 10f), 4f, true, true, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(next.Raging, Is.True);
            Assert.That(next.EndsAt, Is.EqualTo(15f));
        }
    }

    [Test]
    public void Advance_NewEnemyAtTheEnd_ExtendsOnlyOnce()
    {
        RageState next = RageRules.Advance(Raging(0f, 10f), 10f, true, true, Extend, Max, Lock);
        Assert.That(next.EndsAt, Is.EqualTo(15f).Within(0.001f), "the new enemy and the time up count as one look");
    }

    [Test]
    public void Advance_NeverLongerThanTheHardLimit()
    {
        RageState next = RageRules.Advance(Raging(0f, 28f), 20f, true, true, Extend, Max, Lock);
        Assert.That(next.EndsAt, Is.EqualTo(30f));
    }

    [Test]
    public void Advance_HardLimit_CalmsAndLocks()
    {
        RageState next = RageRules.Advance(Raging(0f, 30f), 30f, true, false, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(next.Raging, Is.False);
            Assert.That(next.LockedUntil, Is.EqualTo(60f));
        }
    }

    [Test]
    public void Advance_JustBeforeTheHardLimit_StillRaging()
    {
        RageState next = RageRules.Advance(Raging(0f, 30f), 29.9f, true, false, Extend, Max, Lock);
        Assert.That(next.Raging, Is.True);
    }

    [Test]
    public void Advance_WholeFight_TenFiveFiveFiveFiveThenLocked()
    {
        RageState state = RageRules.Begin(new RageState(), 0f, 10f);
        float[] looks = { 10f, 15f, 20f, 25f };
        float[] ends = { 15f, 20f, 25f, 30f };
        for (int i = 0; i < looks.Length; i++)
        {
            state = RageRules.Advance(state, looks[i], true, false, Extend, Max, Lock);
            Assert.That(state.EndsAt, Is.EqualTo(ends[i]), "look at " + looks[i]);
        }

        state = RageRules.Advance(state, 30f, true, false, Extend, Max, Lock);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(state.Raging, Is.False);
            Assert.That(RageRules.CanBegin(state, 59f), Is.False);
            Assert.That(RageRules.CanBegin(state, 60f), Is.True);
        }
    }

    [Test]
    public void SpeedFactor_OnlyWhileRaging()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(RageRules.SpeedFactor(1.25f, false, 1.5f), Is.EqualTo(1.25f));
            Assert.That(RageRules.SpeedFactor(1.25f, true, 1.5f), Is.EqualTo(1.875f).Within(0.0001f));
        }
    }
}
