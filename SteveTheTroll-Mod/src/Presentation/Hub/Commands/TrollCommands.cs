using System;
using System.Collections.Generic;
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
    private const float BehindMetres = 4f,
        SideMetres = 2f,
        PendingSeconds = 20f,
        LandingRayAbove = 3f,
        LandingRayBelow = 8f;

    private static readonly int LandingMask =
        LayerMask.GetMask("piece", "static_solid", "Default", "Default_small", "terrain");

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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Shown", 2d))
        {
            ModLog.Every("TrollCommands.Shown", 2d, $"TrollCommands.Shown(id={id})");
        }

        TrollInfo info = TrollRegistry.Peek().Find(t => t.Id == id);
        return info != null ? info.Shown(k => Loc.T(k)) : id;
    }

    /// Expected outcome: the troll now follows the player (or was brought next to the player with its follow target
    /// set).
    internal static bool Follow(string id)
    {
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Follow:51", 2d))
                {
                    ModLog.Every("TrollCommands.Follow:51", 2d,
                        $"TrollCommands.Follow: returns false (line 51) - inputs (id={id})");
                }

                return false;
            }
        }

        string shown = Shown(id);
        Character troll = TrollRegistry.FindLoaded(id);
        if (troll != null && ZNetScene.InActiveArea(troll.transform.position, p.transform.position))
        {
            MonsterAI ai = troll.GetComponent<MonsterAI>();
            if (ai == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Follow:61", 2d))
                    {
                        ModLog.Every("TrollCommands.Follow:61", 2d,
                            $"TrollCommands.Follow: returns false (line 61) - inputs (id={id})");
                    }

                    return false;
                }
            }

            ZNetView view = troll.GetComponent<ZNetView>();
            if (view == null || !view.IsOwner())
            {
                {
                    bool other = Other(shown);
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Follow:67", 2d))
                    {
                        ModLog.Every("TrollCommands.Follow:67", 2d,
                            $"TrollCommands.Follow: returns {other} (line 67)");
                    }

                    return other;
                }
            }

            ai.SetFollowTarget(p.gameObject);
            TrollFollowTimeout.Touch(troll);
            Notify.Show(Loc.T("stevethetroll_follow_now", shown), Notify.Kind.Good);
            ModLog.Info("TrollCommands: " + shown + " follows " + p.GetPlayerName() + " (near, " +
                        Vector3.Distance(troll.transform.position, p.transform.position).ToString("F0") + " m)");
            {
                bool followResult = ai.GetFollowTarget() == p.gameObject;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Follow:74", 2d))
                {
                    ModLog.Every("TrollCommands.Follow:74", 2d,
                        $"TrollCommands.Follow: returns {followResult} (line 74)");
                }

                return followResult;
            }
        }

        bool moved = Bring(id, p, shown, true);
        if (moved)
        {
            Notify.Show(Loc.T("stevethetroll_follow_brought", shown), Notify.Kind.Good);
        }

        {
            bool movedResult = moved;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Follow:83", 2d))
            {
                ModLog.Every("TrollCommands.Follow:83", 2d, $"TrollCommands.Follow: returns {movedResult} (line 83)");
            }

            return movedResult;
        }
    }

    /// Expected outcome: the troll was hit for its death now, or is on its way here to die (pending).
    internal static bool Kill(string id)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Kill", 2d))
        {
            ModLog.Every("TrollCommands.Kill", 2d, $"TrollCommands.Kill(id={id})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Kill:93", 2d))
                {
                    ModLog.Every("TrollCommands.Kill:93", 2d,
                        $"TrollCommands.Kill: returns false (line 93) - inputs (id={id})");
                }

                return false;
            }
        }

        string shown = Shown(id);
        Character troll = TrollRegistry.FindLoaded(id);
        if (troll != null)
        {
            {
                bool killResult = Die(troll, shown);
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Kill:100", 2d))
                {
                    ModLog.Every("TrollCommands.Kill:100", 2d,
                        $"TrollCommands.Kill: returns {killResult} (line 100)");
                }

                return killResult;
            }
        }

        if (!Bring(id, p, shown, false))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Kill:105", 2d))
                {
                    ModLog.Every("TrollCommands.Kill:105", 2d,
                        $"TrollCommands.Kill: returns false (line 105) - inputs (id={id})");
                }

                return false;
            }
        }

        PendingKill[id] = Time.time + PendingSeconds;
        Notify.Show(Loc.T("stevethetroll_kill_brought", shown), Notify.Kind.Death);
        {
            bool containsKey = PendingKill.ContainsKey(id);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Kill:110", 2d))
            {
                ModLog.Every("TrollCommands.Kill:110", 2d, $"TrollCommands.Kill: returns {containsKey} (line 110)");
            }

            return containsKey;
        }
    }

    private static bool Die(Character troll, string shown)
    {
        var hit = new HitData { m_point = troll.transform.position, m_dir = Vector3.down };
        float before = troll.GetHealth();
        hit.m_damage.m_damage = Mathf.Max(troll.GetMaxHealth(), before) * 10f;
        troll.Damage(hit);
        Notify.Show(Loc.T("stevethetroll_kill_done", shown), Notify.Kind.Death);
        ModLog.Info("TrollCommands: " + shown + " killed from the My trolls tab (health " + before.ToString("F0") +
                    ", hit " + hit.m_damage.m_damage.ToString("F0") + " true damage)");
        {
            bool dieResult = hit.m_damage.m_damage > before;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Die:122", 2d))
            {
                ModLog.Every("TrollCommands.Die:122", 2d, $"TrollCommands.Die: returns {dieResult} (line 122)");
            }

            return dieResult;
        }
    }

    /// A troll that is not near: its saved data is put next to the player (follow set, or nothing for a kill); a loaded
    /// one far away is moved as an object. Expected outcome: whether it was moved.
    private static bool Bring(string id, Player p, string shown, bool follow)
    {
        Vector3 spot = Spot(p);
        Character troll = TrollRegistry.FindLoaded(id);
        if (troll != null)
        {
            ZNetView view = troll.GetComponent<ZNetView>();
            if (view == null || !view.IsOwner())
            {
                {
                    bool other = Other(shown);
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Bring:136", 2d))
                    {
                        ModLog.Every("TrollCommands.Bring:136", 2d,
                            $"TrollCommands.Bring: returns {other} (line 136)");
                    }

                    return other;
                }
            }

            Vector3 was = troll.transform.position;
            troll.transform.position = spot;
            Rigidbody body = troll.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = spot;
            }

            view.GetZDO().SetPosition(spot);
            MonsterAI ai = troll.GetComponent<MonsterAI>();
            if (follow && ai != null)
            {
                ai.SetFollowTarget(p.gameObject);
                TrollFollowTimeout.Touch(troll);
            }

            TrollRegistry.MovedTo(id, spot);
            ModLog.Info("TrollCommands: " + shown + " (loaded, outside the player's area) moved from " +
                        was.ToString("F0") + " to " + spot.ToString("F1") + (follow ? ", follows" : ", to die"));
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Bring:157", 2d))
                {
                    ModLog.Every("TrollCommands.Bring:157", 2d,
                        $"TrollCommands.Bring: returns true (line 157) - inputs (id={id}, p={p}, shown={shown}, " +
                        $"follow={follow})");
                }

                return true;
            }
        }

        ZDO z = Find(id);
        if (z == null)
        {
            Notify.Show(Loc.T("stevethetroll_order_unknown"), Notify.Kind.Warn);
            ModLog.Warn("TrollCommands: no troll data with id " + id + " in this world");
            return false;
        }

        if (z.HasOwner() && !z.IsOwner())
        {
            {
                bool bring = Other(shown);
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Bring:170", 2d))
                {
                    ModLog.Every("TrollCommands.Bring:170", 2d,
                        $"TrollCommands.Bring: returns {bring} (line 170)");
                }

                return bring;
            }
        }

        Vector3 from = z.GetPosition();
        z.SetPosition(spot);
        z.Set(ZDOVars.s_follow, follow ? p.GetPlayerName() : "");
        z.Set(ZDOVars.s_patrol, !follow);
        if (!follow)
        {
            z.Set(ZDOVars.s_patrolPoint, spot);
        }

        TrollRegistry.MovedTo(id, spot);
        ModLog.Info("TrollCommands: " + shown + " (not loaded) moved from " + from.ToString("F0") + " (" +
                    Vector3.Distance(from, p.transform.position).ToString("F0") + " m) to " + spot.ToString("F1")
                    + (follow ? ", follow target '" + p.GetPlayerName() + "'" : ", to die when loaded"));
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Bring:186", 2d))
            {
                ModLog.Every("TrollCommands.Bring:186", 2d,
                    $"TrollCommands.Bring: returns true (line 186) - inputs (id={id}, p={p}, shown={shown}, " +
                    $"follow={follow})");
            }

            return true;
        }
    }

    private static bool Other(string shown)
    {
        Notify.Show(Loc.T("stevethetroll_order_other", shown), Notify.Kind.Warn);
        ModLog.Info("TrollCommands: " + shown + " is run by another client - not moved");
        return false;
    }

    /// Next to the player: a few metres behind and to the side, on the ground.
    private static Vector3 Spot(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Spot", 2d))
        {
            ModLog.Every("TrollCommands.Spot", 2d, $"TrollCommands.Spot(p={p})");
        }

        Transform t = p.transform;
        Vector3 s = t.position - t.forward * BehindMetres + t.right * SideMetres;
        float ground = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(s) : s.y;
        // user 2026-12-11: a ray from above finds a Troll Hub's top platform (a piece) that the terrain height does not
        // know about
        bool hit = Physics.Raycast(new Vector3(s.x, t.position.y + LandingRayAbove, s.z), Vector3.down,
            out RaycastHit top, LandingRayAbove + LandingRayBelow, LandingMask);
        s.y = LandingRules.StandY(hit, hit ? top.point.y : 0f, ground, t.position.y);
        {
            Vector3 spotResult = s;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Spot:204", 2d))
            {
                ModLog.Every("TrollCommands.Spot:204", 2d, $"TrollCommands.Spot: returns {spotResult} (line 204)");
            }

            return spotResult;
        }
    }

    private static ZDO Find(string id)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Find", 2d))
        {
            ModLog.Every("TrollCommands.Find", 2d, $"TrollCommands.Find(id={id})");
        }

        ZDOMan zm = ZDOMan.instance;
        if (zm == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Find:213", 2d))
                {
                    ModLog.Every("TrollCommands.Find:213", 2d,
                        $"TrollCommands.Find: returns null (line 213) - inputs (id={id})");
                }

                return null;
            }
        }

        var list = new List<ZDO>();
        int index = 0, guard = 0;
        bool scanDone;
        do
        {
            scanDone = zm.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, list, ref index);
        }
        while (!scanDone && guard++ < 10000);

        foreach (ZDO z in list)
        {
            if (z != null && z.GetString(TrollRegistry.IdKey) == id)
            {
                {
                    ZDO find = z;
                    if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Find:226", 2d))
                    {
                        ModLog.Every("TrollCommands.Find:226", 2d,
                            $"TrollCommands.Find: returns {find} (line 226)");
                    }

                    return find;
                }
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Find:230", 2d))
            {
                ModLog.Every("TrollCommands.Find:230", 2d,
                    $"TrollCommands.Find: returns null (line 230) - inputs (id={id})");
            }

            return null;
        }
    }

    /// Metres from the player to the troll (live position when loaded, else the last known one); -1 unknown.
    internal static float Distance(string id)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Distance", 2d))
        {
            ModLog.Every("TrollCommands.Distance", 2d, $"TrollCommands.Distance(id={id})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Distance:240", 2d))
                {
                    ModLog.Every("TrollCommands.Distance:240", 2d,
                        $"TrollCommands.Distance: returns -1f (line 240) - inputs (id={id})");
                }

                return -1f;
            }
        }

        Character troll = TrollRegistry.FindLoaded(id);
        if (troll != null)
        {
            {
                float distanceResult = Vector3.Distance(troll.transform.position, p.transform.position);
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Distance:246", 2d))
                {
                    ModLog.Every("TrollCommands.Distance:246", 2d,
                        $"TrollCommands.Distance: returns {distanceResult} (line 246)");
                }

                return distanceResult;
            }
        }

        TrollInfo info = TrollRegistry.Peek().Find(t => t.Id == id);
        {
            float distanceValue = info != null
                ? Vector3.Distance(new Vector3(info.X, info.Y, info.Z), p.transform.position)
                : -1f;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Distance:250", 2d))
            {
                ModLog.Every("TrollCommands.Distance:250", 2d,
                    $"TrollCommands.Distance: returns {distanceValue} (line 250)");
            }

            return distanceValue;
        }
    }

    /// Plugin.Update: far trolls sent here to die are killed as soon as they are loaded. Expected outcome: how many are
    /// still pending.
    internal static int Tick()
    {
        if (PendingKill.Count == 0)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Tick:258", 2d))
                {
                    ModLog.Every("TrollCommands.Tick:258", 2d,
                        $"TrollCommands.Tick: returns 0 (line 258) (tick {Environment.TickCount})");
                }

                return 0;
            }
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

        {
            int count = PendingKill.Count;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollCommands.Tick:289", 2d))
            {
                ModLog.Every("TrollCommands.Tick:289", 2d, $"TrollCommands.Tick: returns {count} (line 289)");
            }

            return count;
        }
    }
}
