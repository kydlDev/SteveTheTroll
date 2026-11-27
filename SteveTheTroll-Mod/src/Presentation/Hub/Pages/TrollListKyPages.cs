using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Presentation.Hub.Commands;
using SteveTheTroll.Presentation.Hub.ViewModels;
using SteveTheTroll.Ui;
using SteveTheTroll.Core;

namespace SteveTheTroll.Presentation.Hub.Pages;

/// <summary>
///     T-098: the "My trolls" and "Troll work" tabs as described pages (replaces MyTrollsTab / MainMenuView.WorkTab in the
///     hub; those stay for the Unity preview).
///     This mod only says WHAT each row holds; KydlCore draws it and sets the text size. Distances, "doing" and "farming"
///     are texts that change without the State changing
///     (KydlCore updates them in place every refresh); the State holds what changes the layout (which trolls, dead or not,
///     the focus and its choices).
/// </summary>
internal static class TrollListKyPages
{
    private static bool AnyLiving(IList<TrollInfo> trolls)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.AnyLiving", 2d)) ModLog.Every("TrollListKyPages.AnyLiving", 2d, $"TrollListKyPages.AnyLiving(trolls={trolls})");
        if (trolls != null)
        {
            foreach (TrollInfo t in trolls)
            {
                if (t.DiedTicks <= 0)
                {
                    { if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.AnyLiving:33", 2d)) ModLog.Every("TrollListKyPages.AnyLiving:33", 2d, $"TrollListKyPages.AnyLiving: returns true (line 33) - inputs (trolls={trolls})"); return true; }
                }
            }
        }

        { if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.AnyLiving:38", 2d)) ModLog.Every("TrollListKyPages.AnyLiving:38", 2d, $"TrollListKyPages.AnyLiving: returns false (line 38) - inputs (trolls={trolls})"); return false; }
    }

    private static KyPage None(Func<string, string> text)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.None", 2d)) ModLog.Every("TrollListKyPages.None", 2d, $"TrollListKyPages.None(text={text})");
        var p = new KyPage { State = "none" };
        p.Section("").Note(text("stevethetroll_troll_none"));
        { var returnedAt46 = p; if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.None:46", 2d)) ModLog.Every("TrollListKyPages.None:46", 2d, $"TrollListKyPages.None: returns {returnedAt46} (line 46)"); return returnedAt46; }
    }

    /// <summary>
    ///     Expected outcome: name | distance | Follow | Kill (asks Yes / No) per troll; a dead troll shows a text instead
    ///     of the buttons.
    /// </summary>
    internal static KyPage MyTrolls()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TrollListKyPages.MyTrolls: entered (tick {System.Environment.TickCount})");
        Func<string, string> text = k => Loc.T(k);
        List<TrollInfo> trolls = TrollRegistry.Trolls();
        if (!AnyLiving(trolls))
        {
            { var returnedAt60 = None(text); if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.MyTrolls:60", 2d)) ModLog.Every("TrollListKyPages.MyTrolls:60", 2d, $"TrollListKyPages.MyTrolls: returns {returnedAt60} (line 60)"); return returnedAt60; }
        }

        TrollActions actions = TrollCommands.Actions();
        var page = new KyPage();
        KySection s = page.Section(text("stevethetroll_mytrolls_heading"));
        s.Note(text("stevethetroll_mytrolls_note"));
        var rows = new List<IList<KyCell>>();
        var state = new StringBuilder();
        foreach (TrollInfo t in trolls)
        {
            TrollInfo troll = t;
            bool dead = troll.DiedTicks > 0;
            state.Append(troll.Id).Append(dead ? "x" : "o").Append('|');
            float metres = actions != null && actions.Distance != null ? actions.Distance(troll.Id) : -1f;
            var row = new List<KyCell>
                { KyCell.Label(troll.Shown(text)), KyCell.Label(MyTrollsTab.DistanceText(metres)) };
            if (dead)
            {
                row.Add(KyCell.Label(text("stevethetroll_mytrolls_dead")));
            }
            else
            {
                row.Add(KyCell.Button(text("stevethetroll_follow"), () =>
                {
                    if (actions != null && actions.Follow != null)
                    {
                        actions.Follow(troll.Id);
                    }
                }));
                row.Add(KyCell.Button(text("stevethetroll_kill"), () =>
                    {
                        if (actions != null && actions.Kill != null)
                        {
                            actions.Kill(troll.Id);
                        }
                    })
                    .Confirm(string.Format(text("stevethetroll_kill_confirm"), troll.Shown(text)),
                        text("stevethetroll_yes"), text("stevethetroll_no")));
            }

            rows.Add(row);
        }

        s.Table(new[] { text("stevethetroll_troll_name"), text("stevethetroll_troll_distance") }, rows);
        page.State = state.ToString();
        { var returnedAt106 = page; if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.MyTrolls:106", 2d)) ModLog.Every("TrollListKyPages.MyTrolls:106", 2d, $"TrollListKyPages.MyTrolls: returns {returnedAt106} (line 106)"); return returnedAt106; }
    }

    /// <summary>Expected outcome: name | doing | focus drop-down | Go farm | farming per troll.</summary>
    internal static KyPage Work()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"TrollListKyPages.Work: entered (tick {System.Environment.TickCount})");
        Func<string, string> text = k => Loc.T(k);
        List<TrollInfo> trolls = TrollRegistry.Trolls();
        if (!AnyLiving(trolls))
        {
            { var returnedAt117 = None(text); if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.Work:117", 2d)) ModLog.Every("TrollListKyPages.Work:117", 2d, $"TrollListKyPages.Work: returns {returnedAt117} (line 117)"); return returnedAt117; }
        }

        var page = new KyPage();
        KySection s = page.Section(text("stevethetroll_focus_heading"));
        s.Note(text("stevethetroll_focus_note"));
        var rows = new List<IList<KyCell>>();
        var state = new StringBuilder();
        foreach (TrollInfo t in trolls)
        {
            TrollInfo troll = t;
            List<string> ids = TrollFocus.ChoicesFor(troll.Biome, troll.Focus);
            string focus = TrollFocus.Normalize(troll.Focus);
            var choices = new List<KyChoice>();
            foreach (string id in ids)
            {
                choices.Add(new KyChoice(id, text(TrollFocus.KeyOf(id))));
            }

            state.Append(troll.Id).Append(':').Append(focus).Append(':').Append(ids.Count).Append('|');
            rows.Add(new List<KyCell>
            {
                KyCell.Label(troll.Shown(text)),
                KyCell.Label(text(troll.Status) + (troll.Loaded ? "" : " *")),
                KyCell.Drop(choices, focus, v => SlipperMenuData.FocusChosen(troll.Id, TrollFocus.Normalize(v))),
                KyCell.Button(text("stevethetroll_gofarm"), () => SlipperMenuData.GoFarm(troll.Id)),
                KyCell.Label(TrollFocus.Shown(troll.Farming, text))
            });
        }

        s.Table(
            new[]
            {
                text("stevethetroll_troll_name"), text("stevethetroll_troll_doing"), text("stevethetroll_focus_label"),
                "", text("stevethetroll_troll_farming")
            }, rows);
        s.Note(text("stevethetroll_troll_lastseen_note"));
        page.State = state.ToString();
        { var returnedAt155 = page; if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.Work:155", 2d)) ModLog.Every("TrollListKyPages.Work:155", 2d, $"TrollListKyPages.Work: returns {returnedAt155} (line 155)"); return returnedAt155; }
    }
}
