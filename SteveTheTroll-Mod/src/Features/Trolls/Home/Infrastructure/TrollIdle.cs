using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Commands;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-062 (user: the 2-minute check "for any moment when no job was given and the backpack storages are not full"):
///     on the client that owns it, a tamed troll that is not farming, not walking to its tamer, not following and not
///     fighting, with room in its backpack, starts farming on its own after AutoFarmSeconds (its focus item first, then
///     the default priority, D-058) - with the dark-yellow message.
/// </summary>
internal static class TrollIdle
{
    private const float RetryFullSeconds = 120f;
    private const float ResumeWindowSeconds = 60f;
    private static readonly Dictionary<int, float> Since = new();

    private static readonly Dictionary<int, float>
        // D-144: a full troll is sent to the depot once per RetryFullSeconds (a full depot must not loop)
        FullTried = new();

    private static readonly Dictionary<int, float> WhySaid = new();
    private static float _next, _dueUntil;
    private static Player _player;

    private static readonly Dictionary<int, KeyValuePair<float, Vector3>> Seen = new();

    /// D-144: every own troll is watched; one that travels with no job (no farm, follow, fight, arrival) is reported by
    /// name with where it is and what it holds.
    // D-176 (fix10, depot-full-builds-new: "wanders - moved 24 m in 10 s with no job" one second after the troll had
    // walked to the depot and unloaded - the job was looked at only at the END of the window): a troll that had a job
    // at any moment of the window is not reported
    private static readonly HashSet<int> BusyInWindow = new();

    /// D-077 (TEST-032: "after I logged back in, Spencer has not gone back to farming"): for the next minute idle
    /// trolls start farming at once instead of after AutoFarmSeconds. Called when the owner wears the slippers again
    /// (TrollHome) and after a login (Tick).
    internal static void ResumeNow(string why)
    {
        _dueUntil = Time.time + ResumeWindowSeconds;
        FullTried.Clear();
        ModLog.Info("TrollIdle: " + why + " - idle own trolls start farming at once (next " +
                    ResumeWindowSeconds.ToString("0") + " s)");
    }

    /// D-160: a full troll that found no place for a depot tries again in 20 s, not after the whole RetryFullSeconds (a
    /// full depot still must not loop).
    internal static void RetrySoon(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.RetrySoon", 2d))
        {
            ModLog.Every("TrollIdle.RetrySoon", 2d, $"TrollIdle.RetrySoon(c={c})");
        }

        if (c != null)
        {
            FullTried[c.GetInstanceID()] = Time.time - RetryFullSeconds + 20f;
        }
    }

