// ItemKit.cs - What a craftable item needs (KydlCore 1.2.0): the shown name and description ...

using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Configuration;
using UnityEngine;
using Plugin = SteveTheTroll.Bootstrap.Plugin;

namespace SteveTheTroll.Integrations.KydlCore;

/// <summary>
///     What a craftable item needs (KydlCore 1.2.0): the shown name and description (localisation tokens), the crafting
///     station and level, the icons and the recipe lines.
/// </summary>
internal sealed class ItemSpec
{
    internal readonly List<KyResource> Resources = new();
    internal string CraftingStation = "";
    internal string Description = "";
    internal Sprite[] Icons;
    internal int MinStationLevel = 1;
    internal string Name = "";

    /// <summary>One recipe line. Expected outcome: the line is in the recipe.</summary>
    internal bool AddRequirement(string item, int amount, int perLevel = 0, bool recover = true)
    {
        Resources.Add(new KyResource(item, amount) { AmountPerLevel = perLevel, Recover = recover });
        ModLog.Verbose(
            $"ItemSpec.AddRequirement: {Name} needs {amount} x {item} (+{perLevel} per level, recover {recover}) - " +
            $"{Resources.Count} line(s)");
        return Resources.Count > 0;
    }
}

/// <summary>
///     An item prefab cloned from a vanilla item (the clone and its ItemDrop; both null when the base was missing).
/// </summary>
internal sealed class ClonedItem
{
    internal ItemDrop ItemDrop;
    internal GameObject ItemPrefab;
}

/// <summary>
///     Adds the mod's items and pieces to the game through KydlCore 1.2.0 : a clone of a vanilla prefab with the mod's
///     name, description and icons, then one KY-Items contribution with RegisterInGame (KydlCore puts the prefab in the
///     network scene, the item and its recipe in every ObjectDB, a piece in the hammer's KY-Items category). The id is
///     "stevethetroll:&lt;key&gt;" (KyItemsContributions.IdOf).
/// </summary>
internal static class ItemKit
{
    /// <summary>
    ///     A copy of the vanilla item <paramref name="basePrefab" /> called <paramref name="name" /> with the spec's
    ///     name, description and icons. Expected outcome: both fields set (null fields when the base is not an item).
    /// </summary>
    internal static ClonedItem Clone(string name, string basePrefab, ItemSpec spec)
    {
        var result = new ClonedItem();
        GameObject clone = KyPrefabs.Clone(name, basePrefab);
        ItemDrop drop = clone != null ? clone.GetComponent<ItemDrop>() : null;
        if (drop == null)
        {
            ModLog.Warn(
                $"ItemKit.Clone: '{basePrefab}' for {name} - " +
                $"{(clone == null ? "not found" : "not an item (no ItemDrop)")}");
            if (clone != null)
            {
                Object.Destroy(clone);
            }

            ClonedItem cloneResult = result;
            return RuleLog.Decision("ItemKit.Clone:58", cloneResult);
        }

        ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
        if (!string.IsNullOrEmpty(spec.Name))
        {
            shared.m_name = spec.Name;
        }

        if (!string.IsNullOrEmpty(spec.Description))
        {
            shared.m_description = spec.Description;
        }

        if (spec.Icons != null && spec.Icons.Length > 0)
        {
            shared.m_icons = spec.Icons;
        }

        drop.m_itemData.m_dropPrefab = clone;
        result.ItemPrefab = clone;
        result.ItemDrop = drop;
        ModLog.Verbose(
            $"ItemKit.Clone: {name} cloned from {basePrefab} (name {shared.m_name}, description " +
            $"{shared.m_description}, icons {(shared.m_icons != null ? shared.m_icons.Length : 0)})");
        return result;
    }

    /// <summary>
    ///     Adds the cloned item to the game with its recipe. Expected outcome: true when KY-Items accepted it.
    /// </summary>
    internal static bool Publish(string key, ClonedItem item, ItemSpec spec, KyKind kind)
    {
        bool accepted = item != null && item.ItemPrefab != null && Publish(key, item.ItemPrefab, spec, kind);
        ModLog.Verbose($"ItemKit.Publish: {key} from a cloned item - {accepted}");
        return accepted;
    }

    /// <summary>
    ///     Adds the prefab (an item or a piece) to the game with the spec's recipe. Expected outcome: true when
    ///     KY-Items accepted it.
    /// </summary>
    internal static bool Publish(string key, GameObject prefab, ItemSpec spec, KyKind kind)
    {
        if (prefab == null)
        {
            ModLog.Warn($"ItemKit.Publish: {key} has no prefab - not added");
            return false;
        }

        KyRecipe recipe = null;
        if (spec != null && (spec.Resources.Count > 0 || !string.IsNullOrEmpty(spec.CraftingStation)))
        {
            recipe = new KyRecipe
            {
                CraftingStation = spec.CraftingStation ?? "",
                MinStationLevel = spec.MinStationLevel,
                Amount = 1,
                Resources = spec.Resources.ToArray()
            };
        }

        var contribution = new KyContribution
        {
            Id = KyItemsContributions.IdOf(key),
            ModGuid = Plugin.ModGuid,
            DisplayName = spec != null ? spec.Name : "",
            Prefab = prefab,
            Kind = kind,
            Recipe = recipe,
            RegisterInGame = true,
            Tags = new[] { "SteveTheTroll" }
        };

        // station, level, amount and ingredients are settings the server's admin decides; these values are the defaults
        bool recipeBound = KyRecipeConfig.Bind(Plugin.Instance.Config, ModSync.Sync, contribution, "Recipe - " + key);
        // bound after the plugin's own registration: the texts of these settings join the translation table
        int texts = recipeBound ? KyConfigText.Register(Plugin.Instance.Config) : 0;
        ModLog.Verbose($"ItemKit.Publish: the recipe of {key} is a setting: {recipeBound}, {texts} config text(s)");
        KyResult r = KyItems.Contribute(contribution);
        if (!r.Accepted)
        {
            ModLog.Warn($"ItemKit.Publish: KY-Items refused {key} ({prefab.name}): {r.Reason}");
        }

        ModLog.Verbose(
            $"ItemKit.Publish: {key} ({kind} '{prefab.name}', {(recipe != null ? recipe.Resources.Length : 0)} " +
            $"recipe line(s)) accepted {r.Accepted}");
        return r.Accepted;
    }
}
