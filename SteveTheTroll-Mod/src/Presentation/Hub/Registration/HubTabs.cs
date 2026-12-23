// HubTabs.cs - What SteveTheTroll declares to the KY hub of KydlCore (F6, MIGRATION_DECISIONS B11 / ...

using System;
using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using KydlCore.Ui;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Hub.Pages;
using UnityEngine;

namespace SteveTheTroll.Presentation.Hub.Registration;

/// <summary>
///     What SteveTheTroll declares to the KY hub of KydlCore (F6, MIGRATION_DECISIONS B11 / A6). There is NO menu key,
///     window or input lock in this mod: KydlCore owns them (D-040). Row 1 of the hub shows this mod (SetModTitle), row
///     2 its tabs. The Settings tab is always there (the player config with the switches); every other tab belongs to a
///     feature and is added by that feature's Start and removed by its Stop (A4: switching a feature off in the config
///     removes its tabs at once, no stale tab stays): Slippers (SlippersFeature), Costume (CostumeFeature), My trolls /
///     Troll work / Trolls (TrollsFeature), Troll Hub (HubsFeature). WHAT a tab shows is described here and in
///     Presentation/Hub/Pages (plain data); KydlCore draws it.
/// </summary>
internal static class HubTabs
{
    private const int HubTabOrder = 5;
    private const int CostumeTabWidth = 3;
    private const float CheckSeconds = 2f;

    internal const string SlippersId = "slippers",
        CostumeId = "costume",
        MyTrollsId = "mytrolls",
        WorkId = "work",
        TrollsId = "trolls",
        SettingsId = "settings",
        HubId = "trollhub";

    // User 2026-11-04 (tab gating): Costume appears once the costume set has been active for the first time; Troll Hub
    // once the first hub is built; My trolls / Troll work / Trolls once the first troll is tamed. The marks are kept on
    // the character (Player.m_customData), so they survive a relog. A feature's Start only says the tab is WANTED;
    // Tick() adds it as soon as its gate is open.
    internal const string HubBuiltKey = "stt_hub_built";
    private static bool _wantCostume;
    private static bool _wantTrolls;
    private static bool _wantHub;
    private static float _nextTick;

    /// The mod's title and its Settings tab (Bootstrap, once). Expected outcome: the settings tab is registered.
    internal static bool RegisterModPage(ConfigFile config)
    {
        KyHub.SetModTitle(Plugin.ModGuid, Plugin.ModName);
        KyConfigText.RegisterTabs("Settings"); // the tab title is translatable through English.json (1.3.0)
        KyTab tab = KyHub.AddTab(Plugin.ModGuid, SettingsId, Loc.T("stevethetroll_tab_settings"),
            () => KyHub.ConfigEntries(config), 10);
        ModLog.Verbose("HubTabs: mod title + settings tab " + (tab != null ? "registered" : "FAILED"));
        return tab != null && KyHub.HasTab(Plugin.ModGuid, SettingsId);
    }

