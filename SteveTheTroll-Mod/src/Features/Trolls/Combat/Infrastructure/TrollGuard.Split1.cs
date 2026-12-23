// TrollGuard.Split1.cs - Troll Guard

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

// Size split of TrollGuard (PROJECT_RULES 7): the members of TrollGuard.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollGuard
{

    // D-176 (attack-key-creature, run 213113: the target was gone a few frames after it was set): the game's AI dropped
    // the forced target between two steps - counted and logged, and applied again.
    private static void Reapply(MonsterAI ai, Character t)
    {
        if (Target(ai) != t)
        {
            _dropped++;
            if (Time.time >= _nextDropLog)
            {
                _nextDropLog = Time.time + LogPause;
                ModLog.Info("TrollGuard: " + TrollTaming.Tag(ai) + " the game's AI dropped the forced target " +
                            t.name + " (" + (Target(ai) == null ? "none" : Target(ai).name) +
                            " instead; " + _dropped + " time(s) so far) - applied again");
            }

            Target(ai) = t;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Reapply:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Reapply:0", RuleLog.StatusSeconds,
                $"TrollGuard.Reapply: done - dropped {_dropped} - inputs (ai={ai}, t={t})");
        }
    }


    private static bool Guard(Character troll, MonsterAI ai, Player owner)
    {
        float range = ModSettings.DefendRange.Value;
        bool wears = TrollTaming.Wears(owner);
        bool raid = !wears && TrollHome.Raid();
        // D-078 (TEST-032: Spencer at the house stayed 'fighting' while the player hunted 80 m away - a target near the
        // player was set, dropped as too far (KeepRange) and set again 4x a second, so he never farmed): the player's
        // attackers count only while the troll itself is within DefendRange of the player (as TrollDefend), and no
        // attacker further than KeepRange from the troll
        bool ownerNear = Vector3.Distance(owner.transform.position, troll.transform.position) <= range;
        bool defends = TamingRules.DefendsOwner(wears, raid);
        CollectAttackers(troll, owner, defends, ownerNear);
        bool result = false;
        if (Attackers.Count == 0)
        {
            if (Hunters.Count > 0)
            {
                NotTaken(troll, owner, ownerNear, defends, range, troll.transform.position, owner.transform.position);
            }
        }
        else
        {
            // D-084: no crowd slams here any more (TrollCounter answers hits on the troll, TrollRage hits on the
            // player)
            Character cur;
            Forced.TryGetValue(troll.GetInstanceID(), out cur);
            bool keeps = cur != null && Attackers.Contains(cur); // keeps the one it fights while that one still attacks
            result = !keeps && TakeNearest(troll, ai, owner);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Guard:524", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Guard:524", RuleLog.StatusSeconds,
                $"TrollGuard.Guard: returns {result} - inputs (troll={troll}, ai={ai}, owner={owner})");
        }

        return result;
    }


    // Fills `Attackers` with the hunters the troll takes on (GuardRules decides).
    private static void CollectAttackers(Character troll, Player owner, bool defends, bool ownerNear)
    {
        Attackers.Clear();
        Vector3 trollPos = troll.transform.position;
        Vector3 ownerPos = owner.transform.position;
        float range = ModSettings.DefendRange.Value;
        const float keep2 = KeepRange * KeepRange;
        float range2 = range * range;
        float guard2 = ModSettings.GuardOwnerRange.Value * ModSettings.GuardOwnerRange.Value;
        foreach (Character m in Hunters)
        {
            // Hunters were collected this tick; one may have died / been tamed since
            if (m != null && !m.IsDead() && !m.IsTamed() && !IgnoredBy(troll, m))
            {
                // T-008e: slippers off -> it defends the player only during a raid; D-078: only while the troll is near
                // the player; D-081 (TEST-034: a farming Steve ran 60 m back home to a greydwarf that only aimed at the
                // player): a creature that goes for the player is taken on only when it is near the troll. D-171:
                // GuardRules decides.
                Vector3 mp = m.transform.position;
                if (GuardRules.Eligible(defends, ownerNear, (mp - trollPos).sqrMagnitude, (mp - ownerPos).sqrMagnitude,
                        guard2, keep2, range2))
                {
                    Attackers.Add(m);
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.CollectAttackers:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.CollectAttackers:0", RuleLog.StatusSeconds,
                $"TrollGuard.CollectAttackers: done - {Attackers.Count} attacker(s) - inputs (troll={troll}, " +
                $"defends={defends}, ownerNear={ownerNear})");
        }
    }


    // Released as unreachable (item 2): the troll farms on.
    private static bool IgnoredBy(Character troll, Character m)
    {
        KeyValuePair<int, float> ign;
        bool ignored = Ignored.TryGetValue(troll.GetInstanceID(), out ign) && ign.Key == m.GetInstanceID() &&
                       Time.time < ign.Value;
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.IgnoredBy:573", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.IgnoredBy:573", RuleLog.StatusSeconds,
                $"TrollGuard.IgnoredBy: returns {ignored} - inputs (troll={troll}, m={m})");
        }

        return ignored;
    }


    // Targets the nearest attacker; false when the AI did not take it.
    private static bool TakeNearest(Character troll, MonsterAI ai, Player owner)
    {
        float best;
        Character nearest = Nearest(troll, out best);
        Trim();
        Forced[troll.GetInstanceID()] = nearest;
        bool taken = ApplyTarget(ai, nearest);
        if (taken)
        {
            Announce(troll, owner, nearest, best);
        }
        else
        {
            ModLog.Warn("TrollGuard: " + TrollTaming.Tag(troll) + " - the AI did not take " + nearest.name +
                        " as its target");
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.TakeNearest:600", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.TakeNearest:600", RuleLog.StatusSeconds,
                $"TrollGuard.TakeNearest: returns {taken} - inputs (troll={troll}, ai={ai}, " +
                $"nearest={nearest})");
        }

        return taken;
    }


    private static Character Nearest(Character troll, out float best)
    {
        Character nearest = null;
        best = float.MaxValue;
        foreach (Character m in Attackers)
        {
            float d = Vector3.Distance(m.transform.position, troll.transform.position);
            if (d < best)
            {
                best = d;
                nearest = m;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Nearest:622", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Nearest:622", RuleLog.StatusSeconds,
                $"TrollGuard.Nearest: returns {nearest} - inputs (troll={troll}, best={best})");
        }

        return nearest;
    }


    // Chases the target and says so (log, and the toast of who is attacked).
    private static void Announce(Character troll, Player owner, Character nearest, float best)
    {
        TrollFarmer farmer = troll.GetComponent<TrollFarmer>();
        // D-176: inside the bed no-hit zone (TrollNoHit) the troll cannot swing, so there is nothing to chase for - the
        // troll or the creature in the circle: the guard target stays (as before), no chase
        bool noHit = TrollNoHit.InZone(troll.transform.position) || TrollNoHit.InZone(nearest.transform.position);
        bool chased = Engage(troll, nearest); // until it is dead / gone; the end hands the troll back to its farmer
        string chaseText = "";
        if (noHit)
        {
            chaseText = ", no chase (bed no-hit zone)";
        }
        else if (chased)
        {
            chaseText = ", chases it";
        }
        else
        {
            // nothing else to do for this case
        }

        bool onTroll = Target(nearest.GetComponent<MonsterAI>()) == troll;
        string attacked = onTroll ? TrollOrders.Shown(troll) : owner.GetPlayerName();
        ModLog.Info("TrollGuard: " + TrollTaming.Tag(troll) + " attacks " + nearest.name + " (" + best.ToString("F1", CultureInfo.InvariantCulture) +
                    " m) - it targets " + (onTroll ? "the troll" : owner.GetPlayerName())
                    + ", " + Attackers.Count + " attacker(s)" + (farmer != null ? ", farming paused" : "") +
                    chaseText);
        TrollDefend.UnderAttack(attacked); // D-068: the one that is attacked
        if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.Announce:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollGuard.Announce:0", RuleLog.StatusSeconds,
                $"TrollGuard.Announce: done - inputs (troll={troll}, nearest={nearest}, best={best})");
        }
    }
}
