// DepotSpreadTests.cs - / User 2026-12-11: a troll unloads across the 4 chests of a depot, not into one chest ...

using System.Collections.Generic;
using SteveTheTroll.Features.Trolls.Backpack.Domain;

namespace SteveTheTroll.Tests.Unit;

/// User 2026-12-11: a troll unloads across the 4 chests of a depot, not into one chest while the other three stay
/// empty.
public class DepotSpreadTests
{
    private static DepotRoom R(bool can, int used, int group)
    {
        return new DepotRoom(can, used, group);
    }

    [Test]
    public void FourChestsOfOneDepot_TakeTurnsByFewestStacks()
    {
        var chests = new List<DepotRoom> { R(true, 0, 0), R(true, 0, 0), R(true, 0, 0), R(true, 0, 0) };
        int[] counts = new int[4];
        for (int n = 0; n < 40; n++)
        {
            int i = DepotSpread.Pick(chests);
            counts[i]++;
            chests[i] = R(true, chests[i].Used + 1, 0);
        }

        Assert.That(counts, Is.EqualTo(new[] { 10, 10, 10, 10 }), "40 stacks spread evenly over the 4 chests");
    }

    [Test]
    public void TheNearestDepotWithRoomDecides_NotTheEmptiestChestOfAFarOne()
    {
        var chests = new List<DepotRoom> { R(true, 5, 0), R(true, 3, 0), R(true, 0, 1), R(true, 0, 1) };
        Assert.That(DepotSpread.Pick(chests), Is.EqualTo(1), "the near depot is used first, its emptier chest");
    }

    [Test]
    public void AFullOrOpenChest_IsSkipped_AndAFullDepotMovesOnToTheNext()
    {
        var chests = new List<DepotRoom> { R(false, 24, 0), R(false, 24, 0), R(true, 9, 1), R(true, 2, 1) };
        Assert.That(DepotSpread.Pick(chests), Is.EqualTo(3));
    }

    [Test]
    public void EqualChests_TheNearestFirst()
    {
        Assert.That(DepotSpread.Pick(new List<DepotRoom> { R(true, 4, 0), R(true, 4, 0) }), Is.EqualTo(0));
    }

    [Test]
    public void NothingFits_OrNoList_GivesMinusOne()
    {
        Assert.That(DepotSpread.Pick(new List<DepotRoom> { R(false, 24, 0) }), Is.EqualTo(-1));
        Assert.That(DepotSpread.Pick(new List<DepotRoom>()), Is.EqualTo(-1));
        Assert.That(DepotSpread.Pick(null), Is.EqualTo(-1));
    }
}
