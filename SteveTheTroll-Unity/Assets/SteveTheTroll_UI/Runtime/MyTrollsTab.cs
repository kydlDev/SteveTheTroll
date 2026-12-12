using System;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Ui;
using UnityEngine.UIElements;

namespace SteveTheTroll.Ui;

/// <summary>
///     D-119 (user 2026-10-28: "another tab ... list of trolls, next to each a button for follow / kill and show
///     distance from player"; answers: Kill asks first, Follow brings a far troll to you, the button always says
///     Follow, tab "My trolls" before the other troll tabs): one row per tamed troll - name | distance | Follow | Kill.
///     Kill turns the row's buttons into "Kill Steve 3? Yes / No". Distances follow the live values every second. Built
///     in the Unity project (MenuPreview shows it) and compiled into the mod.
/// </summary>
internal static class MyTrollsTab
{
    private const float NameWidth = 170f, DistanceWidth = 90f, ButtonWidth = 90f;

    internal static VisualElement Build(Func<string, string> text, IList<TrollInfo> trolls, TrollActions actions)
    {
        var tab = new VisualElement { name = "stevethetroll-mytrolls-tab" };
        tab.style.flexShrink = 0;
        tab.Add(UiControls.Heading(text("stevethetroll_mytrolls_heading")));
        tab.Add(UiControls.Note(text("stevethetroll_mytrolls_note")));
        if (trolls == null || trolls.Count == 0)
        {
            tab.Add(UiControls.Note(text("stevethetroll_troll_none")));
            return tab;
        }

        tab.Add(Row(Cell(text("stevethetroll_troll_name"), NameWidth, true),
            Cell(text("stevethetroll_troll_distance"), DistanceWidth, true)));
        int rows = 0;
        foreach (TrollInfo t in trolls)
        {
            tab.Add(TrollRow(text, t, actions));
            rows++;
        }

        UiLog.Verbose("MyTrollsTab: built, " + rows + " troll row(s), actions " + (actions != null
            ? "follow " + (actions.Follow != null) + ", kill " + (actions.Kill != null) + ", distance " +
              (actions.Distance != null)
            : "none"));
        return tab;
    }

    private static VisualElement TrollRow(Func<string, string> text, TrollInfo t, TrollActions actions)
    {
        TrollInfo troll = t;
        Label distance = Cell(DistanceText(Distance(actions, troll)), DistanceWidth, false);
        var buttons = new VisualElement();
        buttons.style.flexDirection = FlexDirection.Row;
        buttons.style.alignItems = Align.Center;
        buttons.style.flexGrow = 1;
        VisualElement row = Row(Cell(troll.Shown(text), NameWidth, false), distance, buttons);
        var rowButtons = new RowButtons(text, troll, actions, buttons);
        rowButtons.Normal();
        distance.schedule.Execute(() => rowButtons.Refresh(distance)).Every(1000);
        return row;
    }

    /// The buttons of one troll row: Follow / Kill, "Kill ...? Yes / No" after Kill, the "dead" text once it died.
    private sealed class RowButtons
    {
        private readonly Func<string, string> _text;
        private readonly TrollInfo _troll;
        private readonly TrollActions _actions;
        private readonly VisualElement _buttons;
        private bool _dead;

        internal RowButtons(Func<string, string> text, TrollInfo troll, TrollActions actions, VisualElement buttons)
        {
            _text = text;
            _troll = troll;
            _actions = actions;
            _buttons = buttons;
            _dead = troll.DiedTicks > 0;
        }

        /// The row's normal state: Follow and Kill, or the dead text.
        internal void Normal()
        {
            _buttons.Clear();
            if (_troll.DiedTicks > 0)
            {
                _buttons.Add(Cell(_text("stevethetroll_mytrolls_dead"), -1f, false));
            }
            else
            {
                _buttons.Add(Fixed(UiControls.Button(_text("stevethetroll_follow"), PressFollow)));
                _buttons.Add(Fixed(UiControls.Button(_text("stevethetroll_kill"), AskKill)));
            }
        }

        /// Every second: the distance text follows the live value and the buttons go off when the troll died.
        internal void Refresh(Label distance)
        {
            string now = DistanceText(Distance(_actions, _troll));
            if (distance.text != now)
            {
                distance.text = now;
            }

            if (_dead != _troll.DiedTicks > 0)
            {
                _dead = _troll.DiedTicks > 0;
                UiLog.Verbose("MyTrollsTab: " + _troll.Shown(null) + " died - buttons off");
                Normal();
            }
        }

        private void PressFollow()
        {
            UiLog.Verbose("MyTrollsTab: Follow pressed for " + _troll.Shown(null) + " [" + _troll.Id + "], " +
                          (_troll.Loaded ? "loaded" : "far"));
            if (_actions != null && _actions.Follow != null)
            {
                _actions.Follow(_troll.Id);
            }
        }

        private void AskKill()
        {
            UiLog.Verbose("MyTrollsTab: Kill pressed for " + _troll.Shown(null) + " [" + _troll.Id + "] - asking");
            _buttons.Clear();
            _buttons.Add(Cell(string.Format(_text("stevethetroll_kill_confirm"), _troll.Shown(_text)), -1f, false));
            _buttons.Add(Fixed(UiControls.Button(_text("stevethetroll_yes"), ConfirmKill, true)));
            _buttons.Add(Fixed(UiControls.Button(_text("stevethetroll_no"), CancelKill)));
        }

        private void ConfirmKill()
        {
            UiLog.Verbose("MyTrollsTab: Kill confirmed for " + _troll.Shown(null) + " [" + _troll.Id + "]");
            if (_actions != null && _actions.Kill != null)
            {
                _actions.Kill(_troll.Id);
            }

            Normal();
        }

        private void CancelKill()
        {
            UiLog.Verbose("MyTrollsTab: Kill cancelled for " + _troll.Shown(null));
            Normal();
        }
    }

    private static float Distance(TrollActions actions, TrollInfo t)
    {
        return actions != null && actions.Distance != null ? actions.Distance(t.Id) : -1f;
    }

    /// Pure: "-" when unknown (negative / NaN), else whole metres ("0 m", "153 m"); 1000 m and more in km with one
    /// decimal. Expected outcome: the text.
    internal static string DistanceText(float metres)
    {
        if (float.IsNaN(metres) || metres < 0f)
        {
            return "-";
        }

        if (metres >= 1000f)
        {
            return (metres / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km";
        }

        return Math.Round(metres).ToString("0", CultureInfo.InvariantCulture) + " m";
    }

    private static Button Fixed(Button b)
    {
        b.style.width = ButtonWidth;
        b.style.flexShrink = 0;
        b.style.marginRight = 4;
        return b;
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
}
