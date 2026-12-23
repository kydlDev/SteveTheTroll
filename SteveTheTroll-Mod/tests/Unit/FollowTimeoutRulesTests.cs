// FollowTimeoutRulesTests.cs - / D-239: a follow order times out after FollowSeconds without another command

using SteveTheTroll.Features.Trolls.Home.Domain;

namespace SteveTheTroll.Tests.Unit;

/// D-239: a follow order times out after FollowSeconds without another command.
public class FollowTimeoutRulesTests
{
    [TestCase(0f, 30f, false)]
    [TestCase(29.9f, 30f, false)]
    [TestCase(30f, 30f, true)]
    [TestCase(300f, 30f, true)]
    [TestCase(300f, 0f, false)] // 0 = timeout off
    [TestCase(300f, -1f, false)]
    public void Expired_FollowsTheTimeout(float age, float timeout, bool expected)
    {
        Assert.That(FollowTimeoutRules.Expired(age, timeout), Is.EqualTo(expected));
    }
}
