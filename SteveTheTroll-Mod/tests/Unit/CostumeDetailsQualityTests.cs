// CostumeDetailsQualityTests.cs - Every row of the F6 Costume tab (CostumeDetailsBuilder): the sample, items of quality
// ...

using System.Collections.Generic;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     Every row of the F6 Costume tab (CostumeDetailsBuilder): the sample, items of quality 1, empty lists and
///     decimals.
/// </summary>
[TestFixture]
public class CostumeDetailsQualityTests
{
    // ---- CostumeDetailsBuilder: every row of the sample (what the F6 Costume tab shows) ----

    private static string K(string key)
    {
        return key;
    }

    private static List<string> Rows(List<DetailGroup> groups)
    {
        var all = new List<string>();
        foreach (DetailGroup g in groups)
        {
            all.Add("# " + g);
            foreach (DetailRow r in g.Rows)
            {
                all.Add(r.ToString());
            }
        }

        return all;
    }

    [Test]
    public void Sample_EveryRow()
    {
        var expected = new List<string>
        {
            "# stevethetroll_details_set: Steve The Troll (2 rows)", "stevethetroll_details_set_worn = 3 / 4",
            "stevethetroll_details_set_effects = +50 % movement speed, +25 % carry weight, -50 % stamina use, Up to " +
            "5 tamed trolls, -75 % stagger"
        };
        string[] names = { "Troll Mascot Head", "Troll Mascot Suit", "Troll Mascot Trousers" };
        string[] slots = { "helmet", "chest", "legs" };
        for (int i = 0; i < 3; i++)
        {
            expected.Add("# " + names[i] + " (5 rows)");
            expected.Add("stevethetroll_details_slot = stevethetroll_details_slot_" + slots[i]);
            expected.Add("stevethetroll_details_armor = 20 -> 35");
            expected.Add("stevethetroll_details_worn = " +
                         (i == 0 ? "stevethetroll_details_not_worn" : "stevethetroll_details_quality 1"));
            expected.Add("stevethetroll_details_recipe = 5 Troll hide, 4 Deer hide, 6 Blueberries");
            expected.Add("stevethetroll_details_upgrade = 2 Troll hide, 2 Blueberries");
        }

        expected.AddRange(new[]
        {
            "# Troll Club (6 rows)", "stevethetroll_details_blunt = 150 -> 255",
            "stevethetroll_details_chop = 50 -> 110", "stevethetroll_details_pickaxe = 50 -> 110",
            "stevethetroll_details_recipe = 15 Core wood, 15 Fine wood, 10 Thistle, 2 Troll hide",
            "stevethetroll_details_upgrade = 5 Core wood, 5 Fine wood",
            "stevethetroll_details_station = Workbench (stevethetroll_details_level 1)"
        });
        Assert.That(Rows(CostumeDetailsBuilder.Build(CostumeData.Sample(), K)), Is.EqualTo(expected));
    }

    [Test]
    public void QualityOne_NoMaxNoUpgrade_EmptyListsShowDash_Decimals()
    {
        var d = new CostumeData
        {
            SetName = "S",
            ClubName = "C",
            ClubBlunt = 12.5f,
            ClubChop = 1f,
            ClubPickaxe = 0f,
            ClubMaxQuality = 1,
            Station = "W",
            StationLevel = 2
        };
        var p = new CostumeData.Piece
        {
            Name = "P",
            SlotKey = "k",
            Armor = 3f,
            ArmorPerLevel = 9f,
            MaxQuality = 1,
            WornQuality = 1
        };
        p.Recipe.Add(new SlipperData.Ingredient("X", 0, 4));
        d.Pieces.Add(p);
        d.ClubRecipe.Add(new SlipperData.Ingredient("Y", 0, 0));
        Assert.That(Rows(CostumeDetailsBuilder.Build(d, K)), Is.EqualTo(new[]
        {
            "# stevethetroll_details_set: S (2 rows)", "stevethetroll_details_set_worn = 0 / 4",
            "stevethetroll_details_set_effects = -",
            "# P (4 rows)", "stevethetroll_details_slot = k", "stevethetroll_details_armor = 3",
            "stevethetroll_details_worn = stevethetroll_details_quality 1",
            "stevethetroll_details_recipe = -",
            "# C (5 rows)", "stevethetroll_details_blunt = 12.5", "stevethetroll_details_chop = 1",
            "stevethetroll_details_pickaxe = 0",
            "stevethetroll_details_recipe = -", "stevethetroll_details_station = W (stevethetroll_details_level 2)"
        }));
    }
}
