using System;
using System.Collections.Generic;
using KydlCore.Ui;
using UnityEngine.UIElements;

namespace SteveTheTroll.Ui;

/// <summary>What the menu shows (see MainMenuView.Build): every member is optional (null / 0 = none).</summary>
internal sealed class MenuContent
{
    internal SlipperData Slippers { get; set; }
    internal Func<IModelScene> MakeScene { get; set; }
    internal ViewerSettings Viewer { get; set; }
    internal IList<TrollInfo> Trolls { get; set; }
    internal Action<string, string> FocusChosen { get; set; }
    internal Action<string> GoFarm { get; set; }
    internal int StartTab { get; set; }
    internal long NowTicks { get; set; }
    internal CostumeData Costume { get; set; }
    internal Func<IModelScene> MakeCostumeScene { get; set; }
    internal TrollActions Actions { get; set; }
}

/// <summary>
///     WHAT the mod's menu shows (UI Toolkit, shared KydlCore.Ui look; D-039 / D-043): tab 1 Slippers = a 3D view of
///     the slippers + their details, Costume (D-080) = the mascot set, its pieces and the club, My trolls (D-119) =
///     follow / kill / distance per troll, Troll work = every tamed troll, what it does and its focus, tab 3 Trolls =
///     one troll's stats and position. Compiled into the mod AND shown by the Unity preview
///     (Assets/SteveTheTroll_UI/Preview/MenuPreview.cs). Keep game types OUT of this folder; the game side is
///     src/Ui/MainMenu.cs.
/// </summary>
internal static class MainMenuView
{
    internal const string SlippersModel = "slippers";
    internal const string CostumeModel = "costume";

    private const float
        NameWidth = 140f, StatusWidth = 150f, FocusWidth = 160f, GoWidth = 110f; // px at the 1080p reference

    /// `slippers` = the item's data, `makeScene` = the 3D scene (null = name only), `trolls` = the player's tamed
    /// trolls (D-043, live or last seen), `focusChosen(id, value)` = a troll's new focus; `startTab` 0 Slippers, 1
    /// Troll work, 2 Trolls (the preview can start on any).
    internal static VisualElement Build(Func<string, string> text, Action onClose, MenuContent content)
    {
        SlipperData slippers = content.Slippers;
        Func<IModelScene> makeScene = content.MakeScene;
        ViewerSettings viewer = content.Viewer;
        IList<TrollInfo> trolls = content.Trolls;
        Action<string, string> focusChosen = content.FocusChosen;
        Action<string> goFarm = content.GoFarm;
        int startTab = content.StartTab;
        long nowTicks = content.NowTicks;
        CostumeData costume = content.Costume;
        Func<IModelScene> makeCostumeScene = content.MakeCostumeScene;
        TrollActions actions = content.Actions;
        VisualElement w = UiKit.Window(text("stevethetroll_menu_title"), text("stevethetroll_menu_footer"), onClose,
            out UiScroll body);
        // D-046: the two troll tabs only exist while the player has at least one living tamed troll (near or far)
        bool anyTroll = false;
        if (trolls != null)
        {
            foreach (TrollInfo t in trolls)
            {
                if (t.DiedTicks <= 0)
                {
                    anyTroll = true;
                }
            }
        }

        // D-080: tab 2 Costume (the set, its pieces and the club) whenever the costume items exist
        var tabList = new List<VisualElement> { SlippersTab(text, slippers, makeScene, viewer) };
        var nameList = new List<string> { text("stevethetroll_tab_slippers") };
        if (costume != null)
        {
            tabList.Add(CostumeTab(text, costume, makeCostumeScene, viewer));
            nameList.Add(text("stevethetroll_tab_costume"));
        }

        if (anyTroll)
        {
            tabList.Add(MyTrollsTab.Build(text, trolls, actions));
            nameList.Add(text("stevethetroll_tab_mytrolls")); // D-119: first troll tab
            tabList.Add(WorkTab(text, trolls, focusChosen, goFarm));
            nameList.Add(text("stevethetroll_tab_troll"));
            tabList.Add(TrollsTab(text, trolls, nowTicks));
            nameList.Add(text("stevethetroll_tab_trolls"));
        }

        VisualElement[] tabs = tabList.ToArray();
        foreach (VisualElement t in tabs)
        {
            body.Content.Add(t);
        }

        string[] names = nameList.ToArray();
        var bar = new TabBar(names, startTab, index => ShowTab(tabs, index));
        ShowTab(tabs, bar.Selected);
        // between the title bar and the scrolling body: the tabs stay put while the content scrolls
        w.Insert(1, bar.Root);
        UiLog.Verbose("MainMenuView: built (" + tabs.Length + " tabs, start tab " + bar.Selected + ", slippers " +
                      (slippers != null ? slippers.ToString() : "none")
                      + ", 3D scene " + (makeScene != null ? "yes" : "no") + ", costume " +
                      (costume != null ? costume.ToString() : "none") + ", trolls " +
                      (trolls != null ? trolls.Count : 0) + ", troll tabs " +
                      (anyTroll ? "shown" : "hidden (no living tamed troll)") + ")");
        return w;
    }

