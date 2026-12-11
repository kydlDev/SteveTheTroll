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
///     D-238 (user 2026-12-11), replaces the rage of D-082 and the close-creature rule of D-237: a hostile creature
///     (bosses too) within RageRange of an own troll or of its owner sends the troll into RAGE. A raging troll runs and
///     swings at RageSpeedFactor x the speed of a calm tamed troll, uses its secondary attack, ignores a follow command
///     and carries a red glow. RageRules holds the clock: RageSeconds at first, RageExtendSeconds more while an enemy
///     is still near or another one comes near, at most RageMaxSeconds, then RageLockSeconds of calm. The troll calms
///     down at once when no enemy is near any more. The game's AI is skipped while it rages (MonsterAI.UpdateAI prefix,
///     TrollFarming.Steer); in calm mode the guard and counter code still defend at the normal speed.
/// </summary>
internal sealed partial class TrollRage : MonoBehaviour
{
    private const float Gap = 0.05f,
        LookAngle = 40f,
        LogSeconds = 2f,
        ScanSeconds = 0.2f,
        AuraHeight = 2f,
        AuraRange = 5f;

    private const int PruneFromCount = 32;

    /// The hostile creatures near the owner, filled by TrollGuard.Tick (4 times a second, one pass over all
    /// characters).
    internal static readonly List<Character> Enemies = new();

    private static readonly Dictionary<int, RageState> States = new();
    private static readonly HashSet<int> RagingIds = new();
    private readonly HashSet<int> _engaged = new();

    private GameObject _aura;
    private TrollContext _ctx;
    private Light _light;
    private float _next, _nextLog, _nextScan;
    private long _owner;
    private int _secondarySwings;
    private float _startedAt;
    private int _swings;
    private Character _target;

