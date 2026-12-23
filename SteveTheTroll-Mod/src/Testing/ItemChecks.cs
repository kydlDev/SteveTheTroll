// ItemChecks.cs - In-game checks of the slippers, the costume and their recipes

using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.Water.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Testing;

/// <summary>In-game checks of the slippers, the costume and their recipes.</summary>
internal static class ItemChecks
{
    private const int FewestCorners = 10000;
    private const int SlipperMaterials = 7;
    private const int SlipperBones = 53;
    private const string ExpectedName = "Fluffy Slippers";

    /// D-166: the slippers and their trolls are baked into the bundle prefab SlipperSkinParts: the prefab loads, its
    /// attach_skin has the skinned mesh with the player's 53 bones, and the item carries it.
    internal static string World_SlipperSkinAsset()
    {
        GameObject parts = BundleAssets.Load<GameObject>(BundleAssets.SlipperSkinParts);
        Transform skin = parts != null ? parts.transform.Find("attach_skin/SlipperSkin") : null;
        SkinnedMeshRenderer smr = skin != null ? skin.GetComponent<SkinnedMeshRenderer>() : null;
        GameObject prefab = SlipperPrefab();
        Transform onItem = prefab != null ? prefab.transform.Find("attach_skin/SlipperSkin") : null;
        (int verts, int mats, int bones) = CountsOf(smr);
        string detail = "prefab " + (parts != null) + ", skinned mesh " + (smr != null) + " (" + verts + " verts, " +
                        mats + " materials, " + bones + " bones), on the item " + (onItem != null);
        ModLog.Verbose("ItemChecks: World_SlipperSkinAsset " + detail);
        bool shape = verts > FewestCorners && mats == SlipperMaterials && bones == SlipperBones;
        return (shape && onItem != null ? "PASS: " : "FAIL: ") + detail;
    }

    /// T-007: the slipper item exists with its stats (armor 5, max quality 4, utility, frost resistant) and has a
    /// recipe.
    internal static string World_SlipperItem()
    {
        GameObject prefab = SlipperPrefab();
        ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
        if (drop == null)
        {
            return "FAIL: " + SlipperItem.PrefabName + " not in ObjectDB";
        }

        ItemDrop.ItemData.SharedData s = drop.m_itemData.m_shared;
        bool frost = ResistsFrost(s);
        Recipe recipe = ObjectDB.instance.GetRecipe(drop.m_itemData);
        Transform ground = prefab.transform.Find("attach");
        int slippers = GroundSlippers(ground);

        bool groundCol = ground != null && ground.GetComponent<BoxCollider>() != null;
        int hide = TrollHideAmount(recipe);
        string upgrades = UpgradeAmounts(recipe, out bool upgradesOk);
        string shown = Localization.instance != null ? Localization.instance.Localize(s.m_name) : s.m_name;
        string detail = "ground slippers " + slippers + ", ground collider " + groundCol + ", worn skin attach_skin " +
                        (prefab.transform.Find("attach_skin") != null) + ", type " + s.m_itemType + ", armor " +
                        s.m_armor + " +" + s.m_armorPerLevel + "/q, max quality " + s.m_maxQuality +
                        ", frost resistant " + frost + ", recipe " + (recipe != null) + ", TrollHide " + hide +
                        " (expected " + SlipperItem.TrollHideCost + "), upgrades q2/q3/q4 " + upgrades + " (expected " +
                        SlipperItem.UpgradeCostPerItem + " each), name " + s.m_name + " = '" + shown + "' (expected '" +
                        ExpectedName + "')";
        ModLog.Verbose("ItemChecks: World_SlipperItem " + detail);
        bool[] parts =
        {
            s.m_itemType == ItemDrop.ItemData.ItemType.Utility, Mathf.Approximately(s.m_armor, SlipperItem.BaseArmor),
            s.m_maxQuality == SlipperItem.MaxQuality, frost, recipe != null, hide == SlipperItem.TrollHideCost,
            upgradesOk, shown == ExpectedName, slippers == 2, groundCol,
            // D-168: the worn slippers (with the baked trolls) ARE the attach_skin mesh
            prefab.transform.Find("attach_skin") != null
        };
        bool ok = Array.TrueForAll(parts, part => part);
        return (ok ? "PASS: " : "FAIL: ") + detail;
    }

    internal static GameObject SlipperPrefab()
    {
        GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(SlipperItem.PrefabName) : null;
        return RuleLog.Decision("ItemChecks.SlipperPrefab", prefab);
    }

    internal static (int Verts, int Mats, int Bones) CountsOf(SkinnedMeshRenderer skin)
    {
        (int, int, int) counts = skin != null && skin.sharedMesh != null
            ? (skin.sharedMesh.vertexCount, skin.sharedMaterials.Length, skin.bones.Length)
            : (0, 0, 0);
        return RuleLog.Decision("ItemChecks.CountsOf", counts);
    }

