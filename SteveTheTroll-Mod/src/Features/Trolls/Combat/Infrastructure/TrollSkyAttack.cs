// TrollSkyAttack.cs - 2026-12-12 (user): a troll hits flying enemies (Gjall, Fallen Valkyrie ...). The rage ...

using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     2026-12-12 (user): a troll hits flying enemies (Gjall, Fallen Valkyrie ...). The rage fight and the chase hand
///     over to it while their target is airborne: a troll without a club (Spencer) throws a stone with its own throw
///     animation (ThrownRock, always arrives); a troll with a club (Steve) walks under the target and swings up at it -
///     the club reaches up to SkyClubMaxHeight, higher the swing misses. The target stays locked: the caller keeps it.
/// </summary>
internal sealed class TrollSkyAttack : MonoBehaviour
{
    private const float LogPause = 2f;

    private const float ThrowDelay = 0.75f;
    private const float SwingDelay = 0.7f;
    private const float Cooldown = 2.6f;
    private bool _clubSwing;
    private float _nextAt;
    private float _releaseAt;
    private float _nextLog;
    private Character _pending;

    // The animation starts now, the stone / the club hit comes with the animation's release. Expected outcome: the
    // attack is on its way.
    private void BeginAttack(Humanoid me, bool club, Character target)
    {
        ZSyncAnimation anim = me.GetComponent<ZSyncAnimation>();
        if (anim != null)
        {
            anim.SetTrigger(club ? "swing_logv" : "throw");
        }

        _pending = target;
        _clubSwing = club;
        _releaseAt = Time.time + (club ? SwingDelay : ThrowDelay);
        _nextAt = Time.time + Cooldown;
        ModLog.Info(
            $"TrollSkyAttack.BeginAttack: {TrollTaming.Tag(me)} {(club ? "swings up at" : "throws a stone at")} " +
            $"{target.name}, releases in {_releaseAt - Time.time:F2} s");
    }

    /// <summary>
    ///     Called by the rage fight and the chase every step. Expected outcome: true = the target is airborne and the
    ///     troll was driven here (the caller does nothing more this step); false = a normal fight.
    /// </summary>
    internal static bool Drive(Humanoid me, MonsterAI ai, float dt, Character target)
    {
        bool airborne = me != null && target != null && Airborne(target);
        if (airborne)
        {
            TrollSkyAttack sky = me.GetComponent<TrollSkyAttack>();
            if (sky == null)
            {
                sky = me.gameObject.AddComponent<TrollSkyAttack>();
            }

            sky.Step(me, ai, dt, target);
        }

        if (RuleLog.Due("TrollSkyAttack.Drive", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSkyAttack.Drive", RuleLog.StatusSeconds,
                $"TrollSkyAttack.Drive: returns {airborne} - me {me}, target {target}");
        }

        return airborne;
    }

    /// <summary>Expected outcome: true when the creature flies or hovers well above the ground.</summary>
    internal static bool Airborne(Character c)
    {
        Vector3 p = c.transform.position;
        float height = p.y - ZoneSystem.instance.GetGroundHeight(p);
        bool airborne = !c.IsDead() && SkyRules.IsAirborne(c.IsFlying(), height, ModSettings.SkyMinHeight.Value);
        if (RuleLog.Due("TrollSkyAttack.Airborne", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSkyAttack.Airborne", RuleLog.StatusSeconds,
                $"TrollSkyAttack.Airborne: returns {airborne} - {c} {height:F1} m above the ground");
        }

        return airborne;
    }

