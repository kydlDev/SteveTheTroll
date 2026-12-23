// TrollHome.cs - T-008e (D-038 / D-065, user: "slippers off or logout -> the troll waits at the bed, ...

using System.Collections.Generic;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     T-008e (D-038 / D-065, user: "slippers off or logout -> the troll waits at the bed, but defends during a raid"):
///     while its owner does not wear the slippers, an own tamed troll stops following / farming, walks to the owner's
///     bed and waits there (an E follow order is undone; no auto-farming). It defends the owner only during a raid
///     (TrollGuard / TrollDefend); it always fights back when hit. On logout every own loaded tamed troll is put at the
///     bed at once (nothing can walk after the player has left).
/// </summary>
internal static class TrollHome
{
    private static readonly Action<BaseAI, Vector3> SetPatrolAt =
        AccessTools.MethodDelegate<Action<BaseAI, Vector3>>(AccessTools.Method(typeof(BaseAI), "SetPatrolPoint",
            new[] { typeof(Vector3) }));

    private static readonly HashSet<int> Sent = new();
    private static float _next;
    private static bool _wore = true;

    internal static readonly HashSet<ZDOID> Done = new();

    /// The owner wears the slippers (no owner online here -> true: nothing to decide on this client).
    internal static bool OwnerWears(Character troll)
    {
        if (RuleLog.Due("TrollHome.OwnerWears", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome.OwnerWears", RuleLog.StatusSeconds, $"TrollHome.OwnerWears(troll={troll})");
        }

        Player p = Player.m_localPlayer;
        if (p == null || TrollTaming.Owner(troll) != p.GetPlayerID())
        {
            if (RuleLog.Due("TrollHome.OwnerWears:56", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollHome.OwnerWears:56", RuleLog.StatusSeconds,
                    $"TrollHome.OwnerWears: returns true - inputs (troll={troll})");
            }

            return true;
        }

        bool ownerWears = TrollTaming.Wears(p);
        if (RuleLog.Due("TrollHome.OwnerWears:67", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome.OwnerWears:67", RuleLog.StatusSeconds,
                $"TrollHome.OwnerWears: returns {ownerWears}");
        }

        return ownerWears;
    }

    /// A raid (the game's random event) is running. Expected outcome: true during a raid.
    internal static bool Raid()
    {
        if (RuleLog.Due("TrollHome.Raid", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome.Raid", RuleLog.StatusSeconds,
                $"TrollHome.Raid: entered (tick {Environment.TickCount})");
        }

        bool haveActiveEvent = RandEventSystem.HaveActiveEvent();
        if (RuleLog.Due("TrollHome.Raid:86", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome.Raid:86", RuleLog.StatusSeconds, $"TrollHome.Raid: returns {haveActiveEvent}");
        }

        return haveActiveEvent;
    }

    /// Plugin.Update, once a second. Expected outcome: how many trolls were sent to the bed this time.
    internal static int Tick()
    {
        int result = 0;
        Player p = Player.m_localPlayer;
        if (Time.time >= _next && ModSettings.On)
        {
            _next = Time.time + 1f;
            if (p != null)
            {
                bool wears = TrollTaming.Wears(p);
                NoteWears(p, wears);
                result = wears ? 0 : SendAll(p);
            }
        }

        if (RuleLog.Due("TrollHome.Tick:111", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome.Tick:111", RuleLog.StatusSeconds,
                $"TrollHome.Tick: returns {result} (tick {Environment.TickCount})");
        }

        return result;
    }

    // Says when the player puts the slippers on or takes them off. Returns 0 (and forgets the sent trolls) while they
    // are on; else 0 as well - the number is only there so the callers can chain: SendAll gets it as `wore`.
    private static void NoteWears(Player p, bool wears)
    {
        if (wears != _wore)
        {
            _wore = wears;
            ModLog.Info("TrollHome: " + p.GetPlayerName() + (wears
                ? " wears the slippers again - trolls work as usual"
                : " took the slippers off - own trolls go to the bed"));
            if (wears)
            {
                TrollIdle.ResumeNow("slippers on again");
            }
        }

        if (wears)
        {
            Sent.Clear();
        }

        if (RuleLog.Due("TrollHome.NoteWears:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome.NoteWears:0", RuleLog.StatusSeconds,
                $"TrollHome.NoteWears: done - inputs (p={p}, wears={wears})");
        }
    }

    // Sends every own loaded troll home (without slippers). Returns how many were sent now.
    private static int SendAll(Player p)
    {
        int sent = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            bool own = TrollIs.TamedBy(c, p.GetPlayerID());
            if (own && SendOne(c))
            {
                sent++;
            }
        }

        if (RuleLog.Due("TrollHome.SendAll:160", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHome.SendAll:160", RuleLog.StatusSeconds,
                $"TrollHome.SendAll: returns {sent} - inputs (p={p})");
        }

        return sent;
    }

    // One own troll that this game owns: sent home once; a troll that was told to follow without slippers goes again.
    private static bool SendOne(Character c)
    {
        bool sentNow = false;
        ZNetView view = c.GetComponent<ZNetView>();
        MonsterAI ai = c.GetComponent<MonsterAI>();
        if (ai != null && view != null && view.IsValid() && view.IsOwner())
        {
            int id = c.GetInstanceID();
            bool again = Sent.Contains(id) && ai.GetFollowTarget() != null;
            if (again)
            {
                TrollTaming.StopFollow(ai);
                ModLog.Info("TrollHome: " + TrollTaming.Tag(c) +
                            " was told to follow without slippers - goes back to the bed");
                Sent.Remove(id);
            }

            if (again || !Sent.Contains(id))
            {
                Sent.Add(id);
                TrollTaming.StopFollow(ai);
                if (TrollOrderService.Send(new SendHomeCommand(c)))
                {
                    sentNow = true;
                    Notify.Show(Loc.T("stevethetroll_home_noslippers", TrollOrders.Shown(c)), Notify.Kind.Good);
                }
            }
        }

        return RuleLog.Decision("TrollHome.SendOne:198", sentNow);
    }

    // Harmony hook: src/Integrations/Harmony/TrollsHomePatches.cs, TrollHome_Logout (MIGRATION_DECISIONS A5)
    internal static class Logout
    {
        internal static void Prefix()
        {
            Player p = Player.m_localPlayer;
            PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
            bool hasBed = profile != null && profile.HaveCustomSpawnPoint();
            if (p != null && (hasBed || ModSettings.HubsOn))
            {
                Vector3 bed = hasBed ? profile.GetCustomSpawnPoint() : Vector3.zero;
                int moved = MoveTrolls(p, bed, hasBed);
                TrollRelocation.Unloaded(p.GetPlayerID(), bed, hasBed, moved);
                Done.Clear();
            }

            if (RuleLog.Due("Logout.Prefix:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Logout.Prefix:0", RuleLog.StatusSeconds,
                    $"Logout.Prefix: done - hasBed {hasBed} (tick {Environment.TickCount})");
            }
        }

        // Puts every own loaded troll near its hub or the bed. Returns how many were moved.
        private static int MoveTrolls(Player p, Vector3 bed, bool hasBed)
        {
            int moved = 0;
            foreach (Character c in Character.GetAllCharacters())
            {
                bool own = TrollIs.TamedBy(c, p.GetPlayerID());
                if (own && MoveOne(c, bed, hasBed, moved))
                {
                    moved++;
                }
            }

            if (RuleLog.Due("Logout.MoveTrolls:341", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Logout.MoveTrolls:341", RuleLog.StatusSeconds,
                    $"Logout.MoveTrolls: returns {moved} - inputs (bed={bed}, hasBed={hasBed})");
            }

            return moved;
        }

        // Moves one troll that this game owns: its farmer stops, it stands 15 m out from the hub or the bed.
        private static bool MoveOne(Character c, Vector3 bed, bool hasBed, int index)
        {
            bool moved = false;
            ZNetView view = c.GetComponent<ZNetView>();
            MonsterAI ai = c.GetComponent<MonsterAI>();
            if (ai != null && view != null && view.IsValid() && view.IsOwner())
            {
                TrollFarmer f = c.GetComponent<TrollFarmer>();
                if (f != null)
                {
                    Object.Destroy(f);
                }

                Vector3 anchor;
                if (HubRegistry.Anchor(c, bed, out anchor) || hasBed) // D-135: Troll Hub first, else the bed
                {
                    Teleport(c, ai, view, TrollHomeSpot.Spot(anchor, index), bed); // D-097: 15 m out, not in the house
                    moved = true;
                }
            }

            if (RuleLog.Due("Logout.MoveOne:371", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Logout.MoveOne:371", RuleLog.StatusSeconds,
                    $"Logout.MoveOne: returns {moved} - inputs (c={c}, index={index})");
            }

            return moved;
        }

        private static void Teleport(Character c, MonsterAI ai, ZNetView view, Vector3 spot, Vector3 bed)
        {
            TrollTaming.StopFollow(ai);
            c.transform.position = spot;
            Rigidbody body = c.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = spot;
            }

            view.GetZDO().SetPosition(spot);
            if (SetPatrolAt != null)
            {
                SetPatrolAt(ai, spot);
            }

            ModLog.Info("TrollHome: logout - " + TrollTaming.Tag(c) + " put near the bed at " +
                        spot.ToString("F1", CultureInfo.InvariantCulture) + " ("
                            + Vector3.Distance(spot, bed).ToString("F0", CultureInfo.InvariantCulture) + " m)");
            ZDO z = view.GetZDO();
            if (z != null)
            {
                Done.Add(z.m_uid);
            }

            if (RuleLog.Due("Logout.Teleport:0", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Logout.Teleport:0", RuleLog.StatusSeconds,
                    $"Logout.Teleport: done - inputs (c={c}, spot={spot})");
            }
        }
    }
}
