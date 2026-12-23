// ModelKyPages.cs - T-098: the Slippers and Costume tabs as described pages: the 3D view is the one hosted ...

using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using KydlCore.Ui;
using SteveTheTroll.Core;
using SteveTheTroll.Presentation.Hub.Registration;
using SteveTheTroll.Presentation.Hub.ViewModels;
using SteveTheTroll.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace SteveTheTroll.Presentation.Hub.Pages;

/// <summary>
///     T-098: the Slippers and Costume tabs as described pages: the 3D view is the one hosted element (KydlCore adds it
///     and sets the text size), everything else is rows. The State is the shown text, so the view is built again (and
///     loses its rotation) only when a shown value changed, e.g. after a settings change.
/// </summary>
internal static class ModelKyPages
{
    internal const string SlippersModel = "slippers";
    internal const string CostumeModel = "costume";

    // The 3D view of KydlCore with one model. The costume has its own slot (its lights and camera stay apart from the
    // slippers') and stands upright.
    private static VisualElement View(Func<string, GameObject> makeModel, string model, string title,
        KyViewerSettings settings)
    {
        bool costume = model == CostumeModel;
        var view = new KyViewer(makeModel, new KyViewerOptions
        {
            Settings = settings,
            Hint = Loc.T("stevethetroll_viewer_hint"),
            ResetText = Loc.T("stevethetroll_viewer_reset"),
            Unavailable = Loc.T("stevethetroll_viewer_unavailable"),
            Slot = costume ? 1 : 0,
            Upright = costume
        });
        bool shown = view.Show(model, title);
        ModLog.Verbose($"ModelKyPages.View: '{title}' ({model}), model shown={shown}");
        return view.Root;
    }

    private static void Details(KyPage page, IList<DetailGroup> groups, string q1, string qMax, StringBuilder state)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ModelKyPages.Details", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModelKyPages.Details", RuleLog.StatusSeconds,
                $"ModelKyPages.Details(page={page}, groups={groups}, q1={q1}, qMax={qMax}, state={state})");
        }

        if (groups != null)
        {
            foreach (DetailGroup g in groups)
            {
                AddGroup(page, g, q1, qMax, state);
            }
        }
    }

    // One group: its section, the column header when a row has a maximum, and the rows.
    private static void AddGroup(KyPage page, DetailGroup g, string q1, string qMax, StringBuilder state)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ModelKyPages.AddGroup", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModelKyPages.AddGroup", RuleLog.StatusSeconds,
                $"ModelKyPages.AddGroup(page={page}, g={g}, q1={q1}, qMax={qMax})");
        }

        KySection s = page.Section(g.Title);
        state.Append(g.Title).Append('|');
        bool hasMax = false;
        foreach (DetailRow r in g.Rows)
        {
            hasMax |= r.HasMax;
        }

        if (hasMax)
        {
            s.Columns(q1, qMax);
        }

        foreach (DetailRow r in g.Rows)
        {
            s.Value(r.Label, r.Value, hasMax && r.HasMax ? r.MaxValue : "");
            state.Append(r.Label).Append('=').Append(r.Value).Append('/').Append(r.MaxValue).Append('|');
        }
    }

    /// <summary>
    ///     Expected outcome: the 3D view, the name, the description and the detail blocks; a note when the item data is
    ///     not available.
    /// </summary>
    internal static KyPage Slippers()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModelKyPages.Slippers: entered (tick {Environment.TickCount})");
        }

        Func<string, string> text = k => Loc.T(k);
        KyViewerSettings viewer = HubTabs.Viewer();
        SlipperData d = SlipperMenuData.Read();
        var page = new KyPage();
        var state = new StringBuilder("slippers|");
        KySection top = page.Section("");
        top.Hosted(() => View(d != null ? SlipperMenuData.MakeModel : (Func<string, GameObject>)null, SlippersModel, d != null ? d.Name : "", viewer));
        if (d == null)
        {
            top.Note(text("stevethetroll_details_unavailable"));
            page.State = "none";
            KyPage slippersResult = page;
            if (RuleLog.IsOn() && RuleLog.Due("ModelKyPages.Slippers:98", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ModelKyPages.Slippers:98", RuleLog.StatusSeconds,
                    $"ModelKyPages.Slippers: returns {slippersResult}");
            }

            return slippersResult;
        }

        KySection head = page.Section(d.Name);
        head.Note(d.Description);
        state.Append(d.Name).Append('|').Append(d.Description).Append('|');
        Details(page, SlipperDetailsBuilder.Build(d, text), text("stevethetroll_details_q1"),
            text("stevethetroll_details_qmax") + " " + d.MaxQuality, state);
        page.State = state.ToString();
        KyPage pageResult = page;
        if (RuleLog.IsOn() && RuleLog.Due("ModelKyPages.Slippers:116", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModelKyPages.Slippers:116", RuleLog.StatusSeconds,
                $"ModelKyPages.Slippers: returns {pageResult}");
        }

        return pageResult;
    }

    /// <summary>
    ///     Expected outcome: the 3D view of the mascot, the set name and description and the detail blocks; a note when
    ///     the costume data is not available.
    /// </summary>
    internal static KyPage Costume()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModelKyPages.Costume: entered (tick {Environment.TickCount})");
        }

        Func<string, string> text = k => Loc.T(k);
        KyViewerSettings viewer = HubTabs.Viewer();
        CostumeData d = CostumeMenuData.Read();
        var page = new KyPage();
        if (d == null)
        {
            // in a world but the set is not crafted yet (D-088): say that, not "load a world first"
            bool inWorld = Player.m_localPlayer != null && ObjectDB.instance != null;
            page.Section("").Note(text(inWorld ? "stevethetroll_costume_locked" : "stevethetroll_details_unavailable"));
            page.State = inWorld ? "locked" : "none";
            KyPage costumeResult = page;
            if (RuleLog.IsOn() && RuleLog.Due("ModelKyPages.Costume:149", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ModelKyPages.Costume:149", RuleLog.StatusSeconds,
                    $"ModelKyPages.Costume: returns {costumeResult}");
            }

            return costumeResult;
        }

        var state = new StringBuilder("costume|");
        page.Section("").Hosted(() => View(CostumeMenuData.MakeModel, CostumeModel, d.SetName, viewer));
        page.Section(d.SetName).Note(d.SetDescription);
        state.Append(d.SetName).Append('|').Append(d.SetDescription).Append('|');
        Details(page, CostumeDetailsBuilder.Build(d, text), text("stevethetroll_details_q1"),
            text("stevethetroll_details_qmax") + " 4", state);
        page.State = state.ToString();
        KyPage pageResult = page;
        if (RuleLog.IsOn() && RuleLog.Due("ModelKyPages.Costume:171", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ModelKyPages.Costume:171", RuleLog.StatusSeconds,
                $"ModelKyPages.Costume: returns {pageResult}");
        }

        return pageResult;
    }
}
