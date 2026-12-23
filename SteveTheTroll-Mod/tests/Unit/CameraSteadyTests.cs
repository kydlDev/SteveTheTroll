// CameraSteadyTests.cs - User 2026-12-11: the steady riding camera eases the head anchor frame-rate independently

using SteveTheTroll.Features.Riding.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>User 2026-12-11: the steady riding camera eases the head anchor frame-rate independently.</summary>
[TestFixture]
public class CameraSteadyTests
{
    [Test]
    public void Share_NoTime_IsZero()
    {
        Assert.That(CameraSteady.Share(0f, 0.35f), Is.EqualTo(0f));
        Assert.That(CameraSteady.Share(0.016f, 0f), Is.EqualTo(0f));
    }

    [Test]
    public void Share_OneTimeConstant_IsAboutSixtyThreePercent()
    {
        Assert.That(CameraSteady.Share(0.35f, 0.35f), Is.EqualTo(0.632f).Within(0.001f));
    }

    [Test]
    public void Share_IsFrameRateIndependent()
    {
        float one = CameraSteady.Share(0.1f, CameraSteady.Seconds);
        float two = 1f - (1f - CameraSteady.Share(0.05f, CameraSteady.Seconds)) *
            (1f - CameraSteady.Share(0.05f, CameraSteady.Seconds));
        Assert.That(two, Is.EqualTo(one).Within(0.0001f));
    }
}
