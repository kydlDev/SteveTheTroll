using NUnit.Framework;
using SteveTheTroll.Features.Trolls.Combat.Domain;

namespace SteveTheTroll.Tests.Unit;

/// D-237: a troll takes on a hostile creature that stands right in front of it, even when the creature goes for nobody yet.
public class GuardRulesCloseTests
{
    [TestCase(true, true, 0f, true)]        // on top of it
    [TestCase(true, true, 36f, true)]       // exactly CloseRange (6 m)
    [TestCase(true, true, 36.01f, false)]   // just past it
    [TestCase(false, true, 4f, false)]      // no slippers, no raid: trolls stay out of it
    [TestCase(true, false, 4f, false)]      // the troll is far from its owner
    public void CloseEligible(bool defends, bool ownerNear, float toTroll2, bool expected)
    {
        Assert.That(GuardRules.CloseEligible(defends, ownerNear, toTroll2), Is.EqualTo(expected));
    }
}
