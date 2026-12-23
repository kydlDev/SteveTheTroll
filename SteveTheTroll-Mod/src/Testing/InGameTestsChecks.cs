// InGameTestsChecks.cs - D-100 (user: "we have to make sure it all works as it should"): in-game checks of the ...

using SteveTheTroll.Core;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Testing;

/// <summary>
///     D-100 (user: "we have to make sure it all works as it should"): in-game checks of the content and the bed rules.
///     GameProbe runs every static string Startup_* / World_* of InGameTests (this file is the same class) and reads
///     "PASS: / FAIL: / SKIP: detail".
/// </summary>
internal static partial class InGameTests
{
    /// Every asset the mod loads (BundleAssets.All) loads from the real bundle with its type.
    internal static string World_BundleAssets()
    {
        if (Plugin.Bundle == null)
        {
            return "FAIL: no AssetBundle loaded";
        }

        var missing = new List<string>();
        foreach (KeyValuePair<string, Type> a in BundleAssets.All)
        {
            if (Plugin.Bundle.LoadAsset(a.Key, a.Value) == null)
            {
                missing.Add(a.Value.Name + " " + a.Key);
            }
        }

        string detail = BundleAssets.All.Length + " asset(s) checked, " + Plugin.Bundle.GetAllAssetNames().Length +
                        " in the bundle" +
                        (missing.Count > 0 ? "; MISSING: " + string.Join(", ", missing.ToArray()) : "");
        ModLog.Verbose("InGameTests: World_BundleAssets " + detail);
        return (missing.Count == 0 ? "PASS: " : "FAIL: ") + detail;
    }

    /// Every English text of the mod is known to the game's localization (the player never sees a raw key).
    internal static string World_Texts()
    {
        Localization l = Localization.instance;
        if (l == null)
        {
            return "SKIP: no Localization yet";
        }

        var raw = new List<string>();
        foreach (string key in UiText.En.Keys)
        {
            string shown = l.Localize("$" + key);
            if (string.IsNullOrEmpty(shown) || shown.Contains(key))
            {
                raw.Add(key);
            }
        }

        string detail = UiText.En.Count + " text(s), " + raw.Count + " not localized" +
                        (raw.Count > 0 ? ": " + string.Join(", ", raw.ToArray()) : "");
        ModLog.Verbose("InGameTests: World_Texts " + detail);
        return (raw.Count == 0 ? "PASS: " : "FAIL: ") + detail;
    }

    /// The game methods the bed / spawn / tooltip / costume rules hook into carry this mod's Harmony patch (a renamed
    /// game method would make a rule silently stop working).
    internal static string World_CriticalPatches()
    {
        var want = new List<KeyValuePair<string, MethodBase>>
        {
            Hook("SpawnSystem.UpdateSpawnList (spawn boost)",
                AccessTools.Method(typeof(SpawnSystem), "UpdateSpawnList")),
            Hook("SpawnSystem.IsSpawnPointGood (200 - 500 m ring)",
                AccessTools.Method(typeof(SpawnSystem), "IsSpawnPointGood")),
            Hook("SpawnSystem.Spawn (log + stars)", AccessTools.Method(typeof(SpawnSystem), "Spawn")),
            Hook("Humanoid.StartAttack (no-hit zone)",
                AccessTools.Method(typeof(Humanoid), nameof(Humanoid.StartAttack))),
            Hook("Game.Logout (trolls to the home ring)", AccessTools.Method(typeof(Game), nameof(Game.Logout))),
            Hook("SE_Stats.GetTooltipString (one stamina line)",
                AccessTools.Method(typeof(SE_Stats), nameof(SE_Stats.GetTooltipString))),
            Hook("Player.HaveRequirementItems (recipes unlock)",
                AccessTools.Method(typeof(Player), "HaveRequirementItems")),
            Hook("VisEquipment.UpdateEquipmentVisuals (costume body)",
                AccessTools.Method(typeof(VisEquipment), "UpdateEquipmentVisuals"))
        };
        AddTooltipHooks(want);

        var bad = new List<string>();
        foreach (KeyValuePair<string, MethodBase> w in want)
        {
            Patches info = w.Value != null ? Harmony.GetPatchInfo(w.Value) : null;
            if (info == null || !info.Owners.Contains(Plugin.ModGuid))
            {
                bad.Add(w.Key + (w.Value == null ? " (method not found)" : " (not patched)"));
            }
        }

        string detail = want.Count + " hook(s) checked" +
                        (bad.Count > 0 ? "; WRONG: " + string.Join(", ", bad.ToArray()) : "");
        ModLog.Verbose("InGameTests: World_CriticalPatches " + detail);
        return (bad.Count == 0 ? "PASS: " : "FAIL: ") + detail;
    }

    /// The static tooltip methods of an item, whatever their other parameters are.
    private static void AddTooltipHooks(List<KeyValuePair<string, MethodBase>> want)
    {
        foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(ItemDrop.ItemData)))
        {
            if (m.Name == "GetTooltip" && m.IsStatic && m.GetParameters().Length > 0 &&
                m.GetParameters()[0].ParameterType == typeof(ItemDrop.ItemData))
            {
                want.Add(Hook("ItemData.GetTooltip (set kept secret)", m));
            }
        }
        ModLog.Verbose($"InGameTests.AddTooltipHooks: {want.Count} hook(s)");
    }

    private static KeyValuePair<string, MethodBase> Hook(string what, MethodBase m)
    {
        return new KeyValuePair<string, MethodBase>(what, m);
    }

}
