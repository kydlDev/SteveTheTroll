using System;
using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Hub.Pages;
using SteveTheTroll.Ui;
using SteveTheTroll.Core;

namespace SteveTheTroll.Presentation.Hub.Registration;

/// <summary>
///     What SteveTheTroll declares to the KY hub of KydlCore (F6, MIGRATION_DECISIONS B11 / A6). There is NO menu key,
///     window or input lock in this mod: KydlCore
///     owns them (D-040). Row 1 of the hub shows this mod (SetModTitle), row 2 its tabs. The Settings tab is always there
///     (the player config with the
///     switches); every other tab belongs to a feature and is added by that feature's Start and removed by its Stop (A4:
///     switching a feature off in the config
///     removes its tabs at once, no stale tab stays): Slippers (SlippersFeature), Costume (CostumeFeature), My trolls /
///     Troll work / Trolls (TrollsFeature),
///     Troll Hub (HubsFeature). WHAT a tab shows is described here and in Presentation/Hub/Pages (plain data); HOW it is
///     drawn is MainMenuView and its siblings
///     in the Unity project (SteveTheTroll-Unity/Assets/SteveTheTroll_UI/Runtime, previewed there).
/// </summary>
internal static class HubTabs
{
    internal const string SlippersId = "slippers",
        CostumeId = "costume",
        MyTrollsId = "mytrolls",
        WorkId = "work",
        TrollsId = "trolls",
        SettingsId = "settings",
        HubId = "trollhub";

    /// The mod's title and its Settings tab (Bootstrap, once). Expected outcome: the settings tab is registered.
    internal static bool RegisterModPage(ConfigFile config)
    {
        KyHub.SetModTitle(Plugin.ModGuid, Plugin.ModName);
        KyTab tab = KyHub.AddTab(Plugin.ModGuid, SettingsId, Loc.T("stevethetroll_tab_settings"),
            () => KyHub.ConfigEntries(config), 10);
        ModLog.Verbose("HubTabs: mod title + settings tab " + (tab != null ? "registered" : "FAILED"));
        return tab != null && KyHub.HasTab(Plugin.ModGuid, SettingsId);
    }

    /// Removes the Settings tab (mod unload). Expected outcome: it is gone.
    internal static bool UnregisterModPage()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubTabs.UnregisterModPage: entered (tick {System.Environment.TickCount})");
        KyHub.RemoveTab(Plugin.ModGuid, SettingsId);
        { var returnedAt53 = !KyHub.HasTab(Plugin.ModGuid, SettingsId); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.UnregisterModPage:53", 2d)) ModLog.Every("HubTabs.UnregisterModPage:53", 2d, $"HubTabs.UnregisterModPage: returns {returnedAt53} (line 53)"); return returnedAt53; }
    }

    // User 2026-11-04 (tab gating): Costume appears once the costume set has been active for the first time; Troll Hub once the first hub is
    // built; My trolls / Troll work / Trolls once the first troll is tamed. The marks are kept on the character (Player.m_customData), so
    // they survive a relog. A feature's Start only says the tab is WANTED; Tick() adds it as soon as its gate is open.
    internal const string HubBuiltKey = "stt_hub_built";
    private static bool _wantCostume, _wantTrolls, _wantHub;
    private static float _nextTick;

