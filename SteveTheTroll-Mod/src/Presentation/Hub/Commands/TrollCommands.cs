// TrollCommands.cs - D-119 (user 2026-10-28): the game side of the F6 "My trolls" tab - Follow, Kill and ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Presentation.Hub.Commands;

/// <summary>
///     D-119 (user 2026-10-28): the game side of the F6 "My trolls" tab - Follow, Kill and the distance of each own
///     tamed troll.
///     - Follow: a troll near the player follows at once; a troll outside the player's active area ("far away (not
///     loaded around you)" - also one kept loaded by TrollZones) is put next to the player first (user: "Teleport to
///     you"), then follows.
///     - Kill (the tab asked Yes / No): a lethal hit with no attacker (true damage, so the elemental immunity does not
///     matter; no troll turns on anyone); a far troll is brought next to the player first and dies there once it is
///     loaded (its backpack drops here).
///     - Distance: from the player to the troll's live position, or its last known one. A troll whose data another
///     player's game runs (multiplayer, it is near them) cannot be moved from here: the player is told.
/// </summary>
internal static class TrollCommands
{
    private const float PendingSeconds = 20f;
    private const float Overkill = 10f;

    private static readonly Dictionary<string, float> PendingKill = new(); // id -> give-up time

    /// The tab's hooks. Expected outcome: all three set.
    internal static TrollActions Actions()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollCommands.Actions: entered (tick {Environment.TickCount})");
        }

        return new TrollActions { Follow = id => Follow(id), Kill = id => Kill(id), Distance = Distance };
    }

    private static string Shown(string id)
    {
        if (RuleLog.Due("TrollCommands.Shown", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Shown", RuleLog.StatusSeconds, $"TrollCommands.Shown(id={id})");
        }

        TrollInfo info = TrollRegistry.Peek().Find(t => t.Id == id);
        return info != null ? info.Shown(k => Loc.T(k)) : id;
    }

    /// Expected outcome: the troll now follows the player (or was brought next to the player with its follow target
    /// set).
    internal static bool Follow(string id)
    {
        Player p = Player.m_localPlayer;
        bool ok = p != null && FollowFor(id, p);
        if (RuleLog.Due("TrollCommands.Follow:73", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Follow:73", RuleLog.StatusSeconds,
                $"TrollCommands.Follow: returns {ok} - inputs (id={id})");
        }

        return ok;
    }

    // The troll follows the player: at once when it is loaded and near, else it is brought first.
    private static bool FollowFor(string id, Player p)
    {
        string shown = Shown(id);
        Character troll = TrollRegistry.FindLoaded(id);
        bool ok = troll != null && ZNetScene.InActiveArea(troll.transform.position, p.transform.position)
            ? FollowNear(troll, p, shown)
            : BringToFollow(id, p, shown);
        if (RuleLog.Due("TrollCommands.FollowFor:89", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.FollowFor:89", RuleLog.StatusSeconds,
                $"TrollCommands.FollowFor: returns {ok} - inputs (id={id}, p={p})");
        }

        return ok;
    }

    // A loaded troll near the player: when this game owns it, it follows now.
    private static bool FollowNear(Character troll, Player p, string shown)
    {
        MonsterAI ai = troll.GetComponent<MonsterAI>();
        ZNetView view = troll.GetComponent<ZNetView>();
        bool ok = false;
        if (ai != null)
        {
            if (view == null || !view.IsOwner())
            {
                ok = Other(shown);
            }
            else
            {
                ai.SetFollowTarget(p.gameObject);
                TrollFollowTimeout.Touch(troll);
                Notify.Show(Loc.T("stevethetroll_follow_now", shown), Notify.Kind.Good);
                ModLog.Info("TrollCommands: " + shown + " follows " + p.GetPlayerName() + " (near, " +
                            Vector3.Distance(troll.transform.position, p.transform.position)
                                .ToString("F0", CultureInfo.InvariantCulture) + " m)");
                ok = ai.GetFollowTarget() == p.gameObject;
            }
        }

        if (RuleLog.Due("TrollCommands.FollowNear:120", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.FollowNear:120", RuleLog.StatusSeconds,
                $"TrollCommands.FollowNear: returns {ok} - inputs (troll={troll}, p={p})");
        }

        return ok;
    }

    // Not loaded or far away: the troll is brought to the player and follows.
    private static bool BringToFollow(string id, Player p, string shown)
    {
        bool moved = TrollSummon.Bring(id, p, shown, true);
        if (moved)
        {
            Notify.Show(Loc.T("stevethetroll_follow_brought", shown), Notify.Kind.Good);
        }

        if (RuleLog.Due("TrollCommands.BringToFollow:137", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.BringToFollow:137", RuleLog.StatusSeconds,
                $"TrollCommands.BringToFollow: returns {moved} - inputs (id={id}, p={p})");
        }

        return moved;
    }

    /// Expected outcome: the troll was hit for its death now, or is on its way here to die (pending).
    internal static bool Kill(string id)
    {
        if (RuleLog.Due("TrollCommands.Kill", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Kill", RuleLog.StatusSeconds, $"TrollCommands.Kill(id={id})");
        }

        Player p = Player.m_localPlayer;
        bool result = false;
        if (p != null)
        {
            string shown = Shown(id);
            Character troll = TrollRegistry.FindLoaded(id);
            if (troll != null)
            {
                result = Die(troll, shown);
            }
            else if (TrollSummon.Bring(id, p, shown, false))
            {
                PendingKill[id] = Time.time + PendingSeconds;
                Notify.Show(Loc.T("stevethetroll_kill_brought", shown), Notify.Kind.Death);
                result = PendingKill.ContainsKey(id);
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.Due("TrollCommands.Kill:171", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Kill:171", RuleLog.StatusSeconds,
                $"TrollCommands.Kill: returns {result} - inputs (id={id})");
        }

        return result;
    }

    private static bool Die(Character troll, string shown)
    {
        var hit = new HitData { m_point = troll.transform.position, m_dir = Vector3.down };
        float before = troll.GetHealth();
        hit.m_damage.m_damage = Mathf.Max(troll.GetMaxHealth(), before) * Overkill;
        troll.Damage(hit);
        Notify.Show(Loc.T("stevethetroll_kill_done", shown), Notify.Kind.Death);
        ModLog.Info("TrollCommands: " + shown + " killed from the My trolls tab (health "
            + before.ToString("F0", CultureInfo.InvariantCulture) +
                    ", hit " + hit.m_damage.m_damage.ToString("F0", CultureInfo.InvariantCulture) + " true damage)");
        bool dieResult = hit.m_damage.m_damage > before;
        if (RuleLog.Due("TrollCommands.Die:190", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Die:190", RuleLog.StatusSeconds, $"TrollCommands.Die: returns {dieResult}");
        }

        return dieResult;
    }

    internal static bool Other(string shown)
    {
        Notify.Show(Loc.T("stevethetroll_order_other", shown), Notify.Kind.Warn);
        ModLog.Info("TrollCommands: " + shown + " is run by another client - not moved");
        return false;
    }

    /// Metres from the player to the troll (live position when loaded, else the last known one); -1 unknown.
    internal static float Distance(string id)
    {
        if (RuleLog.Due("TrollCommands.Distance", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Distance", RuleLog.StatusSeconds, $"TrollCommands.Distance(id={id})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            if (RuleLog.Due("TrollCommands.Distance:374", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollCommands.Distance:374", RuleLog.StatusSeconds,
                    $"TrollCommands.Distance: returns -1f - inputs (id={id})");
            }

            return -1f;
        }

        Character troll = TrollRegistry.FindLoaded(id);
        if (troll != null)
        {
            float distanceResult = Vector3.Distance(troll.transform.position, p.transform.position);
            if (RuleLog.Due("TrollCommands.Distance:389", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollCommands.Distance:389", RuleLog.StatusSeconds,
                    $"TrollCommands.Distance: returns {distanceResult}");
            }

            return distanceResult;
        }

        TrollInfo info = TrollRegistry.Peek().Find(t => t.Id == id);
        float distanceValue = info != null
            ? Vector3.Distance(new Vector3(info.X, info.Y, info.Z), p.transform.position)
            : -1f;
        if (RuleLog.Due("TrollCommands.Distance:404", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Distance:404", RuleLog.StatusSeconds,
                $"TrollCommands.Distance: returns {distanceValue}");
        }

        return distanceValue;
    }

    /// Plugin.Update: far trolls sent here to die are killed as soon as they are loaded. Expected outcome: how many are
    /// still pending.
    internal static int Tick()
    {
        if (PendingKill.Count == 0)
        {
            if (RuleLog.Due("TrollCommands.Tick:421", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollCommands.Tick:421", RuleLog.StatusSeconds,
                    $"TrollCommands.Tick: returns 0 (tick {Environment.TickCount})");
            }

            return 0;
        }

        var done = new List<string>();
        foreach (KeyValuePair<string, float> kv in PendingKill)
        {
            Character troll = TrollRegistry.FindLoaded(kv.Key);
            if (troll != null)
            {
                if (!troll.IsDead())
                {
                    Die(troll, Shown(kv.Key));
                }

                done.Add(kv.Key);
                continue;
            }

            if (Time.time > kv.Value)
            {
                ModLog.Warn("TrollCommands: " + Shown(kv.Key) + " was not loaded within " + PendingSeconds +
                            " s - not killed");
                done.Add(kv.Key);
            }
        }

        foreach (string id in done)
        {
            PendingKill.Remove(id);
        }

        int count = PendingKill.Count;
        if (RuleLog.Due("TrollCommands.Tick:460", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollCommands.Tick:460", RuleLog.StatusSeconds, $"TrollCommands.Tick: returns {count}");
        }

        return count;
    }
}
