// TrollsKyPage.cs - T-098 first page on the described-page API: the "Trolls" tab says WHAT it shows (a ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Presentation.Hub.Pages;

/// <summary>
///     T-098 first page on the described-page API: the "Trolls" tab says WHAT it shows (a troll picker and the detail
///     blocks of the picked troll) and KydlCore draws it with its theme and text size - this mod sets no font, colour
///     or size here. The page state is the picked troll's encoded values, so it is rebuilt only when something shown
///     changed.
/// </summary>
internal static class TrollsKyPage
{
    private static string _picked = "";

    /// <summary>
    ///     Expected outcome: a page with the picker and the blocks, or one note when the player has no living tamed
    ///     troll.
    /// </summary>
    internal static KyPage Build()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollsKyPage.Build", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollsKyPage.Build", RuleLog.StatusSeconds, $"TrollsKyPage.Build: entered (tick {Environment.TickCount})");
        }

        var page = new KyPage();
        List<TrollInfo> trolls = TrollRegistry.Trolls();
        if (AnyAlive(trolls))
        {
            Fill(page, trolls);
        }
        else
        {
            page.Section("").Note(Loc.T("stevethetroll_troll_none"));
            page.State = "none";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollsKyPage.Build:49", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollsKyPage.Build:49", RuleLog.StatusSeconds, $"TrollsKyPage.Build: returns {page}");
        }

        return page;
    }

    // True when at least one troll of the list is alive.
    private static bool AnyAlive(List<TrollInfo> trolls)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollsKyPage.AnyAlive", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollsKyPage.AnyAlive", RuleLog.StatusSeconds, $"TrollsKyPage.AnyAlive(trolls={trolls})");
        }

        bool any = false;
        if (trolls != null)
        {
            foreach (TrollInfo t in trolls)
            {
                if (t.DiedTicks <= 0)
                {
                    any = true;
                    break;
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollsKyPage.AnyAlive:78", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollsKyPage.AnyAlive:78", RuleLog.StatusSeconds, $"TrollsKyPage.AnyAlive: returns {any}");
        }

        return any;
    }

    // The troll picker and the details of the picked troll.
    private static void Fill(KyPage page, List<TrollInfo> trolls)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollsKyPage.Fill", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollsKyPage.Fill", RuleLog.StatusSeconds, $"TrollsKyPage.Fill(page={page}, trolls={trolls})");
        }

        Func<string, string> text = k => Loc.T(k);
        TrollInfo pick = null;
        var choices = new List<KyChoice>();
        foreach (TrollInfo t in trolls)
        {
            choices.Add(new KyChoice(t.Id, t.Shown(text)));
            if (t.Id == _picked)
            {
                pick = t;
            }
        }

        if (pick == null)
        {
            pick = trolls[0];
            _picked = pick.Id;
        }

        page.Section("").Choice(text("stevethetroll_troll_pick"), choices, pick.Id, id => { _picked = id; });
        foreach (DetailGroup g in TrollDetailsBuilder.Build(pick, text, KyClock.UtcNow.UtcTicks))
        {
            KySection s = page.Section(g.Title);
            foreach (DetailRow r in g.Rows)
            {
                s.Value(r.Label, r.Value, r.MaxValue);
            }
        }

        page.State = pick.Id + "|" + pick.Encode() + pick.Loaded + "|" + choices.Count;
    }
}
