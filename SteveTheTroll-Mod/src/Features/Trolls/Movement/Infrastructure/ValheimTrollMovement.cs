// ValheimTrollMovement.cs - Architecture V2 (D-169): ITrollMovement on the game's MonsterAI - the same private ...

using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Movement.Infrastructure;

/// <summary>
///     Architecture V2 (D-169): ITrollMovement on the game's MonsterAI - the same private BaseAI.MoveTo / LookAt the
///     farming patch uses (cached delegates, no allocation per call).
/// </summary>
internal sealed class ValheimTrollMovement : ITrollMovement
{
    private const float MovingSpeed = 0.3f;

    /// D-171 (P9): the ONE definition of the game's private BaseAI.MoveTo / LookAt delegates (TrollFarming and
    /// TrollWaterKeep use these).
    internal static readonly Func<BaseAI, float, Vector3, float, bool, bool> MoveToFn =
        AccessTools.MethodDelegate<Func<BaseAI, float, Vector3, float, bool, bool>>(
            AccessTools.Method(typeof(BaseAI), "MoveTo"));

    internal static readonly Action<BaseAI, Vector3> LookAtFn =
        AccessTools.MethodDelegate<Action<BaseAI, Vector3>>(AccessTools.Method(typeof(BaseAI), "LookAt"));

    private readonly MonsterAI _ai;

    private readonly Character _body;

    internal ValheimTrollMovement(Character body, MonsterAI ai)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.ValheimTrollMovement", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.ValheimTrollMovement", RuleLog.StatusSeconds,
                $"ValheimTrollMovement.ValheimTrollMovement(body={body}, ai={ai})");
        }

        _body = body;
        _ai = ai;
    }

    public bool IsMoving => _body != null && _body.GetVelocity().magnitude > MovingSpeed;
    public Vector3 Position => _body.transform.position;
    public Vector3 Forward => _body.transform.forward;

    public bool MoveTo(float dt, Vector3 destination, float arriveMetres, bool run)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.MoveTo", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.MoveTo", RuleLog.StatusSeconds,
                $"ValheimTrollMovement.MoveTo(dt={dt}, destination={destination}, arriveMetres={arriveMetres}, " +
                $"run={run})");
        }

        bool moveToFn = MoveToFn(_ai, dt, destination, arriveMetres, run);
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.MoveTo:44", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.MoveTo:44", RuleLog.StatusSeconds,
                $"ValheimTrollMovement.MoveTo: returns {moveToFn}");
        }

        return moveToFn;
    }

    public void LookAt(Vector3 point)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.LookAt", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.LookAt", RuleLog.StatusSeconds, $"ValheimTrollMovement.LookAt(point={point})");
        }

        LookAtFn(_ai, point);
    }

    public bool IsLookingAt(Vector3 point, float maxDegrees)
    {
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.IsLookingAt", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.IsLookingAt", RuleLog.StatusSeconds,
                $"ValheimTrollMovement.IsLookingAt(point={point}, maxDegrees={maxDegrees})");
        }

        bool isLookingAt = _ai.IsLookingAt(point, maxDegrees);
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.IsLookingAt:56", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.IsLookingAt:56", RuleLog.StatusSeconds,
                $"ValheimTrollMovement.IsLookingAt: returns {isLookingAt}");
        }

        return isLookingAt;
    }

    public void Stop()
    {
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.Stop", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.Stop", RuleLog.StatusSeconds,
                $"ValheimTrollMovement.Stop: entered (tick {Environment.TickCount})");
        }

        // D-216: a ridden troll is steered only by the saddle; nothing of the mod's own brains may zero its move
        // direction or its run flag (the rider's Shift)
        if (TrollRiding.Is(_body))
        {
            if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.Stop:65", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ValheimTrollMovement.Stop:65", RuleLog.StatusSeconds,
                    $"ValheimTrollMovement.Stop: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _ai.StopMoving();
        // 2026-11-07 (review of full run 3, ledge walk pushed sideways): the character's own movement intent is cleared
        // as well, whatever the game's StopMoving leaves of it
        if (_body != null)
        {
            _body.SetMoveDir(Vector3.zero);
            _body.SetRun(false);
        }
    }

    /// Both private game methods were found (in-game test Startup_TamingReflection checks the same pair through
    /// TrollFarming).
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ValheimTrollMovement.SelfCheck: entered (tick {Environment.TickCount})");
        }

        bool selfCheck = MoveToFn != null && LookAtFn != null;
        if (RuleLog.IsOn() && RuleLog.Due("ValheimTrollMovement.SelfCheck:81", RuleLog.StatusSeconds))
        {
            RuleLog.Every("ValheimTrollMovement.SelfCheck:81", RuleLog.StatusSeconds,
                $"ValheimTrollMovement.SelfCheck: returns {selfCheck}");
        }

        return selfCheck;
    }
}
