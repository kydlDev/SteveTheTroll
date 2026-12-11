using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     D-082 enrage (user: "if I am within 10m of them and attacked then they should go in enrage mode and hit
///     everything and anything in their path until I am no longer attacked (no ... finding target, attack continuously
///     until I am no longer attacked)"): when the player is hit, every own tamed troll within RageRange of the player
///     (steered by this client) swings without pause - wide horizontal swings at the nearest hostile creature around it
///     (running to it when out of reach; at the player's side when none is left) - until the player has not been hit
///     for RageCalmSeconds. The game's AI is skipped meanwhile (MonsterAI.UpdateAI prefix, TrollFarming.Steer).
/// </summary>
internal sealed class TrollRage : MonoBehaviour
{
    private const float SeekRange = 15f, Gap = 0.05f, LookAngle = 40f, LogSeconds = 2f, WeaponReach = 2.5f;
    private static readonly Dictionary<long, float> HitAt = new();
    private static readonly Dictionary<long, Character> Attacker = new();

    /// One AI step. Expected outcome: true = the rage drove the troll (the game's AI is skipped); false = it calmed
    /// down.
    // D-175 (Architecture V2): walking and turning go through the troll's movement capability (TrollContext), built
    // once
    private TrollContext _ctx;

    private long _owner;
    private float _start, _next, _nextLog;
    private int _swings;

    /// The player was hit (TrollDefend.PlayerHit, the player's client). Expected outcome: how many trolls are enraged
    /// now.
    internal static int OwnerHit(Player owner, Character attacker)
    {
        if (owner == null || !ModSettings.On || ModSettings.RageRange.Value <= 0f)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.OwnerHit:46", 2d))
                {
                    ModLog.Every("TrollRage.OwnerHit:46", 2d,
                        $"TrollRage.OwnerHit: returns 0 (line 46) - inputs (owner={owner}, attacker={attacker})");
                }

                return 0;
            }
        }

        long id = owner.GetPlayerID();
        HitAt[id] = Time.time;
        if (attacker != null)
        {
            Attacker[id] = attacker;
        }

        int n = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c.IsDead() || !TamedTrollStats.IsTamedTroll(c) || TrollTaming.Owner(c) != id)
            {
                continue;
            }

            if (!RageRules.Enrages(Vector3.Distance(c.transform.position, owner.transform.position),
                    ModSettings.RageRange.Value))
            {
                continue;
            }

            ZNetView view = c.GetComponent<ZNetView>();
            if (view == null || !view.IsValid() || !view.IsOwner())
            {
                continue;
            }

            TrollRage r = c.GetComponent<TrollRage>();
            if (r == null)
            {
                r = c.gameObject.AddComponent<TrollRage>();
                r._owner = id;
                r._start = Time.time;
                ModLog.Info("TrollRage: " + TrollOrders.Shown(c) + " is ENRAGED - " + owner.GetPlayerName() +
                            " was hit by " + (attacker != null ? attacker.name : "?") + " " +
                            Vector3.Distance(c.transform.position, owner.transform.position).ToString("F1") +
                            " m away");
            }

            n++;
        }

        {
            int ownerHit = n;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.OwnerHit:91", 2d))
            {
                ModLog.Every("TrollRage.OwnerHit:91", 2d, $"TrollRage.OwnerHit: returns {ownerHit} (line 91)");
            }

            return ownerHit;
        }
    }

    private ITrollMovement Mv()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Mv", 2d))
        {
            ModLog.Every("TrollRage.Mv", 2d, $"TrollRage.Mv: entered (tick {Environment.TickCount})");
        }

        if (_ctx == null)
        {
            _ctx = new TrollContext(GetComponent<Character>());
        }

        {
            ITrollMovement mvResult = _ctx.Capabilities.Movement;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Mv:102", 2d))
            {
                ModLog.Every("TrollRage.Mv:102", 2d, $"TrollRage.Mv: returns {mvResult} (line 102)");
            }

            return mvResult;
        }
    }

    internal bool Step(MonsterAI ai, float dt)
    {
        Humanoid me = GetComponent<Humanoid>();
        // T-217 R1: no autonomous step under a rider (false = this step did not drive the troll)
        if (RiddenGate.Refuses(me, "TrollRage.Step"))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Step:111", 2d))
                {
                    ModLog.Every("TrollRage.Step:111", 2d,
                        $"TrollRage.Step: returns false (line 111) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        float hit;
        bool wasHit = HitAt.TryGetValue(_owner, out hit);
        if (RageRules.CalmsDown(me != null && !me.IsDead(), wasHit, Time.time - hit, ModSettings.RageCalmSeconds.Value))
        {
            if (me != null)
            {
                ModLog.Info("TrollRage: " + TrollOrders.Shown(me) + " calms down after " +
                            (Time.time - _start).ToString("F0") + " s, " + _swings + " swing(s)");
            }

            Destroy(this);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Step:125", 2d))
                {
                    ModLog.Every("TrollRage.Step:125", 2d,
                        $"TrollRage.Step: returns false (line 125) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        Player owner = null;
        foreach (Player p in Player.GetAllPlayers())
        {
            if (p != null && p.GetPlayerID() == _owner)
            {
                owner = p;
            }
        }

        Character target = Nearest(me, owner);
        Vector3 point = target != null ? target.transform.position :
            owner != null ? owner.transform.position : transform.position + transform.forward;
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        float d = flat.magnitude;
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogSeconds;
            ModLog.Verbose("TrollRage: " + TrollTaming.Tag(this) + " -> " +
                           (target != null
                               ? target.name + " " + d.ToString("F1") + " m"
                               : "no creature near - stays by the player, swinging") + ", " + _swings + " swing(s)");
        }

        // D-084 (TEST-036: 0 swings - a wild troll's centre stays 5-9 m away, the old 3.5 m reach was never met): reach
        // = both body radii + the weapon
        float reach = target != null ? ReachTo(me, target) : 2.5f;
        if (d > reach)
        {
            Mv().MoveTo(dt, point, reach * 0.8f, true);
        }
        else
        {
            ai.StopMoving();
        }

        Mv().LookAt(point);
        if (me.InAttack() || Time.time < _next || d > reach + 1f)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Step:166", 2d))
                {
                    ModLog.Every("TrollRage.Step:166", 2d,
                        $"TrollRage.Step: returns true (line 166) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (target != null && !ai.IsLookingAt(point, LookAngle))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Step:171", 2d))
                {
                    ModLog.Every("TrollRage.Step:171", 2d,
                        $"TrollRage.Step: returns true (line 171) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        ItemDrop.ItemData weapon = TrollWeapons.Pick(me, Attack.AttackType.Horizontal, false) ??
                                   TrollWeapons.Pick(me, Attack.AttackType.Vertical, false);
        if (weapon == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Step:178", 2d))
                {
                    ModLog.Every("TrollRage.Step:178", 2d,
                        $"TrollRage.Step: returns true (line 178) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (!me.IsItemEquiped(weapon))
        {
            me.EquipItem(weapon, false);
        }

        if (me.StartAttack(target, false))
        {
            _swings++;
            _next = Time.time + Gap;
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Step:192", 2d))
            {
                ModLog.Every("TrollRage.Step:192", 2d,
                    $"TrollRage.Step: returns true (line 192) - inputs (ai={ai}, dt={dt})");
            }

            return true;
        }
    }

    /// D-084: centre-to-centre distance from which the troll's swing reaches the other creature (both body radii +
    /// WeaponReach).
    internal static float ReachTo(Character me, Character other)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.ReachTo", 2d))
        {
            ModLog.Every("TrollRage.ReachTo", 2d, $"TrollRage.ReachTo(me={me}, other={other})");
        }

        {
            float reachTo =
                RageRules.Reach(me != null ? me.GetRadius() : 1f, other != null ? other.GetRadius() : 0.5f);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.ReachTo:199", 2d))
            {
                ModLog.Every("TrollRage.ReachTo:199", 2d, $"TrollRage.ReachTo: returns {reachTo} (line 199)");
            }

            return reachTo;
        }
    }

    // The nearest living hostile creature within SeekRange of the troll; the player's last attacker when nothing else
    // is near.
    private Character Nearest(Character me, Player owner)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Nearest", 2d))
        {
            ModLog.Every("TrollRage.Nearest", 2d, $"TrollRage.Nearest(me={me}, owner={owner})");
        }

        Character best = null;
        float bestD = SeekRange * SeekRange;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c == me || c.IsDead() || c.IsPlayer() || c.IsTamed())
            {
                continue;
            }

            if (!BaseAI.IsEnemy(me, c) && (c.GetComponent<MonsterAI>() == null ||
                                           (c.GetComponent<MonsterAI>().GetTargetCreature() != owner &&
                                            c.GetComponent<MonsterAI>().GetTargetCreature() != me)))
            {
                continue;
            }

            float d = (c.transform.position - me.transform.position).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = c;
            }
        }

        Character last;
        if (best == null && Attacker.TryGetValue(_owner, out last) && last != null && !last.IsDead())
        {
            best = last;
        }

        {
            Character nearestResult = best;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Nearest:236", 2d))
            {
                ModLog.Every("TrollRage.Nearest:236", 2d, $"TrollRage.Nearest: returns {nearestResult} (line 236)");
            }

            return nearestResult;
        }
    }
}
