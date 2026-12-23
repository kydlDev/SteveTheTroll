// TrollDefend.cs - D-042: when a player is hit by a creature, that player's own tamed trolls within ...

using System.Collections.Generic;
using System.Globalization;
using System;
using HarmonyLib;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Application;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Combat.Execution;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     D-042: when a player is hit by a creature, that player's own tamed trolls within DefendRange drop follow / farm
///     and attack the attacker (MonsterAI: a target creature wins over the follow target in UpdateAI). Runs where the
///     player is damaged (the
///     player's own client);
///     a troll is steered only by the client that owns its ZDO (logged when it is another one).
/// </summary>
internal static class TrollDefend
{
    private const float WarnEverySeconds = 10f;

    private static readonly Action<MonsterAI, Character> SetTarget =
        AccessTools.MethodDelegate<Action<MonsterAI, Character>>(AccessTools.Method(typeof(MonsterAI), "SetTarget"));

    private static readonly List<Character> Near = new();

    private static readonly Dictionary<string, float> LastWarn = new();

    private static readonly DefencePipeline Defence = new();
    private static readonly CombatExecutor Executor = new(ForceCurrent, SetCurrent);
    private static Character _troll;
    private static Character _attacker;
    private static MonsterAI _ai;

    /// In-game test Startup_TamingReflection: runs this class's reflection lookup. Expected outcome: whether it was
    /// found.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollDefend.SelfCheck: entered (tick {Environment.TickCount})");
        }

        bool selfCheck = SetTarget != null;
        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.SelfCheck:59", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend.SelfCheck:59", RuleLog.StatusSeconds,
                $"TrollDefend.SelfCheck: returns {selfCheck}");
        }

        return selfCheck;
    }

    /// D-048: "X is under attack. Attacking back." (red, left), at most every WarnEverySeconds per name. Expected
    /// outcome: whether shown.
    internal static bool UnderAttack(string who)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.UnderAttack", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend.UnderAttack", RuleLog.StatusSeconds, $"TrollDefend.UnderAttack(who={who})");
        }

        float last;
        if (LastWarn.TryGetValue(who, out last) && Time.time - last < WarnEverySeconds)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.UnderAttack:82", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollDefend.UnderAttack:82", RuleLog.StatusSeconds,
                    $"TrollDefend.UnderAttack: returns false - inputs (who={who})");
            }

            return false;
        }

        LastWarn[who] = Time.time;
        bool show = Notify.Show(Loc.T("stevethetroll_under_attack", who), Notify.Kind.Attack);
        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.UnderAttack:95", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend.UnderAttack:95", RuleLog.StatusSeconds,
                $"TrollDefend.UnderAttack: returns {show}");
        }

        return show;
    }

    private static bool ForceCurrent()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollDefend.ForceCurrent: entered (tick {Environment.TickCount})");
        }

        bool order = TrollGuard.Order(_troll, _attacker);
        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.ForceCurrent:114", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend.ForceCurrent:114", RuleLog.StatusSeconds,
                $"TrollDefend.ForceCurrent: returns {order}");
        }

        return order;
    }

    private static void SetCurrent()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollDefend.SetCurrent: entered (tick {Environment.TickCount})");
        }

        SetTarget(_ai, _attacker);
        _ai.Alert();
    }

    /// Expected outcome: returns how many trolls now target the attacker.
    internal static int Defend(Player owner, Character attacker)
    {
        int set = 0;
        if (!TrollTaming.Wears(owner) && !TrollHome.Raid())
        {
            ModLog.Verbose("TrollDefend: " + owner.GetPlayerName() +
                           " has no slippers on and there is no raid - trolls stay at the bed");
        }
        else
        {
            set = Rally(owner, attacker);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.Defend:149", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend.Defend:149", RuleLog.StatusSeconds,
                $"TrollDefend.Defend: returns {set} - inputs (owner={owner}, attacker={attacker})");
        }

        return set;
    }

    // Sends the owner's loaded tamed trolls at the attacker. Expected outcome: how many defend.
    private static int Rally(Player owner, Character attacker)
    {
        long id = owner.GetPlayerID();
        Near.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && !c.IsDead() && TamedTrollStats.IsTamedTroll(c) && TrollTaming.Owner(c) == id)
            {
                Near.Add(c);
            }
        }

        int set = 0;
        bool wears = TrollTaming.Wears(owner);
        bool raid = !wears && TrollHome.Raid();
        foreach (Character troll in Near)
        {
            if (Attack(troll, owner, attacker, wears, raid))
            {
                set++;
            }
        }

        ModLog.Verbose("TrollDefend: " + Near.Count + " own tamed troll(s) loaded, " + set + " defending");
        if (set > 0 && owner == Player.m_localPlayer)
        {
            UnderAttack(owner.GetPlayerName());
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.Rally:186", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend.Rally:186", RuleLog.StatusSeconds,
                $"TrollDefend.Rally: returns {set} - inputs (owner={owner})");
        }

        return set;
    }

    // One troll attacks the attacker when the pipeline allows it. Expected outcome: true when it was sent.
    private static bool Attack(Character troll, Player owner, Character attacker, bool wears, bool raid)
    {
        float d = Vector3.Distance(troll.transform.position, owner.transform.position);
        ZNetView view = troll.GetComponent<ZNetView>();
        MonsterAI ai = troll.GetComponent<MonsterAI>();
        // D-175 (Architecture V2, P5): DefencePipeline decides (slippers / raid, range, owner), CombatExecutor performs
        // (owner-gated): the attacker becomes the troll's FORCED target (D-082: TrollGuard.Keep puts it back before
        // every AI step), else the game's SetTarget + Alert
        OperationResponse<bool> decision = Defence.Evaluate(new DefenceInput(
            ai != null && view != null && view.IsValid() && view.IsOwner(), wears, raid, d,
            ModSettings.DefendRange.Value));
        bool sent = false;
        if (decision.IsSuccess)
        {
            _troll = troll;
            _ai = ai;
            _attacker = attacker;
            OperationResponse<string> done = Executor.Attack(new ViewOwner(view));
            _troll = null;
            _ai = null;
            _attacker = null;
            sent = done.IsSuccess;
            if (sent)
            {
                ModLog.Info("TrollDefend: " + owner.GetPlayerName() + " hit by " + attacker.name + " - " +
                            TrollTaming.Tag(troll) + " (" + d.ToString("F1", CultureInfo.InvariantCulture) + " m) attacks it (" + done.Value + ")");
            }
        }
        else
        {
            ModLog.Verbose("TrollDefend: " + TrollTaming.Tag(troll) + " (" + d.ToString("F1", CultureInfo.InvariantCulture) + " m from " +
                           owner.GetPlayerName() + ") does not defend - " + decision.Reason);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollDefend.Attack:229", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDefend.Attack:229", RuleLog.StatusSeconds,
                $"TrollDefend.Attack: returns {sent} - inputs (troll={troll})");
        }

        return sent;
    }

    // Harmony hook: src/Integrations/Harmony/TrollsCombatPatches.cs, TrollDefend_PlayerHit (MIGRATION_DECISIONS A5)
    internal static class PlayerHit
    {
        internal static void Postfix(Character __instance, HitData hit)
        {
            if (RuleLog.IsOn() && RuleLog.Due("PlayerHit.Postfix", RuleLog.StatusSeconds))
            {
                RuleLog.Every("PlayerHit.Postfix", RuleLog.StatusSeconds, $"PlayerHit.Postfix(__instance={__instance}, hit={hit})");
            }

            var player = __instance as Player;
            if (player == null || hit == null || !ModSettings.On)
            {
                if (RuleLog.IsOn() && RuleLog.Due("PlayerHit.Postfix:252", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("PlayerHit.Postfix:252", RuleLog.StatusSeconds,
                        $"PlayerHit.Postfix: returns - inputs (__instance={__instance}, hit={hit})");
                }

                return;
            }

            Character attacker = hit.GetAttacker();
            if (attacker == null || attacker == __instance || attacker.IsPlayer() || attacker.IsTamed())
            {
                if (RuleLog.IsOn() && RuleLog.Due("PlayerHit.Postfix:266", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("PlayerHit.Postfix:266", RuleLog.StatusSeconds,
                        $"PlayerHit.Postfix: returns - inputs (__instance={__instance}, hit={hit})");
                }

                return;
            }

            Defend(player, attacker);
        }
    }

    /// ITrollOwnership over one troll's ZNetView (D-175).
    internal readonly record struct ViewOwner : ITrollOwnership
    {
        private readonly ZNetView _v;

        internal ViewOwner(ZNetView v)
        {
            if (RuleLog.IsOn() && RuleLog.Due("ViewOwner.ViewOwner", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ViewOwner.ViewOwner", RuleLog.StatusSeconds, $"ViewOwner.ViewOwner(v={v})");
            }

            _v = v;
        }

        public bool IsValid => _v != null && _v.IsValid();
        public bool IsOwner => IsValid && _v.IsOwner();
    }
}
