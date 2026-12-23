// TrollGuard.cs - D-065 (user: "if a mob, any mob is attacking either the tamed troll or the player, ...

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     D-065 (user: "if a mob, any mob is attacking either the tamed troll or the player, instantly target that mob"):
///     once a second, on the client that owns it, a tamed troll looks for creatures within DefendRange that target its
///     owner or itself. One or a few -> it attacks the nearest of them at once (and keeps that one while it still
///     attacks).
/// </summary>
internal static partial class TrollGuard
{
    private const double MillisecondsPerSecond = 1000.0;
    private const float LogPause = 5f;

    private const float TickSeconds = 1f;
    private const float KeepRange = 70f;

    /// D-084: the troll's forced target is dropped (its counter is over / it ignores hits). Expected outcome: whether
    /// one was dropped.
    // D-171 (P9 audit): entries of destroyed trolls were never removed; past MaxForced the map starts again (a live
    // forced target is set again within a tick by Guard / Order).
    private const int MaxForced = 200;

    // Item 2: a forced target the troll cannot chase (bed no-hit zone) is released after ReleaseSeconds and not taken
    // again for IgnoreSeconds.
    private const float ReleaseSeconds = 5f;
    private const float IgnoreSeconds = 60f;

    private static readonly Action<MonsterAI, Character> SetTarget =
        AccessTools.MethodDelegate<Action<MonsterAI, Character>>(AccessTools.Method(typeof(MonsterAI), "SetTarget"));

    private static readonly AccessTools.FieldRef<MonsterAI, Character> Target =
        AccessTools.FieldRefAccess<MonsterAI, Character>("m_targetCreature");

    // D-066 (TEST-029: the target was set again 4x a second - the game's AI dropped it for its own choice / out of
    // sight): the creature the troll must fight, re-applied before each AI step (Keep) until it is dead, tamed or
    // further than KeepRange.
    private static readonly Dictionary<int, Character> Forced = new();
    private static readonly List<Character> Attackers = new();
    private static readonly Dictionary<int, float> NoChaseSince = new();

    private static readonly Dictionary<int, KeyValuePair<int, float>>
        Ignored = new(); // troll -> (creature instance id, until)

    private static float _next;
    private static float _nextDropLog;
    private static int _dropped;

    private static readonly List<KeyValuePair<Character, MonsterAI>> Mine = new();
    private static readonly List<Character> Hunters = new();

    private static int _ticks;
    private static int _chars;
    private static int _trolls;
    private static int _hunters;
    private static long _scanTicks;
    private static float _nextStats;

    /// Plugin.Update. Expected outcome: how many trolls changed their target this time.
    internal static int Tick()
    {
        int changed = 0;
        if (Time.time >= _next && ModSettings.On)
        {
            _next = Time.time + TickSeconds;
            Player me = Player.m_localPlayer;
            if (me != null)
            {
                changed = ScanAndGuard(me);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Tick:86", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Tick:86", RuleLog.StatusSeconds, $"TrollGuard.Tick: returns {changed}");
        }

        return changed;
    }