    // One step against the airborne target: finish a throw / swing that is on its way, then walk, face and start the
    // next one.
    private void Step(Humanoid me, MonsterAI ai, float dt, Character target)
    {
        bool club = TrollWeapons.HasClub(me);
        Vector3 point = target.GetCenterPoint();
        Vector3 flatV = point - transform.position;
        flatV.y = 0f;
        float flat = flatV.magnitude;
        if (_releaseAt > 0f && Time.time >= _releaseAt)
        {
            Release(me, club);
        }

        SkyRules.Plan plan =
            SkyRules.Decide(club, flat, ModSettings.SkyThrowRange.Value, ModSettings.SkyClubReach.Value);
        if (plan == SkyRules.Plan.Approach)
        {
            float stop = club ? ModSettings.SkyClubReach.Value * 0.6f : ModSettings.SkyThrowRange.Value * 0.7f;
            ValheimTrollMovement.MoveToFn(ai, dt, new Vector3(point.x, transform.position.y, point.z), stop, true);
        }
        else
        {
            ai.StopMoving();
        }

        ValheimTrollMovement.LookAtFn(ai, point);
        bool free = _releaseAt <= 0f && Time.time >= _nextAt;
        bool ready = free && plan == SkyRules.Plan.Attack && ai.IsLookingAt(point, 25f);
        RuleLog.Decision("TrollSkyAttack.Step", plan);
        if (ready)
        {
            BeginAttack(me, club, target);
        }

        LogStep(me, target, flat, point.y - transform.position.y, club ? "club" : "stone", plan);
    }

    private void LogStep(Humanoid me, Character target, float flat, float up, string weapon, SkyRules.Plan plan)
    {
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogPause;
            ModLog.Info($"TrollSkyAttack: {TrollTaming.Tag(me)} vs flying {target.name} {flat:F1} m away, {up:F1} m " +
                        $"up - {weapon}, plan {plan}, " +
                        $"{(_releaseAt > 0f ? "attack on its way" : "ready " + (Time.time >= _nextAt))}");
        }
    }

    // The stone leaves the hand / the club comes down: the stone flies on its own; the club hits when the target is
    // within its reach and not too high.
    private void Release(Humanoid me, bool club)
    {
        Character target = _pending;
        _releaseAt = 0f;
        _pending = null;
        if (target != null && !target.IsDead())
        {
            if (club)
            {
                SwingHit(me, target);
            }
            else
            {
                ThrownRock.Throw(me, target, HandPosition(me), ModSettings.SkyThrowDamage.Value);
            }
        }

        ModLog.Info($"TrollSkyAttack.Release: {TrollTaming.Tag(me)} {(club ? "club" : "stone")} released at {target}");
    }

    // The club comes down on a target within reach; one that is too high is missed. Expected outcome: the swing did its
    // damage.
    private void SwingHit(Humanoid me, Character target)
    {
        Vector3 point = target.GetCenterPoint();
        Vector3 flatV = point - transform.position;
        flatV.y = 0f;
        float up = point.y - transform.position.y;
        bool reaches = SkyRules.ClubReaches(flatV.magnitude, up, ModSettings.SkyClubReach.Value,
            ModSettings.SkyClubMaxHeight.Value);
        if (reaches)
        {
            var hit = new HitData
            {
                m_point = point,
                m_dir = (point - transform.position).normalized,
                m_attacker = me.GetZDOID()
            };
            hit.m_damage.m_blunt = ModSettings.SkyClubDamage.Value;
            target.Damage(hit);
            GameObject fx = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("vfx_clubhit") : null;
            if (fx != null)
            {
                Instantiate(fx, point, Quaternion.identity);
            }
        }

        ModLog.Info(
            $"TrollSkyAttack.SwingHit: {TrollTaming.Tag(me)} club vs {target.name}, {flatV.magnitude:F1} m flat, " +
            $"{up:F1} m up - {(reaches ? "HIT" : "missed (too high or too far)")}");
    }

    // The troll's right hand (where the stone leaves). Expected outcome: a point above the troll when the bone is
    // missing.
    private Vector3 HandPosition(Humanoid me)
    {
        Transform hand = FindBone(me.transform, "RightHand");
        Vector3 at = hand != null ? hand.position : transform.position + Vector3.up * 4f;
        if (RuleLog.Due("TrollSkyAttack.HandPosition", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSkyAttack.HandPosition", RuleLog.StatusSeconds,
                $"TrollSkyAttack.HandPosition: returns {at} - bone found {hand != null}");
        }

        return at;
    }

    private static Transform FindBone(Transform root, string bone)
    {
        Transform found = null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>())
        {
            if (t.name == bone)
            {
                found = t;
                break;
            }
        }

        if (RuleLog.Due("TrollSkyAttack.FindBone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSkyAttack.FindBone", RuleLog.StatusSeconds,
                $"TrollSkyAttack.FindBone: returns {found} - bone {bone}");
        }

        return found;
    }
}
