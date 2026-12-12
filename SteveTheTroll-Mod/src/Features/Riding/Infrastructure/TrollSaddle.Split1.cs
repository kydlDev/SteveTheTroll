using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

// Size split of TrollSaddle (PROJECT_RULES 7): the members of TrollSaddle.cs that did not fit the 500-line limit, unchanged.
internal sealed partial class TrollSaddle
{

    public bool IsValid()
    {
        {
            bool isValid = _troll != null && !_troll.IsDead();
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollSaddle.IsValid:483", 2d, $"TrollSaddle.IsValid: returns {isValid} (line 483)");
            }

            return isValid;
        }
    }


    /// Lab only: what the troll's animator plays (clip, normalised time, transition), whether it attacks and how fast
    /// it moves
    /// - for the big-step log.
    private string AnimState()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.AnimState", 2d))
        {
            ModLog.Every("TrollSaddle.AnimState", 2d, $"TrollSaddle.AnimState: entered (tick {Environment.TickCount})");
        }

        Animator an = _troll != null ? _troll.GetComponentInChildren<Animator>() : null;
        if (an == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.AnimState:507", 2d))
                {
                    ModLog.Every("TrollSaddle.AnimState:47", 2d,
                        $"TrollSaddle.AnimState: returns \"no animator\" (line 507) (tick {Environment.TickCount})");
                }

                return "no animator";
            }
        }

        AnimatorClipInfo[] clips = an.GetCurrentAnimatorClipInfo(0);
        string clip = clips.Length > 0 && clips[0].clip != null ? clips[0].clip.name : "-";
        {
            string animState =
                $"{clip} {an.GetCurrentAnimatorStateInfo(0).normalizedTime:F2}" +
                $"{(an.IsInTransition(0) ? " (in transition)" : "")}" +
                $"{(_human != null && _human.InAttack() ? ", attacking" : "")}, " +
                $"speed {_troll.GetVelocity().magnitude:F2} m/s";
            if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.AnimState:525", 2d))
            {
                ModLog.Every("TrollSaddle.AnimState:52", 2d,
                    $"TrollSaddle.AnimState: returns {animState} (line 525)");
            }

            return animState;
        }
    }


    // Lab only (user 2026-11-06 "there is some jitter still"): how smoothly the CAMERA moves while riding - sampled
    // after the game camera has been placed for the frame.
    private void CameraFrame()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.CameraFrame", 2d))
        {
            ModLog.Every("TrollSaddle.CameraFrame", 2d,
                $"TrollSaddle.CameraFrame: entered (tick {Environment.TickCount})");
        }

        if (!_sampling || GameCamera.instance == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.CameraFrame:548", 2d))
                {
                    ModLog.Every("TrollSaddle.CameraFrame:209", 2d,
                        $"TrollSaddle.CameraFrame: returns (line 548) (tick {Environment.TickCount})");
                }

                return;
            }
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
        if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.InputFree", 2d))
        {
            ModLog.Every("CameraProbe.InputFree", 2d, $"CameraProbe.InputFree: entered (tick {Environment.TickCount})");
        }

        return !(Chat.instance != null && Chat.instance.HasFocus()) && !Console.IsVisible() && !Menu.IsVisible() &&
               !(InventoryGui.instance != null && InventoryGui.IsVisible()) && !TextInput.IsVisible();
    }


    /// The mod's own troll behaviours (farming, recovery, return home, rage, slam, chase, arrival) would drive the
    /// troll under its rider; they are switched off while it is ridden and switched on again when the ride ends. New
    /// ones that start meanwhile (an order, a hit) are caught within half a second.
    private void SuspendBehaviours()
    {
        if (Time.time < _nextSuspend || _troll == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.SuspendBehaviours:608", 2d))
                {
                    ModLog.Every("CameraProbe.SuspendBehaviours:284", 2d,
                        $"CameraProbe.SuspendBehaviours: returns (line 608) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        _nextSuspend = Time.time + 0.5f;
        foreach (MonoBehaviour mb in _troll.GetComponents<MonoBehaviour>())
        {
            string ns = mb.GetType().Namespace;
            if (mb.enabled && ns != null && ns.StartsWith("SteveTheTroll.Features.Trolls.") &&
                !mb.GetType().Name.StartsWith("Backpack"))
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
            if (RuleLog.IsOn() && ModLog.IsDue("CameraProbe.LateUpdate", 2d))
            {
                ModLog.Every("CameraProbe.LateUpdate", 2d,
                    $"CameraProbe.LateUpdate: entered (tick {Environment.TickCount})");
            }

            if (Owner != null)
            {
                Owner.CameraFrame();
            }
        }
    }
}
