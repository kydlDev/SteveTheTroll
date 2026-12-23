// PreviewAndSettingsQualityTests.cs - The sample data of the costume shows the real numbers and texts of the game, and
// the ...

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     The sample data of the costume shows the real numbers and texts of the game, and the texts of the data used in
///     the log.
/// </summary>
[TestFixture]
public class PreviewAndSettingsQualityTests
{
    private static string F(float v)
    {
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    // ---- CostumeData (the Unity preview sample = the game's items) ----

    private const string Items = "SteveTheTroll.Features.Costume.Infrastructure.CostumeItems";

    private static float Const(string name)
    {
        return Convert.ToSingle(ModAssembly.GetStatic(Items, name));
    }

    [Test]
    public void Sample_ClubNumbers_AreTheGames()
    {
        var d = CostumeData.Sample();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                new[]
                {
                    d.ClubBlunt, d.ClubChop, d.ClubPickaxe, d.ClubBluntPerLevel, d.ClubChopPerLevel,
                    d.ClubPickaxePerLevel
                },
                Is.EqualTo(new[]
                {
                    Const("ClubBlunt"), Const("ClubChop"), Const("ClubPickaxe"), Const("ClubBluntPerLevel"),
                    Const("ClubChopPerLevel"), Const("ClubPickaxePerLevel")
                }));
            Assert.That(d.ClubMaxQuality, Is.EqualTo((int)ModAssembly.GetStatic(Items, "MaxQuality")));
        }
    }

    [Test]
    public void Sample_SetEffects_AreTheGames()
    {
        var d = CostumeData.Sample();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d.SetEffects, Is.EqualTo(new[]
            {
                "+" + F(Const("SetSpeed") * 100f) + " % movement speed",
                "+" + F(Const("SetCarryPercent") * 100f) + " % carry weight",
                F(Const("SetStamina") * 100f) + " % stamina use",
                "Up to " + (int)ModAssembly.GetStatic(Items, "SetTrollLimit") + " tamed trolls",
                "-" + F(Const("SetStaggerResistance") * 100f) + " % stagger"
            }));
            Assert.That(d.SetSize, Is.EqualTo((int)ModAssembly.GetStatic(Items, "SetSize")));
        }
    }

    // the mod's English texts (UiText is compiled into the mod, not linked here)
    private static string En(string key)
    {
        return (string)((IDictionary)ModAssembly.GetStatic("SteveTheTroll.Ui.UiText", "En"))[key];
    }

    [Test]
    public void Sample_NamesAndTexts_AreTheEnglishTexts()
    {
        var d = CostumeData.Sample();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d.SetName, Is.EqualTo(En("stevethetroll_se_set")));
            Assert.That(d.ClubName, Is.EqualTo(En("stevethetroll_club")));
            Assert.That(d.SetDescription, Is.Not.Empty);
            Assert.That(d.ClubDescription, Is.Not.Empty);
            Assert.That(d.Station, Is.EqualTo("Workbench"));
            Assert.That(d.Pieces.ConvertAll(p => p.Name),
                Is.EqualTo(new[]
                {
                    En("stevethetroll_costume_helmet"), En("stevethetroll_costume_chest"),
                    En("stevethetroll_costume_legs")
                }));
            Assert.That(d.Pieces.ConvertAll(p => p.SlotKey),
                Is.EqualTo(new[]
                {
                    "stevethetroll_details_slot_helmet", "stevethetroll_details_slot_chest",
                    "stevethetroll_details_slot_legs"
                }));
            Assert.That(d.Pieces.ConvertAll(p => p.WornQuality), Is.EqualTo(new[] { 0, 1, 1 }),
                "the sample head is not worn, suit and trousers are");
        }
    }

    [Test]
    public void Sample_Recipes_AreTheGames()
    {
        var d = CostumeData.Sample();
        foreach (CostumeData.Piece p in d.Pieces)
        {
            Assert.That(p.Recipe.ConvertAll(i => i.Name + " " + i.Amount + "+" + i.PerUpgrade),
                Is.EqualTo(new[] { "Troll hide 5+2", "Deer hide 4+0", "Blueberries 6+2" }), p.Name);
        }

        Assert.That(d.ClubRecipe.ConvertAll(i => i.Name + " " + i.Amount + "+" + i.PerUpgrade),
            Is.EqualTo(new[] { "Core wood 15+5", "Fine wood 15+5", "Thistle 10+0", "Troll hide 2+0" }));
    }

    [Test]
    public void New_IsEmpty()
    {
        var d = new CostumeData();
        var p = new CostumeData.Piece();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                new[] { d.SetName, d.SetDescription, d.ClubName, d.ClubDescription, d.Station, p.Name, p.SlotKey },
                Is.All.Empty);
            Assert.That(new[] { d.SetSize, d.ClubMaxQuality, d.StationLevel, p.MaxQuality },
                Is.EqualTo(new[] { 4, 1, 1, 1 }));
        }
    }

    [Test]
    public void ToString_SampleAndPiece()
    {
        var d = CostumeData.Sample();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(d.ToString(),
                Is.EqualTo(
                    "costume 3 piece(s), set 'Steve The Troll' 3/4 worn, 5 effect(s), club 'Troll Club' 150/50/50"));
            Assert.That(d.Pieces[1].ToString(),
                Is.EqualTo("Troll Mascot Suit (armor 20 +5/q, max q4, worn q1, recipe 3)"));
        }
    }
}
