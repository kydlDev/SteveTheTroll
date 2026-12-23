// TrollSaddle.Stop.cs - User 2026-11-28 (lab run q1stev1: a troll that was already walking to its hub when it ...

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     User 2026-11-28 (lab run q1stev1: a troll that was already walking to its hub when it was mounted kept walking
///     for about 2 s and the rider's hips read 12 cm off): the moment the player mounts, the troll stops - move
///     direction, run flag, the game's own walking speed and the body's speed on the ground go to zero and the mod's
///     own behaviours are paused at once. From then on the troll only moves when the rider steers it (a part of
///     TrollSaddle, split out of it, release gate G04).
/// </summary>
internal sealed partial class TrollSaddle
{
    // The game keeps the walking speed it blends towards in Character.m_currentVel; the body's own velocity is rebuilt
    // from it every fixed step, so both are zeroed. The game turns the body with its own turn speed
    // (Character.m_currentTurnVel and its change); a troll mounted while it turned kept turning for 2.5 s (repeat run
    // a38sttfix3: 100 deg/s fading out) and swung the rider sideways, so the turn is stopped with the walking.
    private static readonly FieldInfo[] TurnFields =
    {
        AccessTools.Field(typeof(Character), "m_currentTurnVel"),
        AccessTools.Field(typeof(Character), "m_currentTurnVelChange")
    };

    private static readonly FieldInfo CurrentVelField = AccessTools.Field(typeof(Character), "m_currentVel");

    // The troll's idle clip is picked at random by the game (RandomIdle.OnStateEnter / at every loop:
    // animator.SetFloat(valueName, Random.Range(...))); some variants (Idle_Smelling_Something) sway the chair 25 cm
    // for 10 s. The ridden troll stands in the plain idle (variant 0) while the rider gives no input (repeat runs
    // a38sttfix: the sway read as a centring error, and a rider leaning with a chair that sways like that is not what
    // the user wants either).
    private Animator _idleAnimator;
    private bool _idleLooked;
    private bool _hasIdleFloat;

    /// Stops the troll for the ride (called by RideSession.Mount right after the saddle is set up). Expected outcome:
    /// the troll's flat speed before the stop (m/s) is returned, its move direction is zero, the mod's behaviours are
    /// paused and its speed on the ground is zero; the rider's input moves it from the next frame on.
    internal float StopNow()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.StopNow", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.StopNow", RuleLog.StatusSeconds, $"TrollSaddle.StopNow: entered (tick {Environment.TickCount})");
        }

        if (_troll == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.StopNow:none", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollSaddle.StopNow:none", RuleLog.StatusSeconds,
                    $"TrollSaddle.StopNow: returns 0f (no troll) (tick {Environment.TickCount})");
            }

            return 0f;
        }

        Vector3 before = _troll.GetVelocity();
        float flatBefore = new Vector2(before.x, before.z).magnitude;
        _nextSuspend = 0f;
        SuspendBehaviours();
        Setting = true;
        _troll.SetMoveDir(Vector3.zero);
        Setting = false;
        _troll.SetRun(false);
        LastMove = Vector3.zero;
        _lastRun = false;
        AutoRunOn = false;
        bool gameSpeed = ZeroHorizontalSpeed();
        int turnZeroed = ZeroTurn();
        string animation = ZeroAnimation();
        ModLog.Info(
            $"TrollSaddle: {_troll.name} stopped at once for the ride - flat speed {flatBefore:F2} m/s -> 0 (the " +
            $"game's walking speed zeroed {gameSpeed}, {turnZeroed} turn field(s) zeroed, " +
            $"animation {animation}, {_suspended.Count} behaviour(s) paused)");
        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.StopNow:end", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.StopNow:end", RuleLog.StatusSeconds, $"TrollSaddle.StopNow: returns {flatBefore} (line end)");
        }

        return flatBefore;
    }

    // Expected outcome: the game's turn speed fields that exist on this game version are 0; the number of fields zeroed
    // is returned.
    private int ZeroTurn()
    {
        int n = 0;
        foreach (FieldInfo f in TurnFields)
        {
            if (f != null && f.FieldType == typeof(float))
            {
                f.SetValue(_troll, 0f);
                n++;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.ZeroTurn", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.ZeroTurn", RuleLog.StatusSeconds,
                $"TrollSaddle.ZeroTurn: returns {n} (turn fields zeroed " +
                $"on {(_troll == null ? "none" : _troll.name)})");
        }

        return n;
    }

    // The game's walking animation reads the animator's speed parameters, and the game stops refreshing them for the
    // ridden troll (RidingPatches), so a troll mounted while it walked kept PLAYING its Walk clip on the spot for
    // seconds (repeat run a38sttfix: clip 'Walk' at flat speed 0, the chair swaying 25 cm). The parameters go to zero
    // with the walking. Expected outcome: the names of the animator's speed parameters that were set to 0 (text),
    // "none" when there are none.
    private string ZeroAnimation()
    {
        Animator an = _troll != null ? _troll.GetComponentInChildren<Animator>() : null;
        string result = "none";
        if (an != null)
        {
            var all = new List<string>();
            List<string> done = ZeroSpeedParameters(an, all);
            result = done.Count == 0 ? "none" : string.Join("+", done);
            ModLog.Info(
                $"TrollSaddle: {_troll.name} animation speed parameters zeroed: {result} (animator " +
                $"parameters: {string.Join(", ", all)})");
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.ZeroAnimation:end", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.ZeroAnimation:end", RuleLog.StatusSeconds,
                $"TrollSaddle.ZeroAnimation: returns {result} (animator {an}, " +
                $"troll {(_troll == null ? "none" : _troll.name)})");
        }

        return result;
    }

    // Sets the float parameters forward_speed, sideway_speed and turn_speed to 0; `all` receives every parameter name.
    // Expected outcome: the names that were zeroed.
    private static List<string> ZeroSpeedParameters(Animator an, List<string> all)
    {
        var done = new List<string>();
        foreach (AnimatorControllerParameter prm in an.parameters)
        {
            all.Add(prm.name);
            bool speed = prm.name == "forward_speed" || prm.name == "sideway_speed" || prm.name == "turn_speed";
            if (speed && prm.type == AnimatorControllerParameterType.Float)
            {
                an.SetFloat(prm.name, 0f);
                done.Add(prm.name);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.ZeroSpeedParameters:167", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.ZeroSpeedParameters:167", RuleLog.StatusSeconds,
                $"TrollSaddle.ZeroSpeedParameters: returns {done.Count} zeroed");
        }

        return done;
    }

    // Expected outcome: the animator's 'idle' variant value is 0 for the rest of this frame; true when the animator has
    // such a float.
    private bool CalmIdle()
    {
        if (!_idleLooked && _troll != null)
        {
            _idleLooked = true;
            _idleAnimator = _troll.GetComponentInChildren<Animator>();
            if (_idleAnimator != null)
            {
                foreach (AnimatorControllerParameter prm in _idleAnimator.parameters)
                {
                    _hasIdleFloat |= prm.name == "idle" && prm.type == AnimatorControllerParameterType.Float;
                }
            }

            ModLog.Info(
                $"TrollSaddle: {(_troll == null ? "none" : _troll.name)} idle variant is held at 0 while ridden and " +
                $"not steered: {_hasIdleFloat}");
        }

        if (_hasIdleFloat && _idleAnimator != null)
        {
            _idleAnimator.SetFloat("idle", 0f);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.CalmIdle", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.CalmIdle", RuleLog.StatusSeconds, $"TrollSaddle.CalmIdle: returns {_hasIdleFloat}");
        }

        return _hasIdleFloat;
    }

    // Expected outcome: x and z of the game's walking speed and of the body's velocity are 0, y stays (gravity). True
    // when the game's own speed field was found and zeroed.
    private bool ZeroHorizontalSpeed()
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.ZeroHorizontalSpeed", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.ZeroHorizontalSpeed", RuleLog.StatusSeconds,
                $"TrollSaddle.ZeroHorizontalSpeed: entered (tick {Environment.TickCount})");
        }

        bool field = false;
        if (CurrentVelField != null && CurrentVelField.FieldType == typeof(Vector3))
        {
            var current = (Vector3)CurrentVelField.GetValue(_troll);
            CurrentVelField.SetValue(_troll, new Vector3(0f, current.y, 0f));
            field = true;
        }
        else
        {
            ModLog.Warn(
                $"TrollSaddle: Character.m_currentVel was not found " +
                $"(field {(CurrentVelField == null ? "null" : "set")}, " +
                $"troll {(_troll == null ? "none" : _troll.name)}) - only the body's speed is zeroed on a " +
                $"mount (the game changed?)");
        }

        if (_body != null)
        {
            Vector3 v = _body.linearVelocity;
            _body.linearVelocity = new Vector3(0f, v.y, 0f);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.ZeroHorizontalSpeed:end", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.ZeroHorizontalSpeed:end", RuleLog.StatusSeconds,
                $"TrollSaddle.ZeroHorizontalSpeed: returns {field} (line end)");
        }

        return field;
    }
}
