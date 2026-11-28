
using KydlCore.Common;
using SteveTheTroll.Features.Riding.Domain;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     User 2026-11-28 (lab run q1stev1: a troll that was already walking to its hub when it was mounted kept walking for about 2 s and the rider's hips read 12 cm off):
///     the moment the player mounts, the troll stops - move direction, run flag, the game's own walking speed and the body's speed on the ground go to zero and the mod's own
///     behaviours are paused at once. From then on the troll only moves when the rider steers it (a part of TrollSaddle, split out of it, release gate G04).
/// </summary>
internal sealed partial class TrollSaddle
{
    // The game keeps the walking speed it blends towards in Character.m_currentVel; the body's own velocity is rebuilt from it every fixed step, so both are zeroed.
    private static readonly System.Reflection.FieldInfo CurrentVelField = HarmonyLib.AccessTools.Field(typeof(Character), "m_currentVel");

    /// Stops the troll for the ride (called by RideSession.Mount right after the saddle is set up). Expected outcome: the troll's flat speed before the stop (m/s) is returned,
    /// its move direction is zero, the mod's behaviours are paused and its speed on the ground is zero; the rider's input moves it from the next frame on.
    internal float StopNow()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.StopNow", 2d)) ModLog.Every("TrollSaddle.StopNow", 2d, $"TrollSaddle.StopNow: entered (tick {System.Environment.TickCount})");
        if (_troll == null)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.StopNow:none", 2d)) ModLog.Every("TrollSaddle.StopNow:none", 2d, $"TrollSaddle.StopNow: returns 0f (no troll) (tick {System.Environment.TickCount})"); return 0f; }
        }

        Vector3 before = _troll.GetVelocity();
        float flatBefore = new Vector2(before.x, before.z).magnitude;
        _nextSuspend = 0f;
        SuspendBehaviours();
        Setting = true;
        _troll.SetMoveDir(Vector3.zero);
        Setting = false;
        _troll.SetRun(false);
        _lastMove = Vector3.zero;
        _lastRun = false;
        _autoOn = false;
        bool gameSpeed = ZeroHorizontalSpeed();
        ModLog.Info($"TrollSaddle: {_troll.name} stopped at once for the ride - flat speed {flatBefore:F2} m/s -> 0 (the game's walking speed zeroed {gameSpeed}, {_suspended.Count} behaviour(s) paused)");
        { if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.StopNow:end", 2d)) ModLog.Every("TrollSaddle.StopNow:end", 2d, $"TrollSaddle.StopNow: returns {flatBefore} (line end)"); return flatBefore; }
    }

    // Expected outcome: x and z of the game's walking speed and of the body's velocity are 0, y stays (gravity). True when the game's own speed field was found and zeroed.
    private bool ZeroHorizontalSpeed()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.ZeroHorizontalSpeed", 2d)) ModLog.Every("TrollSaddle.ZeroHorizontalSpeed", 2d, $"TrollSaddle.ZeroHorizontalSpeed: entered (tick {System.Environment.TickCount})");
        bool field = false;
        if (CurrentVelField != null && CurrentVelField.FieldType == typeof(Vector3))
        {
            Vector3 current = (Vector3)CurrentVelField.GetValue(_troll);
            CurrentVelField.SetValue(_troll, new Vector3(0f, current.y, 0f));
            field = true;
        }
        else
        {
            ModLog.Warn($"TrollSaddle: Character.m_currentVel was not found (field {(CurrentVelField == null ? "null" : "set")}, troll {(_troll == null ? "none" : _troll.name)}) - only the body's speed is zeroed on a mount (the game changed?)");
        }

        if (_body != null)
        {
            Vector3 v = _body.linearVelocity;
            _body.linearVelocity = new Vector3(0f, v.y, 0f);
        }

        { if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.ZeroHorizontalSpeed:end", 2d)) ModLog.Every("TrollSaddle.ZeroHorizontalSpeed:end", 2d, $"TrollSaddle.ZeroHorizontalSpeed: returns {field} (line end)"); return field; }
    }
}