    private void Awake()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.Awake: {gameObject.name} rages, {RagingIds.Count} raging before it");
        }

        RagingIds.Add(gameObject.GetInstanceID());
        _startedAt = Time.time;
        BuildAura();
    }

    private void Update()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Update", 2d))
        {
            ModLog.Every("TrollRage.Update", 2d, $"TrollRage.Update: aura light {_light}, swings {_swings}");
        }

        if (_light != null)
        {
            _light.intensity = ModSettings.RageAuraIntensity.Value * (0.85f + 0.15f * Mathf.Sin(Time.time * 6f));
        }
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.OnDestroy: {gameObject.name} calm, {RagingIds.Count} raging before it");
        }

        RagingIds.Remove(gameObject.GetInstanceID());
        if (_aura != null)
        {
            Destroy(_aura);
        }
    }

    /// A small red light at the troll's chest: enough to show the rage, nothing big or shiny.
    private void BuildAura()
    {
        if (ModSettings.RageAuraIntensity.Value <= 0f)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.BuildAura:off", 2d))
            {
                ModLog.Every("TrollRage.BuildAura:off", 2d,
                    $"TrollRage.BuildAura: no glow - intensity {ModSettings.RageAuraIntensity.Value}");
            }

            return;
        }

        _aura = new GameObject("StT_RageAura");
        _aura.transform.SetParent(transform, false);
        _aura.transform.localPosition = new Vector3(0f, AuraHeight, 0f);
        _light = _aura.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.range = AuraRange;
        _light.shadows = LightShadows.None;
        _light.color = new Color(ModSettings.RageAuraRed.Value / 255f, ModSettings.RageAuraGreen.Value / 255f,
            ModSettings.RageAuraBlue.Value / 255f);
        _light.intensity = ModSettings.RageAuraIntensity.Value;
    }

    /// Is this troll raging now (the speed code asks it). Expected outcome: true while a TrollRage is on it.
    internal static bool IsRaging(Character troll)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.IsRaging", 2d, $"TrollRage.IsRaging(troll={troll})");
        }

        {
            bool isRaging = troll != null && RagingIds.Contains(troll.gameObject.GetInstanceID());
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.IsRaging:102", 2d, $"TrollRage.IsRaging: returns {isRaging} (line 102)");
            }

            return isRaging;
        }
    }

    /// D-238 tests (stt.rageState): "raging" while a TrollRage is on the troll, "locked" while it is calm and the lock
    /// after the hard limit still runs, else "calm". Expected outcome: "calm" for a troll that never raged.
    internal static string StateOf(Character troll)
    {
        string state = "calm";
        if (IsRaging(troll))
        {
            state = "raging";
        }
        else if (troll != null && States.TryGetValue(troll.gameObject.GetInstanceID(), out RageState clock) &&
                 Time.time < clock.LockedUntil)
        {
            state = "locked";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.StateOf: {troll} is {state} (time {Time.time})");
        }

        return state;
    }

    /// D-238 tests (stt.rageTarget / stt.rageSwings): the creature the rage goes for and its swings so far (primary and
    /// secondary together, secondary on its own). Expected outcome: null target and 0 swings when not raging.
    internal static Character TargetOf(Character troll, out int swings, out int secondary)
    {
        TrollRage rage = troll != null ? troll.GetComponent<TrollRage>() : null;
        swings = rage != null ? rage._swings : 0;
        secondary = rage != null ? rage._secondarySwings : 0;
        Character target = rage != null ? rage._target : null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.TargetOf: {troll} -> {RuleLog.Shown(target)}, swings {swings}, " +
                           $"secondary {secondary}");
        }

        return target;
    }

    /// TrollGuard.Tick, once per own troll: starts the rage when it may and a hostile creature is within range of the
    /// troll or of its owner. Expected outcome: true when the troll goes into rage now.
    internal static bool Watch(Character troll, Player owner)
    {
        if (!ModSettings.On || ModSettings.RageRange.Value <= 0f || troll == null || owner == null)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Watch:111", 2d,
                        $"TrollRage.Watch: returns false (line 111) - inputs (troll={troll}, owner={owner})");
                }

                return false;
            }
        }

        if (troll.GetComponent<TrollRage>() != null)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Watch:116", 2d,
                        $"TrollRage.Watch: returns false (line 116) - inputs (troll={troll}, owner={owner})");
                }

                return false;
            }
        }

        int id = troll.gameObject.GetInstanceID();
        States.TryGetValue(id, out RageState state);
        if (!RageRules.CanBegin(state, Time.time))
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Watch:123", 2d,
                        $"TrollRage.Watch: returns false (line 123) - inputs (troll={troll}, owner={owner})");
                }

                return false;
            }
        }

        var seen = new HashSet<int>();
        Character first = Nearest(troll, owner, seen, out _);
        if (first == null)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Watch:130", 2d,
                        $"TrollRage.Watch: returns false (line 130) - inputs (troll={troll}, owner={owner})");
                }

                return false;
            }
        }

        Prune();
        States[id] = RageRules.Begin(state, Time.time, ModSettings.RageSeconds.Value);
        TrollRage rage = troll.gameObject.AddComponent<TrollRage>();
        rage._owner = owner.GetPlayerID();
        rage.NoteBefore(troll);
        rage._engaged.UnionWith(seen);
        ModLog.Info("TrollRage: " + TrollOrders.Shown(troll) + " is ENRAGED - " + first.name + " is " +
                    Vector3.Distance(troll.transform.position, first.transform.position).ToString("F1") +
                    " m from it, " + Vector3.Distance(owner.transform.position, first.transform.position)
                        .ToString("F1") + " m from " + owner.GetPlayerName());
        return true;
    }

    /// Entries of calm trolls whose lock is over carry no information: they are dropped from time to time.
    private static void Prune()
    {
        if (States.Count < PruneFromCount)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Prune:small", 2d))
            {
                ModLog.Every("TrollRage.Prune:small", 2d, $"TrollRage.Prune: nothing to drop, {States.Count} kept");
            }

            return;
        }

        var drop = new List<int>();
        foreach (KeyValuePair<int, RageState> pair in States)
        {
            if (!pair.Value.Raging && Time.time >= pair.Value.LockedUntil)
            {
                drop.Add(pair.Key);
            }
        }

        foreach (int id in drop)
        {
            States.Remove(id);
        }
    }

    /// The nearest hostile creature within range of the troll or its owner. `seen` collects the instance ids of all
    /// that are in range; `newEnemy` tells that one of them was not in `seen` before. Expected outcome: null when none
    /// is in range.
    private static Character Nearest(Character me, Player owner, HashSet<int> seen, out bool newEnemy)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.Nearest", 2d, $"TrollRage.Nearest(me={me}, owner={owner}, seen={seen})");
        }

        newEnemy = false;
        Character best = null;
        float bestD = float.MaxValue;
        float range = ModSettings.RageRange.Value;
        Vector3 mine = me.transform.position;
        bool ownerThere = owner != null;
        Vector3 theirs = ownerThere ? owner.transform.position : mine;
        foreach (Character c in Enemies)
        {
            if (c == null || c == me || c.IsDead() || c.IsTamed())
            {
                continue;
            }

            Vector3 at = c.transform.position;
            float toTroll = Vector3.Distance(mine, at);
            float toOwner = ownerThere ? Vector3.Distance(theirs, at) : -1f;
            if (!RageRules.InRange(toTroll, toOwner, range))
            {
                continue;
            }

            if (seen.Add(c.GetInstanceID()))
            {
                newEnemy = true;
            }

            if (toTroll < bestD)
            {
                bestD = toTroll;
                best = c;
            }
        }

        {
            Character nearestResult = best;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Nearest:209", 2d, $"TrollRage.Nearest: returns {nearestResult} (line 209)");
            }

            return nearestResult;
        }
    }

    private Player OwnerPlayer()
    {
        foreach (Player p in Player.GetAllPlayers())
        {
            if (p != null && p.GetPlayerID() == _owner)
            {
                {
                    Player ownerPlayer = p;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("TrollRage.OwnerPlayer:219", 2d,
                            $"TrollRage.OwnerPlayer: returns {ownerPlayer} (line 219)");
                    }

                    return ownerPlayer;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.OwnerPlayer:223", 2d,
                    $"TrollRage.OwnerPlayer: returns null (line 223) - inputs (owner={_owner})");
            }

            return null;
        }
    }

    private ITrollMovement Mv()
    {
        if (_ctx == null)
        {
            _ctx = new TrollContext(GetComponent<Character>());
        }

        {
            ITrollMovement mvResult = _ctx.Capabilities.Movement;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Mv:234", 2d, $"TrollRage.Mv: returns {mvResult} (line 234)");
            }

            return mvResult;
        }
    }

    /// One AI step. Expected outcome: true = the rage drove the troll (the game's AI is skipped); false = it calmed
    /// down.
    internal bool Step(MonsterAI ai, float dt)
    {
        Humanoid me = GetComponent<Humanoid>();
        // T-217 R1: no autonomous step under a rider (false = this step did not drive the troll)
        if (RiddenGate.Refuses(me, "TrollRage.Step"))
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Step:245", 2d,
                        $"TrollRage.Step: returns false (line 245) - inputs (ai={ai}, dt={dt})");
                }

                return false;
            }
        }

        int id = gameObject.GetInstanceID();
        States.TryGetValue(id, out RageState state);
        Player owner = OwnerPlayer();
        bool alive = me != null && !me.IsDead();
        bool newEnemy = false;
        if (alive && (Time.time >= _nextScan || _target == null || _target.IsDead()))
        {
            _nextScan = Time.time + ScanSeconds;
            _target = Nearest(me, owner, _engaged, out newEnemy);
        }

        if (alive)
        {
            state = RageRules.Advance(state, Time.time, _target != null, newEnemy, ModSettings.RageExtendSeconds.Value,
                ModSettings.RageMaxSeconds.Value, ModSettings.RageLockSeconds.Value);
        }
        else
        {
            state.Raging = false;
        }

        States[id] = state;
        if (!state.Raging)
        {
            if (me != null)
            {
                ModLog.Info("TrollRage: " + TrollOrders.Shown(me) + " calms down after " +
                            (Time.time - _startedAt).ToString("F0") + " s, " + _swings + " swing(s), " +
                            _secondarySwings + " secondary" +
                            (Time.time < state.LockedUntil
                                ? ", calm for " + (state.LockedUntil - Time.time).ToString("F0") + " s"
                                : ""));
            }

            ResumeBefore(ai);
            Destroy(this);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.Step:calm", 2d))
            {
                ModLog.Every("TrollRage.Step:calm", 2d,
                    $"TrollRage.Step: calm - raging {state.Raging}, locked until {state.LockedUntil}");
            }

            return false;
        }

        Character target = _target;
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
                               : "no creature near - stays by the player") + ", " + _swings + " swing(s), ends in " +
                           (state.EndsAt - Time.time).ToString("F1") + " s");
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
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Step:316", 2d,
                        $"TrollRage.Step: returns true (line 316) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (target != null && !ai.IsLookingAt(point, LookAngle))
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Step:321", 2d,
                        $"TrollRage.Step: returns true (line 321) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        ItemDrop.ItemData weapon = TrollWeapons.Pick(me, Attack.AttackType.Horizontal, false) ??
                                   TrollWeapons.Pick(me, Attack.AttackType.Vertical, false);
        if (weapon == null)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.Step:328", 2d,
                        $"TrollRage.Step: returns true (line 328) - inputs (ai={ai}, dt={dt})");
                }

                return true;
            }
        }

        if (!me.IsItemEquiped(weapon))
        {
            me.EquipItem(weapon, false);
        }

        // user 2026-12-11: the rage uses the secondary attack; a weapon without one swings its primary
        bool secondary = me.StartAttack(target, true);
        if (secondary || me.StartAttack(target, false))
        {
            _swings++;
            if (secondary)
            {
                _secondarySwings++;
            }

            _next = Time.time + Gap;
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Step:343", 2d,
                    $"TrollRage.Step: returns true (line 343) - inputs (ai={ai}, dt={dt})");
            }

            return true;
        }
    }

    /// D-084: centre-to-centre distance from which the troll's swing reaches the other creature (both body radii +
    /// WeaponReach).
    internal static float ReachTo(Character me, Character other)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.ReachTo", 2d, $"TrollRage.ReachTo(me={me}, other={other})");
        }

        {
            float reachTo = RageRules.Reach(me != null ? me.GetRadius() : 1f, other != null ? other.GetRadius() : 0.5f);
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.ReachTo:351", 2d, $"TrollRage.ReachTo: returns {reachTo} (line 351)");
            }

            return reachTo;
        }
    }
}
