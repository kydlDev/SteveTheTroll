// LegacyConfigRulesTests.cs - The old value of a moved or renamed switch is read from the captured .cfg lines (no ...

using SteveTheTroll.Configuration;

namespace SteveTheTroll.Tests.Unit;

/// <summary>The old value of a moved or renamed switch is read from the captured .cfg lines (no reflection).</summary>
[TestFixture]
public class LegacyConfigRulesTests
{
    private static readonly string[] Cfg =
    {
        "## header", "[General]", "# Enable mod = true", "Enable mod = false", "", "[Slippers]", "Enable = False",
        "Other = maybe"
    };

    [Test]
    public void OldBool_ReadsTheFirstPairThatHoldsABool()
    {
        Assert.That(LegacyConfigRules.OldBool(Cfg, true, "General", "Missing", "General", "Enable mod"), Is.False);
        Assert.That(LegacyConfigRules.OldBool(Cfg, true, "Slippers", "Enable"), Is.False);
    }

    [Test]
    public void OldBool_GivesTheFallbackWhenNothingMatches()
    {
        Assert.That(LegacyConfigRules.OldBool(Cfg, true, "General", "Nope"), Is.True);
        Assert.That(LegacyConfigRules.OldBool(Cfg, false, "Slippers", "Other"), Is.False, "not a bool");
        Assert.That(LegacyConfigRules.OldBool(Cfg, true, "Trolls", "Enable mod"), Is.True, "wrong section");
        Assert.That(LegacyConfigRules.OldBool(new string[0], true, "General", "Enable mod"), Is.True);
    }

    [Test]
    public void TryValue_IgnoresCommentedLines()
    {
        bool found = LegacyConfigRules.TryValue(new[] { "[A]", "# K = false" }, "A", "K", out bool v);
        Assert.That(found, Is.False);
        Assert.That(v, Is.False);
    }
}
