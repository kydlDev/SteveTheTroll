// CameraSteady.cs - User 2026-12-11: riding a club troll, the camera sometimes moves weirdly to the side ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Riding.Domain;

/// <summary>
///     User 2026-12-11: riding a club troll, the camera sometimes moves weirdly to the side in attacks (dizzy). The
///     game's camera sits on the rider's HEAD, which leans with the seat (SeatTilt), and rolls to the rider's model
///     (GameCamera.ApplyCameraTilt, attached). While riding the camera gets no roll and its head anchor is eased in the
///     troll's own space.
/// </summary>
internal static class CameraSteady
{
    /// Time constant (s) with which the camera's head anchor follows the real head while riding: long enough to swallow
    /// a 0.3 s swing, short enough that walking does not lag.
    internal const float Seconds = 0.35f;

    /// Share (0..1) of the way the eased anchor moves to the real head this frame. Expected outcomes: 0 for dt or
    /// seconds not positive (first frame, paused), 1 - e^(-dt/seconds) otherwise.
    internal static float Share(float dt, float seconds)
    {
        if (RuleLog.Due("CameraSteady.Share", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CameraSteady.Share", RuleLog.StatusSeconds,
                $"CameraSteady.Share(dt={dt}, seconds={seconds})");
        }

        if (dt <= 0f || seconds <= 0f)
        {
            if (RuleLog.Due("CameraSteady.Share:22", RuleLog.StatusSeconds))
            {
                RuleLog.Every("CameraSteady.Share:22", RuleLog.StatusSeconds,
                    $"CameraSteady.Share: returns 0f - inputs (dt={dt}, seconds={seconds})");
            }

            return 0f;
        }

        float share = 1f - (float)Math.Exp(-dt / seconds);
        if (RuleLog.Due("CameraSteady.Share:25", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CameraSteady.Share:25", RuleLog.StatusSeconds, $"CameraSteady.Share: returns {share}");
        }

        return share;
    }
}
