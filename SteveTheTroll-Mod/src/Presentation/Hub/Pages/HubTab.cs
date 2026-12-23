// HubTab.cs - D-135 (user: "players will have a list of hubs and which trolls go to each hub", "a ...

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Presentation.Hub.Pages;

/// <summary>
///     D-135 (user: "players will have a list of hubs and which trolls go to each hub", "a pen symbol that opens the
///     whole name / colour / emoji interface"): the Troll Hub tab of the F6 hub. Per hub: its name (as the sign shows
///     it), the distance, a pen button (the sign editor works from anywhere, the hub does not have to be loaded) and
///     the trolls that go there. Below: each troll's hub (Nearest hub or a chosen one).
/// </summary>
internal static class HubTab
{
    internal static KyTab Tab { get; set; }

    /// <summary>
    ///     T-098: the hub list as a described page (hub name | distance | pen, the trolls of each hub, the troll -> hub
    ///     assignment). Expected outcome: notes when there is no player / hubs are off / none built yet.
    /// </summary>
    internal static KyPage Build()
    {
        var page = new KyPage();
        KySection head = page.Section(Loc.T("stevethetroll_hub_tab_heading"));
        head.Note(Loc.T("stevethetroll_hub_tab_note"));
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            page.State = "noplayer";
        }
        else if (!ModSettings.HubsOn)
        {
            head.Note(Loc.T("stevethetroll_hub_tab_hubs_off"));
            page.State = "off";
        }
        else
        {
            Fill(page, head, p);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.Build:54", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.Build:54", RuleLog.StatusSeconds, $"HubTab.Build: returns {page} - state {page.State}");
        }

        return page;
    }

    // The hub count, and either the "no hubs" note or the hubs with their trolls and the assignment choices.
    private static void Fill(KyPage page, KySection head, Player p)
    {
        List<HubInfo> hubs = HubRegistry.Own(p.GetPlayerID());
        head.Note(Loc.T("stevethetroll_hub_tab_count", hubs.Count.ToString(), HubRules.MaxHubs.ToString()));
        if (hubs.Count == 0)
        {
            head.Note(Loc.T(HubPlacement.Unlocked(p) ? "stevethetroll_hub_tab_none" : "stevethetroll_hub_tab_locked"));
            page.State = "none|" + HubPlacement.Unlocked(p);
        }
        else
        {
            ListHubs(page, p, hubs);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.Fill:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.Fill:0", RuleLog.StatusSeconds, $"HubTab.Fill: done - {hubs.Count} hub(s) - inputs (p={p})");
        }
    }

    // One section row per hub (with the names of its trolls) and one assignment choice per living troll.
    private static void ListHubs(KyPage page, Player p, List<HubInfo> hubs)
    {
        var state = new StringBuilder("hubs|");
        List<TrollInfo> trolls = TrollRegistry.Trolls();
        Dictionary<int, List<string>> byHub = TrollsByHub(trolls, p);
        KySection hubSection = page.Section("");
        foreach (HubInfo h in hubs)
        {
            AddHub(hubSection, h, p, byHub, state);
        }

        KySection assign = page.Section(Loc.T("stevethetroll_hub_tab_assign"));
        var options = new List<KyChoice> { new("0", Loc.T("stevethetroll_hub_tab_auto")) };
        foreach (HubInfo h in hubs)
        {
            options.Add(new KyChoice(h.Number.ToString(), HubRegistry.NameOf(h.Zdo, h.Number)));
        }

        foreach (TrollInfo t in trolls)
        {
            if (t.DiedTicks <= 0)
            {
                TrollInfo troll = t;
                string current = Assigned(t).ToString();
                assign.Choice(t.Shown(k => Loc.T(k)), options, current, o => Assign(troll, int.Parse(o)));
                state.Append(t.Id).Append('=').Append(current).Append('|');
            }
        }

        foreach (KyChoice o in options)
        {
            state.Append(o.Text).Append(',');
        }

        page.State = state.ToString();
        ModLog.Verbose("HubTab: page built, " + hubs.Count + " hub(s), " + trolls.Count + " troll(s)");
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.ListHubs:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.ListHubs:0", RuleLog.StatusSeconds, $"HubTab.ListHubs: done - {hubs.Count} hub(s) - inputs (p={p})");
        }
    }

    // The names of the living trolls, by the number of the hub they belong to.
    private static Dictionary<int, List<string>> TrollsByHub(List<TrollInfo> trolls, Player p)
    {
        var byHub = new Dictionary<int, List<string>>();
        foreach (TrollInfo t in trolls)
        {
            HubInfo h = t.DiedTicks > 0
                ? null
                : HubRegistry.For(p.GetPlayerID(), new Vector3(t.X, t.Y, t.Z), Assigned(t));
            if (h != null)
            {
                List<string> l;
                if (!byHub.TryGetValue(h.Number, out l))
                {
                    byHub[h.Number] = l = new List<string>();
                }

                l.Add(t.Shown(k => Loc.T(k)));
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.TrollsByHub:145", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.TrollsByHub:145", RuleLog.StatusSeconds,
                $"HubTab.TrollsByHub: returns {byHub.Count} hub(s) - inputs (p={p})");
        }

        return byHub;
    }

    // The table row of a hub and the note with its trolls; both go into the page state.
    private static void AddHub(KySection hubSection, HubInfo hub, Player p, Dictionary<int, List<string>> byHub,
        StringBuilder state)
    {
        string styled = Styled(hub);
        var rows = new List<IList<KyCell>>
        {
            new List<KyCell>
            {
                KyCell.Rich(styled),
                KyCell.Label(Loc.T("stevethetroll_hub_tab_where",
                    HubGeometry.FromEdge(hub.Pos, p.transform.position).ToString("0", CultureInfo.InvariantCulture))),
                KyCell.Button("\u270E", () => HubSignMenu.Open(hub))
            }
        };
        hubSection.Table(new string[0], rows.ConvertAll(r => new List<KyCell>(r).ToArray()));
        List<string> names;
        string trollText = Loc.T("stevethetroll_hub_tab_trolls") + ": " + (byHub.TryGetValue(hub.Number, out names)
            ? string.Join(", ", names.ToArray())
            : Loc.T("stevethetroll_hub_tab_no_trolls"));
        hubSection.Note(trollText);
        state.Append(hub.Number).Append(':').Append(styled).Append(':').Append(trollText).Append('|');
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.AddHub:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.AddHub:0", RuleLog.StatusSeconds,
                $"HubTab.AddHub: done - hub {hub.Number}, trolls '{trollText}' - inputs (p={p})");
        }
    }

    private static string Styled(HubInfo h)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.Styled", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.Styled", RuleLog.StatusSeconds, $"HubTab.Styled(h={h})");
        }

        var style = SignStyle.Parse(h.Zdo != null ? h.Zdo.GetString(HubRegistry.StyleKey) : "");
        string renderForUi = style.RenderForUi(h.Name);
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.Styled:191", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.Styled:191", RuleLog.StatusSeconds, $"HubTab.Styled: returns {renderForUi}");
        }

        return renderForUi;
    }

    private static ZDO ZdoOf(TrollInfo t)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.ZdoOf", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.ZdoOf", RuleLog.StatusSeconds, $"HubTab.ZdoOf(t={t})");
        }

        string[] parts = (t.Id ?? "").Split(':');
        long user;
        uint id;
        if (parts.Length != 2 || !long.TryParse(parts[0], out user) || !uint.TryParse(parts[1], out id) ||
            ZDOMan.instance == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubTab.ZdoOf:214", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubTab.ZdoOf:214", RuleLog.StatusSeconds, $"HubTab.ZdoOf: returns null - inputs (t={t})");
            }

            return null;
        }

        ZDO zDO = ZDOMan.instance.GetZDO(new ZDOID(user, id));
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.ZdoOf:225", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.ZdoOf:225", RuleLog.StatusSeconds, $"HubTab.ZdoOf: returns {zDO}");
        }

        return zDO;
    }

    private static int Assigned(TrollInfo t)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.Assigned", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.Assigned", RuleLog.StatusSeconds, $"HubTab.Assigned(t={t})");
        }

        ZDO z = ZdoOf(t);
        int assigned = z != null ? z.GetInt(HubRegistry.AssignKey) : 0;
        if (RuleLog.IsOn() && ModLog.IsDue("HubTab.Assigned:244", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubTab.Assigned:244", RuleLog.StatusSeconds, $"HubTab.Assigned: returns {assigned}");
        }

        return assigned;
    }

    private static void Assign(TrollInfo t, int number)
    {
        ZDO z = ZdoOf(t);
        if (z == null)
        {
            ModLog.Warn("HubTab: troll " + t.Id + " is not known to the world - cannot assign");
            return;
        }

        ZNetView nv = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(z) : null;
        if (nv != null)
        {
            nv.ClaimOwnership();
        }
        else
        {
            z.SetOwner(ZDOMan.GetSessionID());
        }

        z.Set(HubRegistry.AssignKey, number);
        ModLog.Info("HubTab: " + t.Shown(null) + " now uses " + (number == 0 ? "the nearest hub" : "HUB " + number));
        if (Tab != null)
        {
            Tab.Refresh();
        }
    }
}
