// TrollIdle.cs - D-062 (user: the 2-minute check "for any moment when no job was given and the backpack ...

using System.Collections.Generic;
using System.Globalization;
using System;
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
///     on the client that owns it, a tamed troll that is not farming, walking to its tamer, following or fighting, with
///     room in its backpack, starts farming after AutoFarmSeconds (focus item first, then D-058) - dark-yellow message.
/// </summary>
internal static class TrollIdle
{
    private const int MostRemembered = 200;
    private const float RetryAgainSeconds = 20f;

    private const float RetryFullSeconds = 120f;
    private const float ResumeWindowSeconds = 60f;
    private static readonly Dictionary<int, float> Since = new();

    private static readonly Dictionary<int, float>
        // D-144: a full troll is sent to the depot once per RetryFullSeconds (a full depot must not loop)
        FullTried = new();

    private static readonly Dictionary<int, float> WhySaid = new();
    private static float _next;
    private static float _dueUntil;
    private static Player _player;

    private static readonly Dictionary<int, KeyValuePair<float, Vector3>> Seen = new();

    /// D-144: every own troll is watched; one that travels with no job (no farm, follow, fight, arrival) is reported by
    /// name with where it is and what it holds.
    // D-176 (fix10, depot-full-builds-new: "wanders" right after unloading - the job was looked at only at the END of
    // the window): a troll that had a job at any moment of the window is not reported
    private static readonly HashSet<int> BusyInWindow = new();

    /// <summary>
    ///     For the lab: ends the farm-at-once window, so a test troll stays put. Expected outcome: the seconds left.
    /// </summary>
    internal static float CancelResume()
    {
        float left = Math.Max(0f, _dueUntil - Time.time);
        _dueUntil = 0f;
        ModLog.Info($"TrollIdle.CancelResume: the farm-at-once window ends ({left:F0} s were left)");
        return left;
    }

    /// D-077 (TEST-032: "after I logged back in, Spencer has not gone back to farming"): for the next minute idle
    /// trolls farm at once, not after AutoFarmSeconds. Called when the owner wears the slippers again (TrollHome) and
    /// after a login.
    internal static void ResumeNow(string why)
    {
        _dueUntil = Time.time + ResumeWindowSeconds;
        FullTried.Clear();
        ModLog.Info("TrollIdle: " + why + " - idle own trolls start farming at once (next " +
                    ResumeWindowSeconds.ToString("0", CultureInfo.InvariantCulture) + " s)");
    }