    /// Plugin.Update. Expected outcome: how many trolls were sent farming this time.
    internal static int Tick()
    {
        if (Time.time < _next || !ModSettings.On)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Tick:85", 2d))
                {
                    ModLog.Every("TrollIdle.Tick:65", 2d,
                        $"TrollIdle.Tick: returns 0 (line 85) (tick {Environment.TickCount})");
                }

                return 0;
            }
        }

        _next = Time.time + 1f;
        if (Player.m_localPlayer != _player)
        {
            _player = Player.m_localPlayer;
            if (_player != null)
            {
                ResumeNow("login of " + _player.GetPlayerName());
            }
        }

        int sent = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c.IsDead() || !c.IsTamed() || !TrollTaming.IsTroll(c))
            {
                continue;
            }

            ZNetView view = c.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner())
            {
                continue;
            }

            int id = c.GetInstanceID();
            // T-217 R1 / O6 (manual test 01:58:36: a ridden troll was reported as "wandered 14 m in 10 s with no job"):
            // a ridden troll has a job - its rider. No wander watch, no walk-back check, no automatic farm / unload
            // order while it is ridden; its idle clock starts again at the dismount
            if (RiddenGate.Refuses(c, "TrollIdle.Tick"))
            {
                Since.Remove(id);
                Seen.Remove(id);
                continue;
            }

            TrollRegistry.IdOf(c); // D-145: every own troll has its permanent id (normally given at taming)
            if (TrollReturn.Check(c, c.GetComponent<MonsterAI>()))
            {
                Since.Remove(id);
                continue;
            } // D-162: beyond the hub's reach -> walks back first

            string why = BusyReason(c);
            Watch(c, id, why == null);
            bool full = BackpackStore.IsFullCached(view.GetZDO());
            float tried;
            bool triedRecently = FullTried.TryGetValue(id, out tried) && Time.time - tried < RetryFullSeconds;
            IdleGate gate = IdleRules.Gate(why, full, triedRecently);
            if (gate != IdleGate.Continue)
            {
                Since.Remove(id);
            }

            if (gate == IdleGate.Skip)
            {
                // D-144: a FULL troll that is not sent says why (the log must show it, not guesswork)
                float said;
                if (full && why != null && (!WhySaid.TryGetValue(id, out said) || Time.time - said > 30f))
                {
                    WhySaid[id] = Time.time;
                    MonsterAI wai = c.GetComponent<MonsterAI>();
                    Character wt = wai != null ? wai.GetTargetCreature() : null;
                    // 2026-11-06 (cliff tests: "fighting" with nothing in the log - any target creature counts): name
                    // it, with its distance and whether it is dead / tamed
                    string who = why == IdleRules.FightReason && wt != null
                        ? " (target " + wt.name + ", " +
                          Vector3.Distance(wt.transform.position, c.transform.position).ToString("F0") +
                          " m away, tamed " + wt.IsTamed() + ", dead " + wt.IsDead() + ")"
                        : "";
                    ModLog.Info("TrollIdle: " + Shown(c) + " has a full backpack but is not sent to the depot: " + why +
                                who);
                }

                continue;
            }

            if (gate == IdleGate.Unload)
            {
                FullTried[id] = Time.time;
                if (TrollOrderService.Send(new UnloadCommand(c)))
                {
                    sent++;
                    ModLog.Info("TrollIdle: " + Shown(c) + " has a full backpack - walks to the depot on its own");
                    break;
                }

                continue;
            }

            float since;
            if (!Since.TryGetValue(id, out since))
            {
                Since[id] = Time.time;
                continue;
            }

            bool resume = Time.time < _dueUntil;
            // D-150: a troll that was farming when its object was re-created (far zones) goes back to work at once, it
            // does not wait AutoFarmSeconds
            bool wasFarming = view.GetZDO().GetBool(TrollFarmer.FarmingKey);
            if (!resume && !wasFarming && Time.time - since < ModSettings.AutoFarmSeconds.Value)
            {
                continue;
            }

            Since.Remove(id);
            // D-149 (user): a login / slippers-on with a PARTLY filled backpack goes straight on farming; only a FULL
            // backpack is delivered (gate above)
            string focus = TrollFocus.Normalize(view.GetZDO().GetString(TrollRegistry.FocusKey));
            string idleWhy = " had no job for " + ModSettings.AutoFarmSeconds.Value.ToString("0") + " s";
            if (resume)
            {
                idleWhy = " goes back to work (login / slippers on)";
            }
            else if (wasFarming)
            {
                idleWhy = " was farming before it was re-created - goes back to work";
            }

            ModLog.Info("TrollIdle: " + TrollTaming.Tag(c) + idleWhy +
                        " - farms on its own (focus '" + focus + "')");
            if (TrollOrderService.Send(new FarmFocusCommand(c, focus, true)))
            {
                sent++;
            }

            // D-142: Begin searches the surroundings (5 - 18 ms); one troll per tick, the others follow a second later
            // (test run 235053: 17 ms at login)
            break;
        }

        if (Since.Count > 200)
        {
            Since.Clear();
        }

        if (FullTried.Count > 200)
        {
            FullTried.Clear();
        }

        if (WhySaid.Count > 200)
        {
            WhySaid.Clear();
        }

        {
            int tickResult = sent;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Tick:242", 2d))
            {
                ModLog.Every("TrollIdle.Tick:242", 2d, $"TrollIdle.Tick: returns {tickResult} (line 242)");
            }

            return tickResult;
        }
    }

    private static string Shown(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Shown", 2d))
        {
            ModLog.Every("TrollIdle.Shown", 2d, $"TrollIdle.Shown(c={c})");
        }

        {
            string tag = TrollTaming.Tag(c);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Shown:260", 2d))
            {
                ModLog.Every("TrollIdle.Shown:260", 2d, $"TrollIdle.Shown: returns {tag} (line 260)");
            }

            return tag;
        }
    }

    private static void Watch(Character c, int id, bool noJob)
    {
        if (!noJob)
        {
            BusyInWindow.Add(id);
        }

        KeyValuePair<float, Vector3> was;
        bool first = !Seen.TryGetValue(id, out was);
        if (first)
        {
            Seen[id] = new KeyValuePair<float, Vector3>(Time.time, c.transform.position);
        }
        else if (Time.time - was.Key >= IdleRules.WanderSeconds)
        {
            Judge(c, id, noJob, was);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Watch:0", 2d))
        {
            ModLog.Every("TrollIdle.Watch:0", 2d,
                $"TrollIdle.Watch: first {first} - inputs (c={c}, id={id}, noJob={noJob})");
        }
    }

    // The window since the last look is over: judges whether the troll wandered with no job, and starts the next one.
    private static void Judge(Character c, int id, bool noJob, KeyValuePair<float, Vector3> was)
    {
        float dt = Time.time - was.Key;
        Vector3 d = c.transform.position - was.Value;
        d.y = 0f;
        Seen[id] = new KeyValuePair<float, Vector3>(Time.time, c.transform.position);
        bool busyInWindow = BusyInWindow.Remove(id);
        if (Seen.Count > 200)
        {
            Seen.Clear();
            BusyInWindow.Clear();
        }

        bool wanders = IdleRules.Wanders(!noJob || busyInWindow, d.magnitude, dt);
        if (wanders)
        {
            ZDO z = c.GetComponent<ZNetView>() != null ? c.GetComponent<ZNetView>().GetZDO() : null;
            bool hasPatrol = z != null && z.GetBool(ZDOVars.s_patrol);
            ModLog.Warn("TrollIdle: " + Shown(c) + " wanders - moved " + d.magnitude.ToString("F0") + " m in " +
                        dt.ToString("F0") + " s with no job (at " + c.transform.position.ToString("F0")
                        + ", patrol point " + (hasPatrol ? "set" : "none") + ", slippers " + TrollHome.OwnerWears(c) +
                        ")");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Judge:0", 2d))
        {
            ModLog.Every("TrollIdle.Judge:0", 2d, $"TrollIdle.Judge: wanders {wanders}, moved {d.magnitude:F1} m in {dt:F0} s");
        }
    }

    // A job: farming, walking to its tamer, following, fighting. (A full backpack is not busy: it gets the depot job,
    // see Tick.)
    private static string BusyReason(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.BusyReason", 2d))
        {
            ModLog.Every("TrollIdle.BusyReason", 2d, $"TrollIdle.BusyReason(c={c})");
        }

        MonsterAI ai = c.GetComponent<MonsterAI>();
        if (ai == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.BusyReason:339", 2d))
                {
                    ModLog.Every("TrollIdle.BusyReason:257", 2d,
                        $"TrollIdle.BusyReason: returns \"no MonsterAI\" (line 339) - inputs (c={c})");
                }

                return "no MonsterAI";
            }
        }

        TrollFarmer farmer = c.GetComponent<TrollFarmer>();
        // D-172: the order is game-free (IdleRules.BusyReason) - no slippers is asked BEFORE the farm job (D-149)
        return IdleRules.BusyReason(farmer != null, farmer != null && farmer.Unloading,
            c.GetComponent<TrollArrival>() != null, TrollHome.OwnerWears(c), ai.GetFollowTarget() != null,
            ai.GetTargetCreature() != null);
    }
}