    internal static bool ResistsFrost(ItemDrop.ItemData.SharedData shared)
    {
        bool frost = shared.m_damageModifiers != null && shared.m_damageModifiers.Exists(m =>
            m.m_type == HitData.DamageType.Frost && m.m_modifier == HitData.DamageModifier.Resistant);
        return RuleLog.Decision("ItemChecks.ResistsFrost", frost);
    }

    internal static int GroundSlippers(Transform ground)
    {
        int found = 0;
        if (ground != null)
        {
            found = new[] { "SlipperDropLeft", "SlipperDropRight" }.Count(name => ground.Find(name) != null);
        }

        return RuleLog.Decision("ItemChecks.GroundSlippers", found);
    }

    // D-075 / D-076 / D-080: the four costume items, their set, the plush feet, the ground looks and the club numbers.
    internal static string World_CostumeItems()
    {
        ObjectDB db = ObjectDB.instance;
        if (db == null)
        {
            return "SKIP: no ObjectDB";
        }

        var sb = new StringBuilder();
        bool ok = true;
        foreach (string n in new[] { CostumeItems.HelmetName, CostumeItems.ChestName, CostumeItems.LegsName })
        {
            ok &= CostumePieceOk(db, n, sb);
        }

        bool slippersInSet = SlipperItem.Shared != null && SlipperItem.Shared.m_setName == CostumeItems.SetName;
        bool clubOk = ClubOk(db);
        bool seOk = SetEffectOk(db);
        sb.Append("slippers in the set " + slippersInSet + ", club " + clubOk + ", set effect " + seOk);
        ModLog.Verbose("ItemChecks: World_CostumeItems " + sb);
        bool all = ok && slippersInSet && clubOk && seOk;
        return (all ? "PASS: " : "FAIL: ") + sb;
    }

    // One costume piece: present, with the armor / set data of the design, a recipe, a ground collider and an icon.
    internal static bool CostumePieceOk(ObjectDB db, string n, StringBuilder sb)
    {
        GameObject prefab = db.GetItemPrefab(n);
        ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
        if (drop == null)
        {
            sb.Append(n + " missing; ");
            return false;
        }

        ItemDrop.ItemData.SharedData sh = drop.m_itemData.m_shared;
        bool recipe = db.GetRecipe(drop.m_itemData) != null;
        bool col = drop.GetComponent<BoxCollider>() != null;
        bool[] parts =
        {
            Mathf.Approximately(sh.m_armor, CostumeItems.Armor),
            Mathf.Approximately(sh.m_armorPerLevel, CostumeItems.ArmorPerLevel),
            sh.m_maxQuality == CostumeItems.MaxQuality, sh.m_setName == CostumeItems.SetName,
            sh.m_setSize == CostumeItems.SetSize, sh.m_setStatusEffect != null, recipe, col, sh.m_icons?.Length > 0
        };
        bool good = Array.TrueForAll(parts, part => part);
        if (n == CostumeItems.LegsName)
        {
            // 2026-11-04: the costume has no shoes - the legs piece carries the trousers only, the player's own legs /
            // feet show (CostumeBareFeet)
            Transform skin = drop.transform.Find("attach_skin");
            good &= skin != null && skin.Find("CostumeFeet") == null;
        }

        sb.Append(n + " armor " + sh.m_armor + " +" + sh.m_armorPerLevel + " q" + sh.m_maxQuality + " set '" +
                  sh.m_setName + "' " + sh.m_setSize + " recipe " + recipe + " ground collider " + col +
                  (good ? " ok; " : " WRONG; "));
        return good;
    }

    internal static bool ClubOk(ObjectDB db)
    {
        GameObject prefab = db.GetItemPrefab(CostumeItems.ClubName);
        ItemDrop club = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
        if (club == null || club.m_itemData.m_shared.m_secondaryAttack == null)
        {
            return false;
        }

        ItemDrop.ItemData.SharedData shared = club.m_itemData.m_shared;
        bool[] parts =
        {
            Mathf.Approximately(shared.m_damages.m_blunt, CostumeItems.ClubBlunt),
            Mathf.Approximately(shared.m_damages.m_pickaxe, CostumeItems.ClubPickaxe),
            shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon,
            shared.m_secondaryAttack.m_attackAnimation == CostumeItems.ClubSecondaryAnimation,
            Mathf.Approximately(shared.m_secondaryAttack.m_damageMultiplier, CostumeItems.ClubSecondaryDamage),
            club.transform.Find("attach/stt_club_model") != null, db.GetRecipe(club.m_itemData) != null
        };
        return Array.TrueForAll(parts, part => part);
    }