    internal static VisualElement SlippersTab(Func<string, string> text, SlipperData d, Func<IModelScene> makeScene,
        ViewerSettings viewer)
    {
        var tab = new VisualElement { name = "stevethetroll-slippers-tab" };
        tab.style.flexShrink = 0;
        string name = d != null ? d.Name : "";
        tab.Add(ModelViewportView.Build(name, SlippersModel, makeScene, viewer, text("stevethetroll_viewer_hint"),
            text("stevethetroll_viewer_reset"), text("stevethetroll_viewer_unavailable")));
        if (d == null)
        {
            tab.Add(UiControls.Note(text("stevethetroll_details_unavailable")));
            return tab;
        }

        tab.Add(UiControls.Heading(d.Name));
        tab.Add(UiControls.Note(d.Description));
        tab.Add(DetailsView.Build(SlipperDetailsBuilder.Build(d, text), text("stevethetroll_details_q1"),
            text("stevethetroll_details_qmax") + " " + d.MaxQuality));
        return tab;
    }

    // D-080 Costume tab: a 3D view of the whole mascot + the set / pieces / club details.
    internal static VisualElement CostumeTab(Func<string, string> text, CostumeData d, Func<IModelScene> makeScene,
        ViewerSettings viewer)
    {
        var tab = new VisualElement { name = "stevethetroll-costume-tab" };
        tab.style.flexShrink = 0;
        tab.Add(ModelViewportView.Build(d.SetName, CostumeModel, makeScene, viewer, text("stevethetroll_viewer_hint"),
            text("stevethetroll_viewer_reset"), text("stevethetroll_viewer_unavailable")));
        tab.Add(UiControls.Heading(d.SetName));
        tab.Add(UiControls.Note(d.SetDescription));
        tab.Add(DetailsView.Build(CostumeDetailsBuilder.Build(d, text), text("stevethetroll_details_q1"),
            text("stevethetroll_details_qmax") + " 4"));
        return tab;
    }

    // Tab 2 (D-043): one row per tamed troll - name | what it does | focus drop-down | what it farms now.
    internal static VisualElement WorkTab(Func<string, string> text, IList<TrollInfo> trolls,
        Action<string, string> chosen, Action<string> goFarm)
    {
        var tab = new VisualElement { name = "stevethetroll-work-tab" };
        tab.style.flexShrink = 0;
        tab.Add(UiControls.Heading(text("stevethetroll_focus_heading")));
        tab.Add(UiControls.Note(text("stevethetroll_focus_note")));
        if (trolls == null || trolls.Count == 0)
        {
            tab.Add(UiControls.Note(text("stevethetroll_troll_none")));
            return tab;
        }

        tab.Add(Row(Cell(text("stevethetroll_troll_name"), NameWidth, true),
            Cell(text("stevethetroll_troll_doing"), StatusWidth, true),
            Cell(text("stevethetroll_focus_label"), FocusWidth, true), Cell("", GoWidth, true),
            Cell(text("stevethetroll_troll_farming"), -1f, true)));
        foreach (TrollInfo t in trolls)
        {
            tab.Add(WorkRow(text, t, chosen, goFarm));
        }

        tab.Add(UiControls.Note(text("stevethetroll_troll_lastseen_note")));
        return tab;
    }

    /// One troll: name | what it does | focus drop-down | Go farm | what it farms now.
    private static VisualElement WorkRow(Func<string, string> text, TrollInfo troll, Action<string, string> chosen,
        Action<string> goFarm)
    {
        string doing = text(troll.Status) + (troll.Loaded ? "" : " *");
        // D-126: the choices + the items of the biome the troll is in
        Button drop = UiControls.Dropdown(TrollFocus.ChoicesFor(troll.Biome, troll.Focus),
            TrollFocus.Normalize(troll.Focus),
            v => text(TrollFocus.KeyOf(v)), v => ChooseFocus(troll, v, chosen));
        drop.style.width = FocusWidth;
        drop.style.flexShrink = 0;
        Button go = UiControls.Button(text("stevethetroll_gofarm"), () => PressGoFarm(troll, goFarm));
        go.style.width = GoWidth;
        go.style.flexShrink = 0;
        Label doingCell = Cell(doing, StatusWidth, false);
        Label farmCell = Cell(TrollFocus.Shown(troll.Farming, text), -1f, false);
        VisualElement row = Row(Cell(troll.Shown(text), NameWidth, false), doingCell, drop, go,
            farmCell); // D-101: backpack fill only on the Trolls page
        // TEST-019: "Go farm" looked like it only worked after closing the menu - the row now follows the live values
        // every second
        doingCell.schedule.Execute(() => RefreshWorkRow(text, troll, doingCell, farmCell)).Every(1000);
        return row;
    }

    private static void ChooseFocus(TrollInfo troll, string v, Action<string, string> chosen)
    {
        string n = TrollFocus.Normalize(v);
        UiLog.Verbose("MainMenuView: focus of " + troll.Shown(null) + " [" + troll.Id + "] -> '" + n + "'");
        troll.Focus = n;
        if (chosen != null)
        {
            chosen(troll.Id, n);
        }
    }