    // D-141 (performance review): ONE pass over all characters per tick finds both the owner's trolls and the creatures
    // that go for the owner; every troll then checks only that short list (it used to walk the whole character list
    // again for each troll: 7 passes x 4 a second with six trolls).
    private static int ScanAndGuard(Player me)
    {
        Mine.Clear();
        Hunters.Clear();
        TrollRage.Enemies.Clear();
        long myId = me.GetPlayerID();
        List<Character> all = Character.GetAllCharacters();
        long t0 = Stopwatch.GetTimestamp();
        foreach (Character c in all)
        {
            Sort(c, me, myId);
        }

        int changed = 0;
        foreach (KeyValuePair<Character, MonsterAI> m in Mine)
        {
            TrollRage.Watch(m.Key, me); // D-238: a hostile creature within 15 m of the troll or of the owner: rage
            if (Hunters.Count > 0 && Guard(m.Key, m.Value, me))
            {
                changed++;
            }
        }

        _ticks++;
        _chars += all.Count;
        _trolls += Mine.Count;
        _hunters += Hunters.Count;
        _scanTicks += Stopwatch.GetTimestamp() - t0;
        LogStats();
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.ScanAndGuard:126", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.ScanAndGuard:126", RuleLog.StatusSeconds,
                $"TrollGuard.ScanAndGuard: returns {changed} - {all.Count} character(s), {Mine.Count} own " +
                $"troll(s), {Hunters.Count} hunter(s)");
        }

        return changed;
    }

    /// A living character is one of the owner's trolls, a creature that goes for the owner, or another hostile one.
    private static void Sort(Character c, Player me, long myId)
    {
        if (c != null && !c.IsDead())
        {
            if (c.IsTamed())
            {
                CollectMine(c, myId);
            }
            else if (!c.IsPlayer())
            {
                CollectHostile(c, me);
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Sort", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Sort", RuleLog.StatusSeconds,
                $"TrollGuard.Sort: {Mine.Count} own troll(s), {Hunters.Count} hunter(s) so far");
        }
    }

    private static void CollectMine(Character c, long myId)
    {
        bool own = TrollTaming.IsTroll(c) && TrollTaming.Owner(c) == myId && !TrollRiding.Is(c);
        ZNetView view = own ? c.GetComponent<ZNetView>() : null;
        MonsterAI ai = own ? c.GetComponent<MonsterAI>() : null;
        if (ai != null && view != null && view.IsValid() && view.IsOwner() && c.GetComponent<TrollSlam>() == null)
        {
            Mine.Add(new KeyValuePair<Character, MonsterAI>(c, ai));
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.CollectMine", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.CollectMine", RuleLog.StatusSeconds,
                $"TrollGuard.CollectMine: {Mine.Count} own troll(s) so far, own {own}");
        }
    }

    private static void CollectHostile(Character c, Player me)
    {
        MonsterAI mai = c.GetComponent<MonsterAI>();
        if (mai != null && Target(mai) == me)
        {
            Hunters.Add(c); // D-084: creatures that go for the troll itself: TrollCounter (on its hits)
            TrollRage.Enemies.Add(c);
        }
        else if (mai != null && BaseAI.IsEnemy(c, me))
        {
            TrollRage.Enemies.Add(c); // D-238: every hostile creature may send a troll into rage
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.CollectHostile", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.CollectHostile", RuleLog.StatusSeconds,
                $"TrollGuard.CollectHostile: {Hunters.Count} hunter(s), {TrollRage.Enemies.Count} hostile so far");
        }
    }

    private static void LogStats()
    {
        if (ModLog.DebugOn && Time.time >= _nextStats)
        {
            _nextStats = Time.time + LogPause;
            ModLog.Verbose("TrollGuard: last 5 s - " + _ticks + " tick(s), avg " + (_ticks > 0 ? _chars / _ticks : 0) +
                           " character(s), " + (_ticks > 0 ? _trolls / (float)_ticks : 0).ToString("F1", CultureInfo.InvariantCulture) +
                           " own troll(s), "
                           + (_ticks > 0 ? _hunters / (float)_ticks : 0).ToString("F1", CultureInfo.InvariantCulture) +
                           " creature(s) after the owner; one pass took " +
                           (_ticks > 0 ? _scanTicks * MillisecondsPerSecond / Stopwatch.Frequency / _ticks : 0).ToString("F3", CultureInfo.InvariantCulture) +
                           " ms on average");
            _ticks = _chars = _trolls = _hunters = 0;
            _scanTicks = 0;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.LogStats", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.LogStats", RuleLog.StatusSeconds,
                $"TrollGuard.LogStats: next stats in {_nextStats - Time.time:F1} s");
        }
    }

    /// The attack key (TrollOrders) or a hit on the troll: attack this creature now. Expected outcome: whether the
    /// target was set.
    internal static bool Order(Character troll, Character creature)
    {
        MonsterAI ai = troll != null ? troll.GetComponent<MonsterAI>() : null;
        ZNetView view = troll != null ? troll.GetComponent<ZNetView>() : null;
        if (ai == null || creature == null || view == null || !view.IsValid() || !view.IsOwner())
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Order:222", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollGuard.Order:222", RuleLog.StatusSeconds,
                    $"TrollGuard.Order: returns false - inputs (troll={troll}, creature={creature})");
            }

            return false;
        }

        Trim();
        Forced[troll.GetInstanceID()] = creature;
        if (Target(ai) == creature)
        {
            Engage(troll,
                // D-176: already its target (TrollGuard got there first) is a success - the order must still end in a
                // fight
                creature);
            if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Order:241", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollGuard.Order:241", RuleLog.StatusSeconds,
                    $"TrollGuard.Order: returns true - inputs (troll={troll}, creature={creature})");
            }

            return true;
        }

        bool applied = ApplyTarget(ai, creature);
        if (applied)
        {
            Engage(troll, creature);
        }

        ModLog.Info("TrollGuard: " + TrollTaming.Tag(troll) + " ordered / hit - attacks " + creature.name + " (" +
                    Vector3.Distance(troll.transform.position, creature.transform.position).ToString("F1", CultureInfo.InvariantCulture) + " m)" +
                    (applied ? "" : " - the AI did not take the target"));
        bool orderResult = applied;
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Order:261", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Order:261", RuleLog.StatusSeconds, $"TrollGuard.Order: returns {orderResult}");
        }

        return orderResult;
    }

    /// D-176 (guard-mob-kills: a farming troll with the target set stood next to the mob and never swung; the same for
    /// an attack-key order): ONE way from "has the target" to "fights": the troll walks to the creature and swings
    /// itself (TrollChase) - D-182 (fix14 chase-push-through: an IDLE troll ordered by the attack key got the target
    /// but no chase and stood 2 m from the creature for 30 s; the game's AI never landed a hit) every own troll,
    /// farming or not (TrollFarming.Steer steps a chase for any tamed troll). Not inside the bed no-hit zone
    /// (TrollNoHit: the troll cannot swing there; the troll or the creature in the circle) and not when a chase for
    /// that creature runs already. Expected outcome: true when a chase was started.
    internal static bool Engage(Character troll, Character creature)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Engage", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Engage", RuleLog.StatusSeconds, $"TrollGuard.Engage(troll={troll}, creature={creature})");
        }

        bool valid = troll != null && creature != null && !TrollNoHit.InZone(troll.transform.position) &&
                     !TrollNoHit.InZone(creature.transform.position);
        TrollChase running = valid ? troll.GetComponent<TrollChase>() : null;
        bool engage = valid && (running == null || running.Target != creature);
        if (engage)
        {
            TrollChase.Begin(troll, creature, true);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Engage:294", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Engage:294", RuleLog.StatusSeconds,
                $"TrollGuard.Engage: returns {engage} - inputs (troll={troll}, creature={creature})");
        }

        return engage;
    }

    /// D-175 (review of the flaky guard-mob run): SetTarget can refuse in some AI states (alerted / sight) and Alert
    /// does not check anything, so a target was reported as taken that the AI never held. The field is set directly
    /// when SetTarget refuses (as Keep does before every AI step) and the result is verified. Expected outcome: true
    /// when the AI targets `target` now.
    private static bool ApplyTarget(MonsterAI ai, Character target)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.ApplyTarget", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.ApplyTarget", RuleLog.StatusSeconds, $"TrollGuard.ApplyTarget(ai={ai}, target={target})");
        }

        if (ai == null || target == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.ApplyTarget:317", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollGuard.ApplyTarget:317", RuleLog.StatusSeconds,
                    $"TrollGuard.ApplyTarget: returns false - inputs (ai={ai}, target={target})");
            }

            return false;
        }

        SetTarget(ai, target);
        if (Target(ai) != target)
        {
            Target(ai) = target;
        }

        ai.Alert();
        bool applyTarget = Target(ai) == target;
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.ApplyTarget:336", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.ApplyTarget:336", RuleLog.StatusSeconds,
                $"TrollGuard.ApplyTarget: returns {applyTarget}");
        }

        return applyTarget;
    }

    private static int Trim()
    {
        if (Forced.Count <= MaxForced)
        {
            int trim = Forced.Count;
            if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Trim:351", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollGuard.Trim:351", RuleLog.StatusSeconds, $"TrollGuard.Trim: returns {trim}");
            }

            return trim;
        }

        ModLog.Decision("TrollGuard.clearForced", "cleared",
            Forced.Count + " forced targets kept (stale entries of removed trolls), limit " + MaxForced);
        Forced.Clear();
        NoChaseSince.Clear();
        Ignored.Clear();
        int trimResult = Forced.Count;
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Trim:367", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Trim:367", RuleLog.StatusSeconds, $"TrollGuard.Trim: returns {trimResult}");
        }

        return trimResult;
    }

    /// Before each AI step of the troll (TrollFarming.Steer, owner): put the forced target back. Expected outcome: true
    /// while it has one.
    internal static bool Keep(MonsterAI ai)
    {
        Character t;
        int id = ai.GetComponent<Character>() != null ? ai.GetComponent<Character>().GetInstanceID() : 0;
        bool keep = id != 0 && Forced.TryGetValue(id, out t) && KeepTarget(ai, id, t);
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Keep:383", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Keep:383", RuleLog.StatusSeconds, $"TrollGuard.Keep: returns {keep} - inputs (ai={ai})");
        }

        return keep;
    }

    // The forced target stays while it is alive, wild, near and can be chased; the game's AI drops it sometimes and it
    // is applied again. Returns false when it was released.
    private static bool KeepTarget(MonsterAI ai, int id, Character t)
    {
        bool keep;
        if (t == null || t.IsDead() || t.IsTamed() ||
            Vector3.Distance(t.transform.position, ai.transform.position) > KeepRange)
        {
            Forced.Remove(id);
            string releasedWhy = "tamed / far";
            if (t == null)
            {
                releasedWhy = "removed";
            }
            else if (t.IsDead())
            {
                releasedWhy = "dead";
            }
            else
            {
                // nothing else to do for this case
            }

            ModLog.Decision("TrollGuard.forcedTarget", "released", TrollTaming.Tag(ai) + ": " + releasedWhy);
            keep = false;
        }
        else if (ReleaseUnchasable(ai, id, t))
        {
            keep = false;
        }
        else
        {
            Reapply(ai, t);
            keep = true;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.KeepTarget:423", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.KeepTarget:423", RuleLog.StatusSeconds,
                $"TrollGuard.KeepTarget: returns {keep} - inputs (ai={ai}, t={t})");
        }

        return keep;
    }

    // A target in the bed's no-hit zone cannot be chased: after ReleaseSeconds it is released and not taken again for a
    // while. Returns true when it was released.
    private static bool ReleaseUnchasable(MonsterAI ai, int id, Character t)
    {
        bool released = false;
        bool cannotChase = TrollNoHit.InZone(ai.transform.position) || TrollNoHit.InZone(t.transform.position);
        if (!cannotChase)
        {
            NoChaseSince.Remove(id);
        }
        else
        {
            float since;
            if (!NoChaseSince.TryGetValue(id, out since))
            {
                NoChaseSince[id] = since = Time.time;
            }

            if (GuardRules.ReleaseStuckTarget(true, Time.time - since, ReleaseSeconds))
            {
                Forced.Remove(id);
                NoChaseSince.Remove(id);
                Ignored[id] = new KeyValuePair<int, float>(t.GetInstanceID(), Time.time + IgnoreSeconds);
                Target(ai) = null;
                ModLog.Decision("TrollGuard.forcedTarget", "released (cannot chase)",
                    TrollTaming.Tag(ai) + ": " + t.name + " in the bed no-hit zone for " +
                    (Time.time - since).ToString("F0", CultureInfo.InvariantCulture) + " s, not taken again for " +
                    IgnoreSeconds.ToString("F0", CultureInfo.InvariantCulture) + " s");
                released = true;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.ReleaseUnchasable:463", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.ReleaseUnchasable:463", RuleLog.StatusSeconds,
                $"TrollGuard.ReleaseUnchasable: returns {released} - inputs (ai={ai}, t={t})");
        }

        return released;
    }
}