    /// Removes the Settings tab (mod unload). Expected outcome: it is gone.
    internal static bool UnregisterModPage()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubTabs.UnregisterModPage: entered (tick {Environment.TickCount})");
        }

        KyHub.RemoveTab(Plugin.ModGuid, SettingsId);
        bool unregisterModPage = !KyHub.HasTab(Plugin.ModGuid, SettingsId);
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.UnregisterModPage:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.UnregisterModPage:71", RuleLog.StatusSeconds,
                $"HubTabs.UnregisterModPage: returns {unregisterModPage}");
        }

        return unregisterModPage;
    }

    internal static bool CostumeGateOpen(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.CostumeGateOpen", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.CostumeGateOpen", RuleLog.StatusSeconds, $"HubTabs.CostumeGateOpen(p={p})");
        }

        // the set bonus has been active once (HubPlacement.Tick marks it)
        bool unlocked = HubPlacement.Unlocked(p);
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.CostumeGateOpen:90", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.CostumeGateOpen:90", RuleLog.StatusSeconds,
                $"HubTabs.CostumeGateOpen: returns {unlocked}");
        }

        return unlocked;
    }

    internal static bool TrollsGateOpen(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.TrollsGateOpen", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.TrollsGateOpen", RuleLog.StatusSeconds, $"HubTabs.TrollsGateOpen(p={p})");
        }

        bool trollsGateOpen = p != null && p.m_customData != null &&
                              p.m_customData.ContainsKey(TrollTamingPatch.FirstTameKey);
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.TrollsGateOpen:110", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.TrollsGateOpen:110", RuleLog.StatusSeconds,
                $"HubTabs.TrollsGateOpen: returns {trollsGateOpen}");
        }

        return trollsGateOpen;
    }

    internal static bool HubGateOpen(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.HubGateOpen", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.HubGateOpen", RuleLog.StatusSeconds, $"HubTabs.HubGateOpen(p={p})");
        }

        bool hubGateOpen = p != null && p.m_customData != null && p.m_customData.ContainsKey(HubBuiltKey);
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.HubGateOpen:128", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.HubGateOpen:128", RuleLog.StatusSeconds, $"HubTabs.HubGateOpen: returns {hubGateOpen}");
        }

        return hubGateOpen;
    }

    /// Plugin.Update (every 2 s): marks the first hub built, then adds the wanted tabs whose gate is open. Expected
    /// outcome: true when a tab was added now.
    internal static bool Tick()
    {
        bool added = false;
        if (Time.time >= _nextTick)
        {
            _nextTick = Time.time + CheckSeconds;
            Player p = Player.m_localPlayer;
            if (p != null && p.m_customData != null)
            {
                added = OpenTabs(p);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.Tick:152", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.Tick:152", RuleLog.StatusSeconds,
                $"HubTabs.Tick: returns {added} (tick {Environment.TickCount})");
        }

        return added;
    }

    // Opens the tabs whose gate is open. Expected outcome: true when a tab was added.
    private static bool OpenTabs(Player p)
    {
        if (!HubGateOpen(p) && ModSettings.HubsOn && HubRegistry.Own(p.GetPlayerID()).Count > 0)
        {
            p.m_customData[HubBuiltKey] = "1";
            ModLog.Info($"HubTabs: the first hub is built - the Troll Hub tab opens (tick {Environment.TickCount})");
        }

        bool added = false;
        if (_wantCostume && CostumeGateOpen(p) && !KyHub.HasTab(Plugin.ModGuid, CostumeId))
        {
            added |= AddPage(CostumeId, "stevethetroll_tab_costume", ModelKyPages.Costume, 1, CostumeTabWidth);
        }

        if (_wantTrolls && TrollsGateOpen(p) && !KyHub.HasTab(Plugin.ModGuid, TrollsId))
        {
            added |= AddTrollPages();
        }

        if (_wantHub && HubGateOpen(p) && !KyHub.HasTab(Plugin.ModGuid, HubId))
        {
            added |= AddHubPage();
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.OpenTabs:185", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.OpenTabs:185", RuleLog.StatusSeconds, $"HubTabs.OpenTabs: returns {added} - inputs (p={p})");
        }

        return added;
    }

    /// D-181 - TEST RESET ONLY (stt.reset; fix13: two tests that built a hub opened the Troll Hub gate for the rest of
    /// the run, and kydl-spec-port / feature-toggle then saw 3 tabs instead of a fresh character's 2): the three
    /// first-time gates are closed on the character and the gated tabs are taken out of the hub. The features still
    /// WANT their tabs, so Tick adds each again as soon as its gate opens. Expected outcome: how many gated tabs were
    /// removed.
    internal static int ResetGatesForTests(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.ResetGatesForTests", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.ResetGatesForTests", RuleLog.StatusSeconds, $"HubTabs.ResetGatesForTests(p={p})");
        }

        if (p != null && p.m_customData != null)
        {
            p.m_customData.Remove(HubBuiltKey);
            p.m_customData.Remove(HubPlacement.UnlockKey);
            p.m_customData.Remove(TrollTamingPatch.FirstTameKey);
        }

        int n = 0;
        foreach (string id in new[] { CostumeId, MyTrollsId, WorkId, TrollsId, HubId })
        {
            if (KyHub.HasTab(Plugin.ModGuid, id))
            {
                KyHub.RemoveTab(Plugin.ModGuid, id);
                n++;
            }
        }

        HubTab.Tab = null;
        int resetGatesForTests = n;
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.ResetGatesForTests:226", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.ResetGatesForTests:226", RuleLog.StatusSeconds,
                $"HubTabs.ResetGatesForTests: returns {resetGatesForTests}");
        }

        return resetGatesForTests;
    }

    /// The Slippers tab (SlippersFeature.Start). Expected outcome: it is registered.
    internal static bool AddSlippers()
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddSlippers", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddSlippers", RuleLog.StatusSeconds, $"HubTabs.AddSlippers: entered (tick {Environment.TickCount})");
        }

        bool addPage = AddPage(SlippersId, "stevethetroll_tab_slippers", ModelKyPages.Slippers, 0, 3);
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddSlippers:245", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddSlippers:245", RuleLog.StatusSeconds, $"HubTabs.AddSlippers: returns {addPage}");
        }

        return addPage;
    }

    /// The Costume tab (CostumeFeature.Start): registered now when the costume set has been active once, else when it
    /// first is (Tick). Expected outcome: true (wanted).
    internal static bool AddCostume()
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddCostume", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddCostume", RuleLog.StatusSeconds, $"HubTabs.AddCostume: entered (tick {Environment.TickCount})");
        }

        _wantCostume = true;
        Player p = Player.m_localPlayer;
        bool addCostume = !CostumeGateOpen(p) ||
                          AddPage(CostumeId, "stevethetroll_tab_costume", ModelKyPages.Costume, 1, 3);
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddCostume:268", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddCostume:268", RuleLog.StatusSeconds, $"HubTabs.AddCostume: returns {addCostume}");
        }

        return addCostume;
    }

    /// My trolls / Troll work / Trolls (TrollsFeature.Start; T-098: described, not built - KydlCore draws these):
    /// registered once a troll has been tamed. Expected outcome: true (wanted).
    internal static bool AddTrolls()
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddTrolls", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddTrolls", RuleLog.StatusSeconds, $"HubTabs.AddTrolls: entered (tick {Environment.TickCount})");
        }

        _wantTrolls = true;
        Player p = Player.m_localPlayer;
        bool addTrolls = !TrollsGateOpen(p) || AddTrollPages();
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddTrolls:290", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddTrolls:290", RuleLog.StatusSeconds, $"HubTabs.AddTrolls: returns {addTrolls}");
        }

        return addTrolls;
    }

    private static bool AddTrollPages()
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddTrollPages", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddTrollPages", RuleLog.StatusSeconds, $"HubTabs.AddTrollPages: entered (tick {Environment.TickCount})");
        }

        bool mine = AddPage(MyTrollsId, "stevethetroll_tab_mytrolls", TrollListKyPages.MyTrolls, 2, 2);
        bool work = AddPage(WorkId, "stevethetroll_tab_troll", TrollListKyPages.Work, 3, 2);
        bool all = AddPage(TrollsId, "stevethetroll_tab_trolls", TrollsKyPage.Build, 4, 2);
        bool addTrollPages = mine && work && all;
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddTrollPages:312", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddTrollPages:312", RuleLog.StatusSeconds,
                $"HubTabs.AddTrollPages: returns {addTrollPages}");
        }

        return addTrollPages;
    }

    /// The Troll Hub tab (HubsFeature.Start): registered once the first hub is built. Expected outcome: true (wanted).
    internal static bool AddHub()
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddHub", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddHub", RuleLog.StatusSeconds, $"HubTabs.AddHub: entered (tick {Environment.TickCount})");
        }

        _wantHub = true;
        Player p = Player.m_localPlayer;
        bool addHub = !HubGateOpen(p) || AddHubPage();
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.AddHub:333", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.AddHub:333", RuleLog.StatusSeconds, $"HubTabs.AddHub: returns {addHub}");
        }

        return addHub;
    }

    private static bool AddHubPage()
    {
        HubTab.Tab = KyHub.AddPage(Plugin.ModGuid, HubId, Loc.T("stevethetroll_hub_tab"), HubTab.Build, HubTabOrder);
        ModLog.Verbose("HubTabs: tab " + HubId + " " + (HubTab.Tab != null ? "added" : "FAILED"));
        return HubTab.Tab != null;
    }

    /// Removes the given tabs (a feature's Stop). Expected outcome: none of them is registered any more.
    internal static bool Remove(params string[] ids)
    {
        int left = 0;
        foreach (string id in ids)
        {
            if (id == CostumeId)
            {
                _wantCostume = false;
            }

            if (id == TrollsId)
            {
                _wantTrolls = false;
            }

            if (id == HubId)
            {
                _wantHub = false;
            }

            KyHub.RemoveTab(Plugin.ModGuid, id);
            if (id == HubId)
            {
                HubTab.Tab = null;
            }

            if (KyHub.HasTab(Plugin.ModGuid, id))
            {
                left++;
            }
        }

        ModLog.Verbose("HubTabs: removed " + string.Join(", ", ids) +
                       (left > 0 ? " - " + left + " STILL registered" : ""));
        bool remove = left == 0;
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.Remove:386", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.Remove:386", RuleLog.StatusSeconds, $"HubTabs.Remove: returns {remove}");
        }

        return remove;
    }

    private static bool AddPage(string id, string titleKey, Func<KyPage> build, int order, int refreshSeconds)
    {
        KyTab tab = KyHub.AddPage(Plugin.ModGuid, id, Loc.T(titleKey), build, order, refreshSeconds);
        ModLog.Verbose("HubTabs: tab " + id + " " + (tab != null ? "added" : "FAILED"));
        return tab != null;
    }

    /// The views' studio light from the Tunables (F7), read when a page is built.
    internal static KyViewerSettings Viewer()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubTabs.Viewer: entered (tick {Environment.TickCount})");
        }

        var v = new KyViewerSettings
        {
            KeyLight = ModSettings.ViewerKeyLight.Value,
            FillLight = ModSettings.ViewerFillLight.Value,
            Ambient = ModSettings.ViewerAmbient.Value
        };
        KyViewerSettings viewer = v;
        if (RuleLog.IsOn() && RuleLog.Due("HubTabs.Viewer:418", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubTabs.Viewer:418", RuleLog.StatusSeconds, $"HubTabs.Viewer: returns {viewer}");
        }

        return viewer;
    }
}