    private static void PressGoFarm(TrollInfo troll, Action<string> goFarm)
    {
        UiLog.Verbose("MainMenuView: Go farm pressed for " + troll.Shown(null) + " [" + troll.Id +
                      "], focus '" + troll.Focus + "'");
        if (goFarm != null)
        {
            goFarm(troll.Id);
        }
    }

    private static void RefreshWorkRow(Func<string, string> text, TrollInfo troll, Label doingCell, Label farmCell)
    {
        string now = text(troll.Status) + (troll.Loaded ? "" : " *");
        string farm = TrollFocus.Shown(troll.Farming, text);
        if (doingCell.text != now)
        {
            UiLog.Verbose("MainMenuView: " + troll.Shown(null) + " now '" + now + "'");
            doingCell.text = now;
        }

        if (farmCell.text != farm)
        {
            farmCell.text = farm;
        }
    }

    // Tab 3 (D-043): pick a troll, see its stats, stars, position and distance from your bed.
    internal static VisualElement TrollsTab(Func<string, string> text, IList<TrollInfo> trolls, long nowTicks)
    {
        var tab = new VisualElement { name = "stevethetroll-trolls-tab" };
        tab.style.flexShrink = 0;
        if (trolls == null || trolls.Count == 0)
        {
            tab.Add(UiControls.Note(text("stevethetroll_troll_none")));
            return tab;
        }

        var ids = new List<string>();
        foreach (TrollInfo t in trolls)
        {
            ids.Add(t.Id);
        }

        var details = new VisualElement { name = "stevethetroll-troll-details" };
        details.style.flexShrink = 0;
        var panel = new TrollDetailsPanel(text, trolls, nowTicks, details, ids[0]);
        details.schedule.Execute(panel.Follow).Every(2000);
        tab.Add(UiControls.Row(text("stevethetroll_troll_pick"),
            UiControls.Dropdown(ids, ids[0], panel.NameOf, panel.Show)));
        tab.Add(details);
        panel.Show(ids[0]);
        return tab;
    }

    private static VisualElement Row(params VisualElement[] cells)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.alignItems = Align.Center;
        r.style.flexShrink = 0;
        r.style.marginTop = 3;
        r.style.marginBottom = 3;
        foreach (VisualElement c in cells)
        {
            r.Add(c);
        }

        return r;
    }

    private static Label Cell(string content, float width, bool header)
    {
        Label l = UiKit.TextLabel(content, header ? TextRole.SmallNote : TextRole.Body);
        l.style.whiteSpace = WhiteSpace.Normal;
        if (width >= 0f)
        {
            l.style.width = width;
            l.style.flexShrink = 0;
        }
        else
        {
            l.style.flexGrow = 1;
            l.style.flexShrink = 1;
        }

        return l;
    }

    private static void ShowTab(VisualElement[] tabs, int index)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].style.display = i == index ? DisplayStyle.Flex : DisplayStyle.None;
        }

        UiLog.Verbose("MainMenuView: tab " + index + " shown");
    }

    /// The details page of the Trolls tab: shows the picked troll and follows its live values.
    private sealed class TrollDetailsPanel
    {
        private readonly VisualElement _details;
        private readonly long _nowTicks;
        private readonly long _opened = DateTime.UtcNow.Ticks;
        private readonly Func<string, string> _text;
        private readonly IList<TrollInfo> _trolls;
        private string _current, _shownState;

        internal TrollDetailsPanel(Func<string, string> text, IList<TrollInfo> trolls, long nowTicks,
            VisualElement details, string first)
        {
            _text = text;
            _trolls = trolls;
            _nowTicks = nowTicks;
            _details = details;
            _current = first;
        }

        /// The drop-down text of a troll id (the id itself when it is gone).
        internal string NameOf(string id)
        {
            TrollInfo pick = Find(id);
            return pick != null ? pick.Shown(_text) : id;
        }

        internal void Show(string id)
        {
            Rebuild(id, false);
        }

        /// Every 2 s: the page follows the live values (backpack, health, doing ...).
        internal void Follow()
        {
            Rebuild(_current, true);
        }

        private TrollInfo Find(string id)
        {
            TrollInfo pick = null;
            foreach (TrollInfo t in _trolls)
            {
                if (t.Id == id)
                {
                    pick = t;
                    break;
                }
            }

            return pick;
        }

        // D-096: the page follows the live values (backpack, health, doing ...) - rebuilt only when something shown
        // changed
        private void Rebuild(string id, bool quiet)
        {
            TrollInfo pick = Find(id);
            string state = pick != null ? pick.Encode() + pick.Loaded : "";
            if (!quiet || state != _shownState)
            {
                _shownState = state;
                _current = id;
                _details.Clear();
                _details.Add(DetailsView.Build(
                    TrollDetailsBuilder.Build(pick, _text, _nowTicks + (DateTime.UtcNow.Ticks - _opened)), "", ""));
                if (!quiet)
                {
                    UiLog.Verbose("MainMenuView: troll details " + (pick != null ? pick.ToString() : "none for " + id));
                }
            }
        }
    }
}
