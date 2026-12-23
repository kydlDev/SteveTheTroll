// TrollSaddle.Split1.cs - Size split of TrollSaddle (PROJECT_RULES 7): the members of TrollSaddle.cs that did ...

using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

// Size split of TrollSaddle (PROJECT_RULES 7): the members of TrollSaddle.cs that did not fit the 500-line limit,
// unchanged.
internal sealed partial class TrollSaddle
{
    private const float SuspendSeconds = 0.5f;

    public bool IsValid()
    {
        bool isValid = _troll != null && !_troll.IsDead();
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollSaddle.IsValid:483", RuleLog.StatusSeconds, $"TrollSaddle.IsValid: returns {isValid}");
        }

        return isValid;
    }


    /// Lab only: what the troll's animator plays (clip, normalised time, transition), whether it attacks and how fast
    /// it moves
    /// - for the big-step log.
    private string AnimState()
    {
        if (RuleLog.Due("TrollSaddle.AnimState", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.AnimState", RuleLog.StatusSeconds, $"TrollSaddle.AnimState: entered (tick {Environment.TickCount})");
        }

        Animator an = _troll != null ? _troll.GetComponentInChildren<Animator>() : null;
        if (an == null)
        {
            if (RuleLog.Due("TrollSaddle.AnimState:507", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollSaddle.AnimState:507", RuleLog.StatusSeconds,
                    $"TrollSaddle.AnimState: returns \"no animator\" (tick {Environment.TickCount})");
            }

            return "no animator";
        }

        AnimatorClipInfo[] clips = an.GetCurrentAnimatorClipInfo(0);
        string clip = clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "-";
        string animState =
            $"{clip} {an.GetCurrentAnimatorStateInfo(0).normalizedTime:F2}" +
            $"{(an.IsInTransition(0) ? " (in transition)" : "")}" +
            $"{(_human != null && _human.InAttack() ? ", attacking" : "")}, " +
            $"speed {_troll.GetVelocity().magnitude:F2} m/s";
        if (RuleLog.Due("TrollSaddle.AnimState:525", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.AnimState:525", RuleLog.StatusSeconds,
                $"TrollSaddle.AnimState: returns {animState}");
        }

        return animState;
    }


    // Lab only (user 2026-11-06 "there is some jitter still"): how smoothly the CAMERA moves while riding - sampled
    // after the game camera has been placed for the frame.
    private void CameraFrame()
    {
        if (RuleLog.Due("TrollSaddle.CameraFrame", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.CameraFrame", RuleLog.StatusSeconds,
                $"TrollSaddle.CameraFrame: entered (tick {Environment.TickCount})");
        }

        if (!_sampling || GameCamera.instance == null)
        {
            if (RuleLog.Due("TrollSaddle.CameraFrame:548", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollSaddle.CameraFrame:548", RuleLog.StatusSeconds,
                    $"TrollSaddle.CameraFrame: returns (tick {Environment.TickCount})");
            }

            return;
        }

        Vector3 c = GameCamera.instance.transform.position;
        if (_camFrames > 0 || _camLast != Vector3.zero)
        {
            _camSteps.Add(Vector3.Distance(c, _camLast));
            _camFrames++;
        }

        _camLast = c;
    }


    /// Expected outcome: the troll and the seat transform are remembered.
    internal bool Setup(Character troll, Transform seat)
    {
        _troll = troll;
        _human = troll.GetComponent<Humanoid>();
        Seat = seat;
        // 2026-11-06 (lab ride-cam: troll body interpolation None, player body Interpolate, fixed step 20 ms, frames 6
        // - 12 ms): the troll root moved in 50 Hz steps, so the seat, the rider and the camera stepped with it = the
        // jitter the user sees. A ridden troll is interpolated like the player; the old setting comes back when the
        // saddle goes.
        _body = troll.GetComponent<Rigidbody>();
        if (_body != null)
        {
            _oldInterpolation = _body.interpolation;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        ModLog.Verbose($"TrollSaddle: seat on {troll.name} at {(seat != null ? seat.name : "-")}");
        return Seat != null;
    }


    private static bool InputFree()
    {
        if (RuleLog.Due("CameraProbe.InputFree", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CameraProbe.InputFree", RuleLog.StatusSeconds, $"CameraProbe.InputFree: entered (tick {Environment.TickCount})");
        }

        bool writing = Console.IsVisible() || TextInput.IsVisible() || (Chat.instance != null && Chat.instance.HasFocus());
        bool inMenu = Menu.IsVisible() || (InventoryGui.instance != null && InventoryGui.IsVisible());
        bool free = !writing && !inMenu;
        if (RuleLog.Due("TrollSaddle.InputFree:end", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.InputFree:end", RuleLog.StatusSeconds, $"TrollSaddle.InputFree: returns {free}");
        }

        return free;
    }


    /// The mod's own troll behaviours (farming, recovery, return home, rage, slam, chase, arrival) would drive the
    /// troll under its rider; they are switched off while it is ridden and switched on again when the ride ends. New
    /// ones that start meanwhile (an order, a hit) are caught within half a second.
    private void SuspendBehaviours()
    {
        if (Time.time < _nextSuspend || _troll == null)
        {
            if (RuleLog.Due("CameraProbe.SuspendBehaviours:608", RuleLog.StatusSeconds))
            {
                RuleLog.Every("CameraProbe.SuspendBehaviours:608", RuleLog.StatusSeconds,
                    $"CameraProbe.SuspendBehaviours: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _nextSuspend = Time.time + SuspendSeconds;
        foreach (MonoBehaviour mb in _troll.GetComponents<MonoBehaviour>())
        {
            string ns = mb.GetType().Namespace;
            if (mb.enabled && ns != null && ns.StartsWith("SteveTheTroll.Features.Trolls.", StringComparison.Ordinal) &&
                !mb.GetType().Name.StartsWith("Backpack", StringComparison.Ordinal))
            {
                mb.enabled = false;
                if (!_suspended.Contains(mb))
                {
                    _suspended.Add(mb);
                }

                ModLog.Info($"TrollSaddle: {mb.GetType().Name} paused on the ridden {_troll.name}");
            }
        }
    }


    [DefaultExecutionOrder(32000)]
    private sealed class CameraProbe : MonoBehaviour
    {
        internal TrollSaddle Owner;

        private void LateUpdate()
        {
            if (RuleLog.Due("CameraProbe.LateUpdate", RuleLog.StatusSeconds))
            {
                RuleLog.Every("CameraProbe.LateUpdate", RuleLog.StatusSeconds,
                    $"CameraProbe.LateUpdate: entered (tick {Environment.TickCount})");
            }

            if (Owner != null)
            {
                Owner.CameraFrame();
            }
        }
    }
}
