// TrollRage.cs - D-238 (user 2026-12-11), replaces the rage of D-082 and the close-creature rule of ...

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

/// <summary>
///     D-238 (user 2026-12-11), replaces the rage of D-082 and the close-creature rule of D-237: a hostile creature
///     (bosses too) within RageRange of an own troll, or of its owner while the troll is within RageOwnerRange of the
///     owner, sends the troll into RAGE. A raging troll runs and swings at RageSpeedFactor x the speed of a calm tamed
///     troll, uses its secondary attack, ignores a follow command and carries a red glow. RageRules holds the clock:
///     RageSeconds at first, RageExtendSeconds more while an enemy is still near or another one comes near, at most
///     RageMaxSeconds, then RageLockSeconds of calm. The troll calms down at once when no enemy is near any more. The
///     game's AI is skipped while it rages (MonsterAI.UpdateAI prefix, TrollFarming.Steer); in calm mode the guard and
///     counter code still defend at the normal speed.
/// </summary>
internal sealed partial class TrollRage : MonoBehaviour
{
    private const float ApproachShare = 0.8f;

    private const float Gap = 0.05f,
        LookAngle = 40f,
        LogSeconds = 2f,
        ScanSeconds = 0.2f;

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
    private float _next;
    private float _nextLog;
    private float _nextScan;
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
        if (RuleLog.Due("TrollRage.Update", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRage.Update", RuleLog.StatusSeconds,
                $"TrollRage.Update: aura light {_light}, swings {_swings}");
        }