    internal static bool CostumeGateOpen(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.CostumeGateOpen", 2d)) ModLog.Every("HubTabs.CostumeGateOpen", 2d, $"HubTabs.CostumeGateOpen(p={p})");
        { var returnedAt66 = HubPlacement.Unlocked(p); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.CostumeGateOpen:66", 2d)) ModLog.Every("HubTabs.CostumeGateOpen:66", 2d, $"HubTabs.CostumeGateOpen: returns {returnedAt66} (line 66)"); return returnedAt66; }        // the set bonus has been active once (HubPlacement.Tick marks it)
    }

    internal static bool TrollsGateOpen(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.TrollsGateOpen", 2d)) ModLog.Every("HubTabs.TrollsGateOpen", 2d, $"HubTabs.TrollsGateOpen(p={p})");
        { var returnedAt72 = p != null && p.m_customData != null && p.m_customData.ContainsKey(TrollTamingPatch.FirstTameKey); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.TrollsGateOpen:72", 2d)) ModLog.Every("HubTabs.TrollsGateOpen:72", 2d, $"HubTabs.TrollsGateOpen: returns {returnedAt72} (line 72)"); return returnedAt72; }
    }

    internal static bool HubGateOpen(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.HubGateOpen", 2d)) ModLog.Every("HubTabs.HubGateOpen", 2d, $"HubTabs.HubGateOpen(p={p})");
        { var returnedAt78 = p != null && p.m_customData != null && p.m_customData.ContainsKey(HubBuiltKey); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.HubGateOpen:78", 2d)) ModLog.Every("HubTabs.HubGateOpen:78", 2d, $"HubTabs.HubGateOpen: returns {returnedAt78} (line 78)"); return returnedAt78; }
    }

    /// Plugin.Update (every 2 s): marks the first hub built, then adds the wanted tabs whose gate is open. Expected outcome: true when a tab was added now.
    internal static bool Tick()
    {
        if (UnityEngine.Time.time < _nextTick)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.Tick:86", 2d)) ModLog.Every("HubTabs.Tick:86", 2d, $"HubTabs.Tick: returns false (line 86) (tick {System.Environment.TickCount})"); return false; }
        }

        _nextTick = UnityEngine.Time.time + 2f;
        Player p = Player.m_localPlayer;
        if (p == null || p.m_customData == null)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.Tick:93", 2d)) ModLog.Every("HubTabs.Tick:93", 2d, $"HubTabs.Tick: returns false (line 93) (tick {System.Environment.TickCount})"); return false; }
        }

        if (!HubGateOpen(p) && ModSettings.HubsOn && HubRegistry.Own(p.GetPlayerID()).Count > 0)
        {
            p.m_customData[HubBuiltKey] = "1";
            ModLog.Info($"HubTabs: the first hub is built - the Troll Hub tab opens (tick {System.Environment.TickCount})");
        }

        bool added = false;
        if (_wantCostume && CostumeGateOpen(p) && !KyHub.HasTab(Plugin.ModGuid, CostumeId)) { added |= AddPage(CostumeId, "stevethetroll_tab_costume", ModelKyPages.Costume, 1, 3); }
        if (_wantTrolls && TrollsGateOpen(p) && !KyHub.HasTab(Plugin.ModGuid, TrollsId)) { added |= AddTrollPages(); }
        if (_wantHub && HubGateOpen(p) && !KyHub.HasTab(Plugin.ModGuid, HubId)) { added |= AddHubPage(); }
        { var returnedAt106 = added; if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.Tick:106", 2d)) ModLog.Every("HubTabs.Tick:106", 2d, $"HubTabs.Tick: returns {returnedAt106} (line 106)"); return returnedAt106; }
    }

    /// D-181 - TEST RESET ONLY (stt.reset; fix13: two tests that built a hub opened the Troll Hub gate for the rest of the run, and kydl-spec-port / feature-toggle then saw
    /// 3 tabs instead of a fresh character's 2): the three first-time gates are closed on the character and the gated tabs are taken out of the hub. The features still WANT
    /// their tabs, so Tick adds each again as soon as its gate opens. Expected outcome: how many gated tabs were removed.
    internal static int ResetGatesForTests(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.ResetGatesForTests", 2d)) ModLog.Every("HubTabs.ResetGatesForTests", 2d, $"HubTabs.ResetGatesForTests(p={p})");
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
        { var returnedAt133 = n; if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.ResetGatesForTests:133", 2d)) ModLog.Every("HubTabs.ResetGatesForTests:133", 2d, $"HubTabs.ResetGatesForTests: returns {returnedAt133} (line 133)"); return returnedAt133; }
    }

    /// The Slippers tab (SlippersFeature.Start). Expected outcome: it is registered.
    internal static bool AddSlippers()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddSlippers", 2d)) ModLog.Every("HubTabs.AddSlippers", 2d, $"HubTabs.AddSlippers: entered (tick {System.Environment.TickCount})");
        { var returnedAt140 = AddPage(SlippersId, "stevethetroll_tab_slippers", ModelKyPages.Slippers, 0, 3); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddSlippers:140", 2d)) ModLog.Every("HubTabs.AddSlippers:140", 2d, $"HubTabs.AddSlippers: returns {returnedAt140} (line 140)"); return returnedAt140; }
    }

    /// The Costume tab (CostumeFeature.Start): registered now when the costume set has been active once, else when it first is (Tick). Expected outcome: true (wanted).
    internal static bool AddCostume()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddCostume", 2d)) ModLog.Every("HubTabs.AddCostume", 2d, $"HubTabs.AddCostume: entered (tick {System.Environment.TickCount})");
        _wantCostume = true;
        Player p = Player.m_localPlayer;
        { var returnedAt149 = !CostumeGateOpen(p) || AddPage(CostumeId, "stevethetroll_tab_costume", ModelKyPages.Costume, 1, 3); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddCostume:149", 2d)) ModLog.Every("HubTabs.AddCostume:149", 2d, $"HubTabs.AddCostume: returns {returnedAt149} (line 149)"); return returnedAt149; }
    }

    /// My trolls / Troll work / Trolls (TrollsFeature.Start; T-098: described, not built - KydlCore draws these): registered once a troll has been tamed. Expected outcome: true (wanted).
    internal static bool AddTrolls()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddTrolls", 2d)) ModLog.Every("HubTabs.AddTrolls", 2d, $"HubTabs.AddTrolls: entered (tick {System.Environment.TickCount})");
        _wantTrolls = true;
        Player p = Player.m_localPlayer;
        { var returnedAt158 = !TrollsGateOpen(p) || AddTrollPages(); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddTrolls:158", 2d)) ModLog.Every("HubTabs.AddTrolls:158", 2d, $"HubTabs.AddTrolls: returns {returnedAt158} (line 158)"); return returnedAt158; }
    }

    private static bool AddTrollPages()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddTrollPages", 2d)) ModLog.Every("HubTabs.AddTrollPages", 2d, $"HubTabs.AddTrollPages: entered (tick {System.Environment.TickCount})");
        bool mine = AddPage(MyTrollsId, "stevethetroll_tab_mytrolls", TrollListKyPages.MyTrolls, 2, 2);
        bool work = AddPage(WorkId, "stevethetroll_tab_troll", TrollListKyPages.Work, 3, 2);
        bool all = AddPage(TrollsId, "stevethetroll_tab_trolls", TrollsKyPage.Build, 4, 2);
        { var returnedAt167 = mine && work && all; if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddTrollPages:167", 2d)) ModLog.Every("HubTabs.AddTrollPages:167", 2d, $"HubTabs.AddTrollPages: returns {returnedAt167} (line 167)"); return returnedAt167; }
    }

    /// The Troll Hub tab (HubsFeature.Start): registered once the first hub is built. Expected outcome: true (wanted).
    internal static bool AddHub()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddHub", 2d)) ModLog.Every("HubTabs.AddHub", 2d, $"HubTabs.AddHub: entered (tick {System.Environment.TickCount})");
        _wantHub = true;
        Player p = Player.m_localPlayer;
        { var returnedAt176 = !HubGateOpen(p) || AddHubPage(); if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.AddHub:176", 2d)) ModLog.Every("HubTabs.AddHub:176", 2d, $"HubTabs.AddHub: returns {returnedAt176} (line 176)"); return returnedAt176; }
    }

    private static bool AddHubPage()
    {
        HubTab.Tab = KyHub.AddPage(Plugin.ModGuid, HubId, Loc.T("stevethetroll_hub_tab"), HubTab.Build, 5);
        ModLog.Verbose("HubTabs: tab " + HubId + " " + (HubTab.Tab != null ? "added" : "FAILED"));
        return HubTab.Tab != null;
    }

    /// Removes the given tabs (a feature's Stop). Expected outcome: none of them is registered any more.
    internal static bool Remove(params string[] ids)
    {
        int left = 0;
        foreach (string id in ids)
        {
            if (id == CostumeId) { _wantCostume = false; }
            if (id == TrollsId) { _wantTrolls = false; }
            if (id == HubId) { _wantHub = false; }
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
        { var returnedAt209 = left == 0; if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.Remove:209", 2d)) ModLog.Every("HubTabs.Remove:209", 2d, $"HubTabs.Remove: returns {returnedAt209} (line 209)"); return returnedAt209; }
    }

    private static bool AddPage(string id, string titleKey, Func<KyPage> build, int order, int refreshSeconds)
    {
        KyTab tab = KyHub.AddPage(Plugin.ModGuid, id, Loc.T(titleKey), build, order, refreshSeconds);
        ModLog.Verbose("HubTabs: tab " + id + " " + (tab != null ? "added" : "FAILED"));
        return tab != null;
    }

    /// The views' studio light from the Tunables (F7), read when a page is built.
    internal static ViewerSettings Viewer()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubTabs.Viewer: entered (tick {System.Environment.TickCount})");
        var v = new ViewerSettings
        {
            KeyLight = ModSettings.ViewerKeyLight.Value,
            FillLight = ModSettings.ViewerFillLight.Value,
            Ambient = ModSettings.ViewerAmbient.Value
        };
        { var returnedAt229 = v; if (RuleLog.IsOn() && ModLog.IsDue("HubTabs.Viewer:229", 2d)) ModLog.Every("HubTabs.Viewer:229", 2d, $"HubTabs.Viewer: returns {returnedAt229} (line 229)"); return returnedAt229; }
    }
}