    /// D-160: a full troll that found no place for a depot tries again in 20 s, not after the whole RetryFullSeconds (a
    /// full depot still must not loop).
    internal static void RetrySoon(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.RetrySoon", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.RetrySoon", RuleLog.StatusSeconds, $"TrollIdle.RetrySoon(c={c})");
        }

        if (c != null)
        {
            FullTried[c.GetInstanceID()] = Time.time - RetryFullSeconds + RetryAgainSeconds;
        }
    }

    /// Plugin.Update. Expected outcome: how many trolls were sent farming this time.
    internal static int Tick()
    {
        int sent = 0;
        if (Time.time >= _next && ModSettings.On)
        {
            _next = Time.time + 1f;
            NoteLogin();
            sent = VisitAll();
            TrimCaches();
        }

        int tickResult = sent;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Tick:91", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.Tick:91", RuleLog.StatusSeconds, $"TrollIdle.Tick: returns {tickResult}");
        }

        return tickResult;
    }

    // A new local player (login) opens the resume window.
    private static void NoteLogin()
    {
        bool changed = Player.m_localPlayer != _player;
        if (changed)
        {
            _player = Player.m_localPlayer;
            if (_player != null)
            {
                ResumeNow("login of " + _player.GetPlayerName());
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.NoteLogin:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.NoteLogin:0", RuleLog.StatusSeconds, $"TrollIdle.NoteLogin: changed {changed}");
        }
    }

    // Looks at every own troll; stops after the first one that was sent (one per tick, D-142). Returns how many were
    // sent.
    private static int VisitAll()
    {
        int sent = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            ZNetView view = OwnTrollView(c);
            if (view == null)
            {
                continue;
            }

            bool sentOne;
            bool stop = Visit(c, view, out sentOne);
            if (sentOne)
            {
                sent++;
            }

            if (stop)
            {
                break;
            }
        }

        int visitResult = sent;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.VisitAll:144", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.VisitAll:144", RuleLog.StatusSeconds, $"TrollIdle.VisitAll: returns {visitResult}");
        }

        return visitResult;
    }

    // The view of a living tamed troll this client owns, otherwise null.
    private static ZNetView OwnTrollView(Character c)
    {
        ZNetView view = null;
        if (c != null && !c.IsDead() && c.IsTamed() && TrollTaming.IsTroll(c))
        {
            ZNetView own = c.GetComponent<ZNetView>();
            if (own != null && own.IsValid() && own.IsOwner())
            {
                view = own;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.OwnTrollView:165", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.OwnTrollView:165", RuleLog.StatusSeconds,
                $"TrollIdle.OwnTrollView: returns {(view != null ? "view" : "null")}");
        }

        return view;
    }

    // One own troll. Returns true when the loop must stop here; sentOne tells whether an order was sent.
    private static bool Visit(Character c, ZNetView view, out bool sentOne)
    {
        sentOne = false;
        bool stop = false;
        int id = c.GetInstanceID();
        // T-217 R1 / O6 (manual test 01:58:36: a ridden troll was reported as "wandered 14 m in 10 s with no job"): a
        // ridden troll has a job - its rider. No wander watch, no walk-back check, no automatic farm / unload order
        // while it is ridden; its idle clock starts again at the dismount
        if (RiddenGate.Refuses(c, "TrollIdle.Tick"))
        {
            Since.Remove(id);
            Seen.Remove(id);
        }
        else
        {
            TrollRegistry.IdOf(c); // D-145: every own troll has its permanent id (normally given at taming)
            if (TrollReturn.Check(c, c.GetComponent<MonsterAI>()))
            {
                Since.Remove(id); // D-162: beyond the hub's reach -> walks back first
            }
            else
            {
                stop = Decide(c, view, id, out sentOne);
            }
        }

        bool visitStop = stop;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Visit:201", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.Visit:201", RuleLog.StatusSeconds,
                $"TrollIdle.Visit: returns {visitStop} - sentOne {sentOne}");
        }

        return visitStop;
    }

    // The idle gate of one troll: skip (busy), unload (full backpack) or go on to the idle clock.
    private static bool Decide(Character c, ZNetView view, int id, out bool sentOne)
    {
        sentOne = false;
        bool stop = false;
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
            SaySkipped(c, id, why, full);
        }
        else if (gate == IdleGate.Unload)
        {
            sentOne = SendUnload(c, id);
            stop = sentOne;
        }
        else
        {
            stop = StartFarm(c, view, id, out sentOne);
        }

        bool decideStop = stop;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Decide:240", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.Decide:240", RuleLog.StatusSeconds,
                $"TrollIdle.Decide: returns {decideStop} - gate {gate}, sentOne {sentOne}");
        }

        return decideStop;
    }

    // D-144: a FULL troll that is not sent says why (the log must show it, not guesswork), at most every 30 s.
    private static void SaySkipped(Character c, int id, string why, bool full)
    {
        float said;
        bool say = full && why != null && (!WhySaid.TryGetValue(id, out said) || Time.time - said > 30f);
        if (say)
        {
            WhySaid[id] = Time.time;
            ModLog.Info("TrollIdle: " + Shown(c) + " has a full backpack but is not sent to the depot: " + why +
                        TargetNote(c, why));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.SaySkipped:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.SaySkipped:0", RuleLog.StatusSeconds, $"TrollIdle.SaySkipped: said {say}, why {why}, full {full}");
        }
    }

    // 2026-11-06 (cliff tests: "fighting" with nothing in the log - any target creature counts): name it, with its
    // distance and whether it is dead / tamed.
    private static string TargetNote(Character c, string why)
    {
        string note = "";
        MonsterAI wai = c.GetComponent<MonsterAI>();
        Character wt = wai != null ? wai.GetTargetCreature() : null;
        if (why == IdleRules.FightReason && wt != null)
        {
            note = " (target " + wt.name + ", " +
                   Vector3.Distance(wt.transform.position, c.transform.position).ToString("F0", CultureInfo.InvariantCulture) +
                   " m away, tamed " + wt.IsTamed() + ", dead " + wt.IsDead() + ")";
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.TargetNote:280", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.TargetNote:280", RuleLog.StatusSeconds, $"TrollIdle.TargetNote: returns \"{note}\"");
        }

        return note;
    }

    // A full backpack: walks to the depot on its own (once per RetryFullSeconds). Returns whether the order was sent.
    private static bool SendUnload(Character c, int id)
    {
        FullTried[id] = Time.time;
        bool ok = TrollOrderService.Send(new UnloadCommand(c));
        if (ok)
        {
            ModLog.Info("TrollIdle: " + Shown(c) + " has a full backpack - walks to the depot on its own");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.SendUnload:298", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.SendUnload:298", RuleLog.StatusSeconds, $"TrollIdle.SendUnload: returns {ok}");
        }

        return ok;
    }

    // The idle clock of a troll with a free backpack. Returns true when the loop must stop (an order was tried).
    private static bool StartFarm(Character c, ZNetView view, int id, out bool sentOne)
    {
        sentOne = false;
        bool stop = false;
        float since;
        if (!Since.TryGetValue(id, out since))
        {
            Since[id] = Time.time;
        }
        else
        {
            bool resume = Time.time < _dueUntil;
            // D-150: a troll that was farming when its object was re-created (far zones) goes back to work at once, it
            // does not wait AutoFarmSeconds
            bool wasFarming = view.GetZDO().GetBool(TrollFarmer.FarmingKey);
            if (resume || wasFarming || Time.time - since >= ModSettings.AutoFarmSeconds.Value)
            {
                Since.Remove(id);
                sentOne = SendFarm(c, view, resume, wasFarming);
                // D-142: Begin searches the surroundings (5 - 18 ms); one troll per tick, the others follow a second
                // later (test run 235053: 17 ms at login)
                stop = true;
            }
        }

        bool farmStop = stop;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.StartFarm:333", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.StartFarm:333", RuleLog.StatusSeconds,
                $"TrollIdle.StartFarm: returns {farmStop} - sentOne {sentOne}");
        }

        return farmStop;
    }

    // D-149 (user): a login / slippers-on with a PARTLY filled backpack goes straight on farming; only a FULL backpack
    // is delivered (gate in Decide). Returns whether the order was sent.
    private static bool SendFarm(Character c, ZNetView view, bool resume, bool wasFarming)
    {
        string focus = TrollFocus.Normalize(view.GetZDO().GetString(TrollRegistry.FocusKey));
        string idleWhy = IdleWhy(resume, wasFarming);
        ModLog.Info("TrollIdle: " + TrollTaming.Tag(c) + idleWhy + " - farms on its own (focus '" + focus + "')");
        bool ok = TrollOrderService.Send(new FarmFocusCommand(c, focus, true));
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.SendFarm:349", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.SendFarm:349", RuleLog.StatusSeconds, $"TrollIdle.SendFarm: returns {ok}");
        }

        return ok;
    }

    // Why the troll starts farming, for the log.
    private static string IdleWhy(bool resume, bool wasFarming)
    {
        string text = " had no job for " + ModSettings.AutoFarmSeconds.Value.ToString("0", CultureInfo.InvariantCulture) + " s";
        if (resume)
        {
            text = " goes back to work (login / slippers on)";
        }
        else if (wasFarming)
        {
            text = " was farming before it was re-created - goes back to work";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.IdleWhy:370", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.IdleWhy:370", RuleLog.StatusSeconds, $"TrollIdle.IdleWhy: returns \"{text}\"");
        }

        return text;
    }

    // The caches never grow without bound.
    private static void TrimCaches()
    {
        if (Since.Count > MostRemembered)
        {
            Since.Clear();
        }

        if (FullTried.Count > MostRemembered)
        {
            FullTried.Clear();
        }

        if (WhySaid.Count > MostRemembered)
        {
            WhySaid.Clear();
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.TrimCaches:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.TrimCaches:0", RuleLog.StatusSeconds,
                $"TrollIdle.TrimCaches: since {Since.Count}, fullTried {FullTried.Count}, whySaid {WhySaid.Count}");
        }
    }

    private static string Shown(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Shown", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.Shown", RuleLog.StatusSeconds, $"TrollIdle.Shown(c={c})");
        }

        string tag = TrollTaming.Tag(c);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Shown:411", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.Shown:411", RuleLog.StatusSeconds, $"TrollIdle.Shown: returns {tag}");
        }

        return tag;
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
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Watch:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.Watch:0", RuleLog.StatusSeconds,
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
        if (Seen.Count > MostRemembered)
        {
            Seen.Clear();
            BusyInWindow.Clear();
        }

        bool wanders = IdleRules.Wanders(!noJob || busyInWindow, d.magnitude, dt);
        if (wanders)
        {
            ZDO z = c.GetComponent<ZNetView>() != null ? c.GetComponent<ZNetView>().GetZDO() : null;
            bool hasPatrol = z != null && z.GetBool(ZDOVars.s_patrol);
            ModLog.Warn("TrollIdle: " + Shown(c) + " wanders - moved " + d.magnitude.ToString("F0", CultureInfo.InvariantCulture) + " m in " +
                        dt.ToString("F0", CultureInfo.InvariantCulture) + " s with no job (at " + c.transform.position.ToString("F0", CultureInfo.InvariantCulture)
                        + ", patrol point " + (hasPatrol ? "set" : "none") + ", slippers " + TrollHome.OwnerWears(c) +
                        ")");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.Judge:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.Judge:0", RuleLog.StatusSeconds,
                $"TrollIdle.Judge: wanders {wanders}, moved {d.magnitude:F1} m in {dt:F0} s");
        }
    }

    // A job: farming, walking to its tamer, following, fighting. (A full backpack is not busy: it gets the depot job,
    // see Tick.)
    private static string BusyReason(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.BusyReason", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollIdle.BusyReason", RuleLog.StatusSeconds, $"TrollIdle.BusyReason(c={c})");
        }

        MonsterAI ai = c.GetComponent<MonsterAI>();
        if (ai == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollIdle.BusyReason:490", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollIdle.BusyReason:257", RuleLog.StatusSeconds,
                    $"TrollIdle.BusyReason: returns \"no MonsterAI\" - inputs (c={c})");
            }

            return "no MonsterAI";
        }

        TrollFarmer farmer = c.GetComponent<TrollFarmer>();
        // D-172: the order is game-free (IdleRules.BusyReason) - no slippers is asked BEFORE the farm job (D-149)
        return IdleRules.BusyReason(farmer != null, farmer != null && farmer.Unloading,
            c.GetComponent<TrollArrival>() != null, TrollHome.OwnerWears(c), ai.GetFollowTarget() != null,
            ai.GetTargetCreature() != null);
    }
}