        UpdateAura();
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.OnDestroy: {gameObject.name} calm, {RagingIds.Count} raging before it");
        }

        RagingIds.Remove(gameObject.GetInstanceID());
        if (_outline != null)
        {
            Destroy(_outline);
        }

        if (_aura != null)
        {
            Destroy(_aura);
        }
    }

    /// Is this troll raging now (the speed code asks it). Expected outcome: true while a TrollRage is on it.
    internal static bool IsRaging(Character troll)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.IsRaging", RuleLog.StatusSeconds, $"TrollRage.IsRaging(troll={troll})");
        }

        bool isRaging = troll != null && RagingIds.Contains(troll.gameObject.GetInstanceID());
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.IsRaging:107", RuleLog.StatusSeconds, $"TrollRage.IsRaging: returns {isRaging}");
        }

        return isRaging;
    }

    /// The mod and the rage are on, and that troll is not in one already.
    private static bool Able(Character troll, Player owner)
    {
        bool on = ModSettings.On && ModSettings.RageRange.Value > 0f;
        bool able = on && owner != null && troll != null && troll.GetComponent<TrollRage>() == null;
        return RuleLog.Decision("TrollRage.Able", able);
    }

    /// TrollGuard.Tick, once per own troll: starts the rage when it may and a hostile creature is within range of the
    /// troll or of its owner. Expected outcome: true when the troll goes into rage now.
    internal static bool Watch(Character troll, Player owner)
    {
        if (!Able(troll, owner))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Watch:111", RuleLog.StatusSeconds,
                    $"TrollRage.Watch: returns false - inputs (troll={troll}, owner={owner})");
            }

            return false;
        }

        if (troll.GetComponent<TrollRage>() != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Watch:116", RuleLog.StatusSeconds,
                    $"TrollRage.Watch: returns false - inputs (troll={troll}, owner={owner})");
            }

            return false;
        }

        int id = troll.gameObject.GetInstanceID();
        States.TryGetValue(id, out RageState state);
        if (!RageRules.CanBegin(state, Time.time))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Watch:123", RuleLog.StatusSeconds,
                    $"TrollRage.Watch: returns false - inputs (troll={troll}, owner={owner})");
            }

            return false;
        }

        var seen = new HashSet<int>();
        Character first = Nearest(troll, owner, seen, false, out _);
        if (first == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Watch:130", RuleLog.StatusSeconds,
                    $"TrollRage.Watch: returns false - inputs (troll={troll}, owner={owner})");
            }

            return false;
        }

        Prune();
        States[id] = RageRules.Begin(state, Time.time, ModSettings.RageSeconds.Value);
        TrollRage rage = troll.gameObject.AddComponent<TrollRage>();
        rage._owner = owner.GetPlayerID();
        rage.NoteBefore(troll);
        rage._engaged.UnionWith(seen);
        ModLog.Info("TrollRage: " + TrollOrders.Shown(troll) + " is ENRAGED - " + first.name + " is " +
                    Vector3.Distance(troll.transform.position, first.transform.position)
                        .ToString("F1", CultureInfo.InvariantCulture) +
                    " m from it, " + Vector3.Distance(owner.transform.position, first.transform.position)
                        .ToString("F1", CultureInfo.InvariantCulture) + " m from " + owner.GetPlayerName());
        return true;
    }

    /// Entries of calm trolls whose lock is over carry no information: they are dropped from time to time.
    private static void Prune()
    {
        if (States.Count < PruneFromCount)
        {
            if (RuleLog.Due("TrollRage.Prune:small", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollRage.Prune:small", RuleLog.StatusSeconds,
                    $"TrollRage.Prune: nothing to drop, {States.Count} kept");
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
    private static Character Nearest(Character me, Player owner, HashSet<int> seen, bool raging, out bool newEnemy)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.Nearest", RuleLog.StatusSeconds,
                $"TrollRage.Nearest(me={me}, owner={owner}, seen={seen}, raging={raging})");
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
            float toTroll = Threat(c, me, mine, ownerThere ? theirs : null, raging);
            if (toTroll < 0f)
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

        Character nearestResult = best;
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.Nearest:263", RuleLog.StatusSeconds, $"TrollRage.Nearest: returns {nearestResult}");
        }

        return nearestResult;
    }

    // Is `c` a hostile creature the troll must protect itself or its owner from? Expected outcome: the distance to the
    // troll, or -1 when it is no threat.
    private static float Threat(Character c, Character me, Vector3 mine, Vector3? owner, bool raging)
    {
        float result = -1f;
        if (c != null && c != me && !c.IsDead() && !c.IsTamed())
        {
            Vector3 at = c.transform.position;
            float toTroll = Vector3.Distance(mine, at);
            float toOwner = owner.HasValue ? Vector3.Distance(owner.Value, at) : -1f;
            float trollToOwner = owner.HasValue ? Vector3.Distance(mine, owner.Value) : -1f;
            if (RageRules.Protects(toTroll, toOwner, trollToOwner, ModSettings.RageRange.Value,
                    ModSettings.RageOwnerRange.Value, raging))
            {
                result = toTroll;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.Threat", RuleLog.StatusSeconds,
                $"TrollRage.Threat: returns {result} - creature {c}");
        }

        return result;
    }

    private Player OwnerPlayer()
    {
        foreach (Player p in Player.GetAllPlayers())
        {
            if (p != null && p.GetPlayerID() == _owner)
            {
                Player ownerPlayer = p;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TrollRage.OwnerPlayer:219", RuleLog.StatusSeconds,
                        $"TrollRage.OwnerPlayer: returns {ownerPlayer}");
                }

                return ownerPlayer;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.OwnerPlayer:223", RuleLog.StatusSeconds,
                $"TrollRage.OwnerPlayer: returns null - inputs (owner={_owner})");
        }

        return null;
    }

    private ITrollMovement Mv()
    {
        if (_ctx == null)
        {
            _ctx = new TrollContext(GetComponent<Character>());
        }

        ITrollMovement mvResult = _ctx.Capabilities.Movement;
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.Mv:311", RuleLog.StatusSeconds, $"TrollRage.Mv: returns {mvResult}");
        }

        return mvResult;
    }

    /// One AI step. Expected outcome: true = the rage drove the troll (the game's AI is skipped); false = it calmed
    /// down.
    internal bool Step(MonsterAI ai, float dt)
    {
        Humanoid me = GetComponent<Humanoid>();
        // T-217 R1: no autonomous step under a rider (false = this step did not drive the troll)
        bool result = !RiddenGate.Refuses(me, "TrollRage.Step") && Run(me, ai, dt);
        if (RuleLog.Due("TrollRage.Step:327", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRage.Step:327", RuleLog.StatusSeconds,
                $"TrollRage.Step: returns {result} - inputs (ai={ai}, dt={dt})");
        }

        return result;
    }

    // The rage's state for this step, then calming down (false) or fighting (true).
    private bool Run(Humanoid me, MonsterAI ai, float dt)
    {
        RageState state = Advance(me);
        bool result = false;
        if (state.Raging)
        {
            result = Fight(me, ai, dt, state);
        }
        else
        {
            if (me != null)
            {
                ModLog.Info("TrollRage: " + TrollOrders.Shown(me) + " calms down after " +
                            (Time.time - _startedAt).ToString("F0", CultureInfo.InvariantCulture) + " s, " + _swings
                                + " swing(s), " +
                            _secondarySwings + " secondary" +
                            (Time.time < state.LockedUntil
                                ? ", calm for " + (state.LockedUntil - Time.time).ToString("F0",
                                    CultureInfo.InvariantCulture) + " s"
                                : ""));
            }

            ResumeBefore(ai);
            Destroy(this);
        }

        if (RuleLog.Due("TrollRage.Run:360", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRage.Run:360", RuleLog.StatusSeconds,
                $"TrollRage.Run: returns {result} - raging {state.Raging}, locked until {state.LockedUntil}");
        }

        return result;
    }

    // Scans for the next enemy now and then and advances the rage state.
    private RageState Advance(Humanoid me)
    {
        int id = gameObject.GetInstanceID();
        States.TryGetValue(id, out RageState state);
        bool alive = me != null && !me.IsDead();
        bool newEnemy = false;
        if (alive && (Time.time >= _nextScan || _target == null || _target.IsDead()))
        {
            _nextScan = Time.time + ScanSeconds;
            _target = Nearest(me, OwnerPlayer(), _engaged, true, out newEnemy);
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

        if (_forced)
        {
            state.Raging = true;
        }

        States[id] = state;
        if (RuleLog.Due("TrollRage.Advance:392", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRage.Advance:392", RuleLog.StatusSeconds,
                $"TrollRage.Advance: returns {state.Raging} - inputs (alive={alive}, newEnemy={newEnemy})");
        }

        return state;
    }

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
