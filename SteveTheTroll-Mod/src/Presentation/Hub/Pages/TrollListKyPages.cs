// TrollListKyPages.cs - T-098: the "My trolls" and "Troll work" tabs as described pages (replaces MyTrollsTab ...

using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Presentation.Hub.Commands;
using SteveTheTroll.Presentation.Hub.ViewModels;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Presentation.Hub.Pages;

/// <summary>
///     T-098: the "My trolls" and "Troll work" tabs as described pages (replaces MyTrollsTab / MainMenuView.WorkTab in
///     the hub; those stay for the Unity preview). This mod only says WHAT each row holds; KydlCore draws it and sets
///     the text size. Distances, "doing" and "farming" are texts that change without the State changing (KydlCore
///     updates them in place every refresh); the State holds what changes the layout (which trolls, dead or not, the
///     focus and its choices).
/// </summary>
internal static class TrollListKyPages
{
    private static bool AnyLiving(IList<TrollInfo> trolls)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.AnyLiving", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.AnyLiving", RuleLog.StatusSeconds, $"TrollListKyPages.AnyLiving(trolls={trolls})");
        }

        if (trolls != null)
        {
            foreach (TrollInfo t in trolls)
            {
                if (t.DiedTicks <= 0)
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.AnyLiving:43", RuleLog.StatusSeconds))
                    {
                        ModLog.Every("TrollListKyPages.AnyLiving:33", RuleLog.StatusSeconds,
                            $"TrollListKyPages.AnyLiving: returns true - inputs (trolls={trolls})");
                    }

                    return true;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.AnyLiving:56", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.AnyLiving:38", RuleLog.StatusSeconds,
                $"TrollListKyPages.AnyLiving: returns false - inputs (trolls={trolls})");
        }

        return false;
    }

    private static KyPage None(Func<string, string> text)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.None", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.None", RuleLog.StatusSeconds, $"TrollListKyPages.None(text={text})");
        }

        var p = new KyPage { State = "none" };
        p.Section("").Note(text("stevethetroll_troll_none"));
        KyPage noneResult = p;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.None:77", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.None:46", RuleLog.StatusSeconds,
                $"TrollListKyPages.None: returns {noneResult}");
        }

        return noneResult;
    }

    /// <summary>
    ///     Expected outcome: name | distance | Follow | Kill (asks Yes / No) per troll; a dead troll shows a text
    ///     instead of the buttons.
    /// </summary>
    internal static KyPage MyTrolls()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollListKyPages.MyTrolls: entered (tick {Environment.TickCount})");
        }

        Func<string, string> text = k => Loc.T(k);
        List<TrollInfo> trolls = TrollRegistry.Trolls();
        KyPage page = AnyLiving(trolls) ? Listed(trolls, text) : None(text);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.MyTrolls:100", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.MyTrolls:100", RuleLog.StatusSeconds, $"TrollListKyPages.MyTrolls: returns {page}");
        }

        return page;
    }

    // The page with one row per troll: name, distance and, for a living one, the Follow and Kill buttons.
    private static KyPage Listed(List<TrollInfo> trolls, Func<string, string> text)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.Listed", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.Listed", RuleLog.StatusSeconds, $"TrollListKyPages.Listed(trolls={trolls}, text={text})");
        }

        TrollActions actions = TrollCommands.Actions();
        var page = new KyPage();
        KySection s = page.Section(text("stevethetroll_mytrolls_heading"));
        s.Note(text("stevethetroll_mytrolls_note"));
        var rows = new List<IList<KyCell>>();
        var state = new StringBuilder();
        foreach (TrollInfo t in trolls)
        {
            state.Append(t.Id).Append(t.DiedTicks > 0 ? "x" : "o").Append('|');
            rows.Add(RowOf(t, actions, text));
        }

        s.Table(new[] { text("stevethetroll_troll_name"), text("stevethetroll_troll_distance") },
            rows.ConvertAll(r => new List<KyCell>(r).ToArray()));
        page.State = state.ToString();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.Listed:130", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.Listed:130", RuleLog.StatusSeconds, $"TrollListKyPages.Listed: returns {page}");
        }

        return page;
    }

    // One table row of a troll.
    private static List<KyCell> RowOf(TrollInfo troll, TrollActions actions, Func<string, string> text)
    {
        bool dead = troll.DiedTicks > 0;
        float metres = actions != null && actions.Distance != null ? actions.Distance(troll.Id) : -1f;
        var row = new List<KyCell>
        {
            KyCell.Label(troll.Shown(text)),
            KyCell.Label(TrollDistance.Text(metres))
        };
        if (dead)
        {
            row.Add(KyCell.Label(text("stevethetroll_mytrolls_dead")));
        }
        else
        {
            AddButtons(row, troll, actions, text);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.RowOf:157", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.RowOf:157", RuleLog.StatusSeconds,
                $"TrollListKyPages.RowOf: returns {row} - dead {dead}");
        }

        return row;
    }

    // The Follow and the (confirmed) Kill button of a living troll.
    private static void AddButtons(List<KyCell> row, TrollInfo troll, TrollActions actions, Func<string, string> text)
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.AddButtons:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.AddButtons:0", RuleLog.StatusSeconds,
                $"TrollListKyPages.AddButtons: done - inputs (troll={troll})");
        }
    }

    /// <summary>Expected outcome: name | doing | focus drop-down | Go farm | farming per troll.</summary>
    internal static KyPage Work()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollListKyPages.Work: entered (tick {Environment.TickCount})");
        }

        Func<string, string> text = k => Loc.T(k);
        List<TrollInfo> trolls = TrollRegistry.Trolls();
        if (!AnyLiving(trolls))
        {
            KyPage workResult = None(text);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.Work:205", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollListKyPages.Work:117", RuleLog.StatusSeconds,
                    $"TrollListKyPages.Work: returns {workResult}");
            }

            return workResult;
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
            }, rows.ConvertAll(r => new List<KyCell>(r).ToArray()));
        s.Note(text("stevethetroll_troll_lastseen_note"));
        page.State = state.ToString();
        KyPage pageResult = page;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollListKyPages.Work:252", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollListKyPages.Work:155", RuleLog.StatusSeconds,
                $"TrollListKyPages.Work: returns {pageResult}");
        }

        return pageResult;
    }
}