    internal static bool SetEffectOk(ObjectDB db)
    {
        var se = db.GetStatusEffect(CostumeItems.SetEffectName.GetStableHashCode()) as SE_Stats;
        bool looks = se != null && se.m_icon != null;
        bool moves = looks && Mathf.Approximately(se.m_speedModifier, CostumeItems.SetSpeed) &&
                     Mathf.Approximately(se.m_addMaxCarryWeight, 0f);
        return moves && Mathf.Approximately(se.m_runStaminaDrainModifier, CostumeItems.SetStamina) &&
               Mathf.Approximately(se.m_staggerModifier, -CostumeItems.SetStaggerResistance); // D-125
    }

    // D-076: our five recipes show once the player knows ANY of their materials (the pure rule + the local player's
    // known recipes).
    internal static string World_RecipeUnlock()
    {
        bool rule = RecipeUnlockPatch.AnyKnown(new[] { "$item_trollhide", "$item_deerhide" },
                        new HashSet<string> { "$item_deerhide" })
                    && !RecipeUnlockPatch.AnyKnown(new[] { "$item_trollhide" }, new HashSet<string> { "$item_wood" });
        Player p = Player.m_localPlayer;
        ObjectDB db = ObjectDB.instance;
        if (p == null || db == null)
        {
            return (rule ? "SKIP: " : "FAIL: ") + "rule " + rule + ", no player / ObjectDB for the known recipes";
        }

        HashSet<string> known = AccessTools.FieldRefAccess<Player, HashSet<string>>("m_knownMaterial")(p);
        bool station = (bool)AccessTools.Method(typeof(Player), "KnowStationLevel")
            .Invoke(p, new object[] { "$piece_workbench", 1 }); // private in 1.0.20
        var sb = new StringBuilder("rule " + rule + ", workbench known " + station + "; ");
        bool ok = rule;
        foreach (string n in new[]
                 {
                     SlipperItem.PrefabName, CostumeItems.HelmetName, CostumeItems.ChestName, CostumeItems.LegsName,
                     CostumeItems.ClubName
                 })
        {
            ok &= RecipeLine(p, db, known, station, n, sb);
        }

        ModLog.Verbose("ItemChecks: World_RecipeUnlock " + sb);
        return (ok ? "PASS: " : "FAIL: ") + sb;
    }

    // One item: with the workbench known and a material known the recipe must be known. Appends the finding.
    internal static bool RecipeLine(Player p, ObjectDB db, HashSet<string> known, bool station, string n,
        StringBuilder sb)
    {
        ItemDrop drop = db.GetItemPrefab(n) != null ? db.GetItemPrefab(n).GetComponent<ItemDrop>() : null;
        Recipe recipe = drop != null ? db.GetRecipe(drop.m_itemData) : null;
        bool good = false;
        if (recipe == null)
        {
            sb.Append(n + " no recipe; ");
        }
        else
        {
            var mats = new List<string>();
            foreach (Piece.Requirement r in recipe.m_resources)
            {
                if (r != null && r.m_resItem != null)
                {
                    mats.Add(r.m_resItem.m_itemData.m_shared.m_name);
                }
            }

            bool any = RecipeUnlockPatch.AnyKnown(mats, known);
            bool isKnown = p.IsRecipeKnown(drop.m_itemData.m_shared.m_name);
            good = !station || !any || isKnown;
            sb.Append(n + " material known " + any + ", recipe known " + isKnown + (good ? "; " : " WRONG; "));
        }

        return good;
    }

    /// D-035: upgrade amounts of the slippers' TrollHide and Blueberries at quality 2, 3 and 4 (through the patched
    /// GetAmount).
    internal static string UpgradeAmounts(Recipe recipe, out bool ok)
    {
        ok = recipe != null && recipe.m_resources != null;
        var sb = new StringBuilder();
        if (!ok)
        {
            return "no recipe";
        }

        foreach (Piece.Requirement r in recipe.m_resources)
        {
            if (r == null || r.m_resItem == null || r.m_amountPerLevel <= 0)
            {
                continue;
            }

            sb.Append(r.m_resItem.name).Append(' ');
            for (int q = 2; q <= SlipperItem.MaxQuality; q++)
            {
                int a = r.GetAmount(q);
                sb.Append(a).Append(q < SlipperItem.MaxQuality ? "/" : " ");
                ok &= a == SlipperItem.UpgradeCostPerItem;
            }
        }

        ModLog.Verbose("ItemChecks: slipper upgrade amounts " + sb + "ok " + ok);
        return sb.ToString().Trim();
    }

    /// D-034: TrollHide amount in the slippers' recipe (-1 = no recipe / no TrollHide line).
    internal static int TrollHideAmount(Recipe recipe)
    {
        int amount = -1;
        if (recipe != null && recipe.m_resources != null)
        {
            foreach (Piece.Requirement r in recipe.m_resources)
            {
                if (r != null && r.m_resItem != null && r.m_resItem.name == "TrollHide")
                {
                    amount = r.m_amount;
                }
            }
        }

        ModLog.Verbose("ItemChecks: slipper recipe TrollHide amount " + amount);
        return amount;
    }
}
