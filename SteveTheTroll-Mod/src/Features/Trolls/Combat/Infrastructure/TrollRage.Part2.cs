// TrollRage.Part2.cs - more members of TrollRage (class split: no class over 500 lines)

using System.Collections.Generic;
using System.Globalization;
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

internal sealed partial class TrollRage
{
    // Walks up to the target (or stays by the player), looks at it and swings when ready. Always true (it drove).
    private bool Fight(Humanoid me, MonsterAI ai, float dt, RageState state)
    {
        Character target = _target;
        if (target != null && TrollSkyAttack.Drive(me, ai, dt, target))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Fight:sky", RuleLog.StatusSeconds,
                    $"TrollRage.Fight: returns true - flying target {target} (stone / club swing up)");
            }

            return true;
        }

        Vector3 point = PointOf(target);
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        float d = flat.magnitude;
        LogFight(target, d, state);

        // D-084 (TEST-036: 0 swings - a wild troll's centre stays 5-9 m away, the old 3.5 m reach was never met): reach
        // = both body radii + the weapon
                float reach = ReachOf(me, target);

        if (d > reach)
        {
            Mv().MoveTo(dt, point, reach * ApproachShare, true);
        }
        else
        {
            ai.StopMoving();
        }

        Mv().LookAt(point);
        bool busy = me.InAttack() || Time.time < _next || d > reach + 1f;
        bool turned = target == null || ai.IsLookingAt(point, LookAngle);
        if (!busy && turned)
        {
            Swing(me, target);
        }

        return RuleLog.Decision("TrollRage.Fight:436", true);
    }

    // Without a target the troll stays this near to the player.
    private static float ReachOf(Humanoid me, Character target)
    {
        const float byThePlayer = 2.5f;
        return RuleLog.Decision("TrollRage.ReachOf", target != null ? ReachTo(me, target) : byThePlayer);
    }

    private void LogFight(Character target, float d, RageState state)
    {
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogSeconds;
            ModLog.Verbose("TrollRage: " + TrollTaming.Tag(this) + " -> " +
                           (target != null
                               ? target.name + " " + d.ToString("F1", CultureInfo.InvariantCulture) + " m"
                               : "no creature near - stays by the player") + ", " + _swings + " swing(s), ends in " +
                           (state.EndsAt - Time.time).ToString("F1", CultureInfo.InvariantCulture) + " s");
        }
    }

    // Where the rage goes: the target, else the player, else straight ahead.
    private Vector3 PointOf(Character target)
    {
        Player owner = OwnerPlayer();
        Vector3 point = transform.position + transform.forward;
        if (target != null)
        {
            point = target.transform.position;
        }
        else if (owner != null)
        {
            point = owner.transform.position;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollRage.PointOf:458", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRage.PointOf:458", RuleLog.StatusSeconds,
                $"TrollRage.PointOf: returns {point} - inputs (target={target})");
        }

        return point;
    }
}
