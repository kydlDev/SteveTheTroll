// RuntimeHealth.cs - D-160: read-only runtime health monitor. Every 10 s it looks at the local player's own ...

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing;

/// <summary>
///     D-160: read-only runtime health monitor. Every 10 s it looks at the local player's own trolls and reports what
///     is wrong, by troll name (full backpack not unloading, farming beyond the hub leash, a hub assignment that points
///     nowhere) with a 60 s rate limit per troll and problem. It never changes a troll. The counts are available to the
///     probe (World_RuntimeHealth) so a test report says how many problems were seen.
/// </summary>
internal static class RuntimeHealth
{
    private const int MostSaid = 300;
    private const int MostWatched = 200;

    private const float EverySeconds = 10f;
    private const float RepeatSeconds = 60f;
    private static float _next;
    private static float _depotSaid = -999f;
    private static readonly Dictionary<int, float> FullSince = new();
    private static readonly Dictionary<string, float> Said = new();
    internal static int Checked { get; set; }
    internal static int Problems { get; set; }
    internal static int LastProblems { get; set; }
    internal static string LastText { get; set; } = "";

    /// D-160 (test hooks): one pass now, whatever the timer says.
    internal static void RunNow()
    {
        _next = 0f;
        Tick();
    }

    internal static void Tick()
    {
        Player p = Player.m_localPlayer;
        if (Time.time >= _next && ModSettings.TrollsOn)
        {
            _next = Time.time + EverySeconds;
            if (p != null)
            {
                Run(p.GetPlayerID());
            }
        }
    }

    private static void Run(long me)
    {
        int checkedNow = 0;
        int problems = 0;
        var text = new StringBuilder();
        foreach (Character c in Character.GetAllCharacters())
        {
            ZNetView view = IsOwnTroll(c, me) ? c.GetComponent<ZNetView>() : null;
            if (view != null && view.IsValid())
            {
                checkedNow++;
                problems += CheckOne(c, view.GetZDO(), me, text);
            }
        }

        problems += CheckDepot(text);
        if (FullSince.Count > MostWatched)
        {
            FullSince.Clear();
        }

        Checked = checkedNow;
        LastProblems = problems;
        Problems += problems;
        LastText = text.ToString();
    }

    private static bool IsOwnTroll(Character c, long me)
    {
        return TrollIs.TamedBy(c, me);
    }

    // How long the backpack has been full: the time it was first seen full, or now when it is not.
    private static float FullSinceTime(int id, bool full)
    {
        float since = Time.time;
        if (!full)
        {
            FullSince.Remove(id);
        }
        else if (!FullSince.TryGetValue(id, out since))
        {
            since = Time.time;
            FullSince[id] = since;
        }
        else
        {
            // nothing else to do for this case
        }

        return since;
    }

    // The checks for one own troll; returns the number of problems reported.
    private static int CheckOne(Character c, ZDO zdo, long me, StringBuilder text)
    {
        int problems = 0;
        MonsterAI ai = c.GetComponent<MonsterAI>();
        TrollFarmer farmer = c.GetComponent<TrollFarmer>();
        bool full = BackpackStore.IsFullCached(zdo);
        bool fighting = ai != null && ai.GetTargetCreature() != null;
        bool following = ai != null && ai.GetFollowTarget() != null;
        float since = FullSinceTime(c.GetInstanceID(), full);
        HubInfo hub = HubRegistry.For(c);
        if (HealthRules.FullNotUnloading(full, farmer != null && farmer.Unloading, fighting, Time.time - since))
        {
            problems += Report(c, "full-not-unloading",
                "backpack full for " + (Time.time - since).ToString("F0", CultureInfo.InvariantCulture)
                                     + " s but not unloading (" +
                                     (farmer != null ? "farming" : "no job") + ", follow " + following + ", hub " +
                                     (hub != null ? hub.Name : "none") + ")", text);
        }

        problems += CheckLeash(c, farmer, following, hub, text);

        int assigned = zdo.GetInt(HubRegistry.AssignKey);
        if (assigned > 0 && HealthRules.StaleAssignment(assigned, HubRegistry.Find(me, assigned) != null))
        {
            problems += Report(c, "stale-hub", "assigned to hub " + assigned + " which does not exist", text);
        }

        return problems;
    }

    /// A farming troll that is further from its hub than the leash.
    private static int CheckLeash(Character c, TrollFarmer farmer, bool following, HubInfo hub, StringBuilder text)
    {
        int problems = 0;
        if (hub != null && HealthRules.FarmingBeyondLeash(farmer != null && !farmer.Unloading, following, true,
                HubGeometry.FromEdge(hub.Pos, c.transform.position), HubRules.FarmLeash))
        {
            problems += Report(c, "farm-leash",
                "farming " + HubGeometry.FromEdge(hub.Pos, c.transform.position).ToString("F0",
                    CultureInfo.InvariantCulture) +
                " m from the outer edge of " +
                hub.Name + " (leash " + HubRules.FarmLeash.ToString("F0", CultureInfo.InvariantCulture) + " m)", text);
        }

        return RuleLog.Decision("RuntimeHealth.CheckLeash", problems);
    }

    // A depot that stays empty and unremoved for too long: reported now and then. Returns 0 or 1.
    private static int CheckDepot(StringBuilder text)
    {
        int problems = 0;
        float wait = TrollDepot.LongestWait();
        if (HealthRules.DepotStuck(wait) && Time.time - _depotSaid > RepeatSeconds)
        {
            _depotSaid = Time.time;
            problems = 1;
            ModLog.Warn("RuntimeHealth: an empty troll depot has waited "
                        + wait.ToString("F0", CultureInfo.InvariantCulture) +
                        " s to be removed (window open / reservation / frame above?)");
            text.Append("empty depot waiting ").Append(wait.ToString("F0", CultureInfo.InvariantCulture))
                .Append(" s; ");
        }

        return problems;
    }

    private static int Report(Character c, string kind, string what, StringBuilder text)
    {
        return Report(c.GetInstanceID() + kind, TrollTaming.Tag(c), what, text);
    }

    private static int Report(string key, string tag, string what, StringBuilder text)
    {
        float at;
        text.Append(tag).Append(": ").Append(what).Append("; ");
        if (Said.TryGetValue(key, out at) && Time.time - at < RepeatSeconds)
        {
            return 1;
        }

        Said[key] = Time.time;
        if (Said.Count > MostSaid)
        {
            Said.Clear();
        }

        ModLog.Warn("RuntimeHealth: " + tag + " - " + what);
        return 1;
    }
}
