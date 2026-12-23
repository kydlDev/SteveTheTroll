// RidingTestHooks.Part2.cs - more members of RidingTestHooks (class split: no class over 500 lines)

using System.Globalization;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

internal static partial class RidingTestHooks
{
    /// T-217 R1: how often an autonomous driver (farming, recovery, idle, return, rage, chase, slam) was refused on a
    /// ridden troll since stt.riddenGateReset. Expected outcome: above 0 when a busy troll is mounted (its brains asked
    /// and were refused), together with stt.rideForeignMoveSets == 0 and no drift.
    [TestHook("stt.riddenGateRefusals")]
    private static int GateRefusals()
    {
        return RiddenGate.Refusals;
    }

    /// T-217 R1: starts both counts again - the gate refusals and the foreign move-direction sets
    /// (stt.rideForeignMoveSets). Expected outcome: 0.
    [TestHook("stt.riddenGateReset")]
    private static int GateReset()
    {
        TrollSaddle.ForeignMoveSets = 0;
        return RiddenGate.ResetRefusals();
    }

    /// T-217 R2, negative test only (meta-ride-shove-fails): moves the ridden troll's root `metres` forward by writing
    /// transform.position and Rigidbody.position directly, exactly what TrollRecovery.LedgeStep did under the rider in
    /// the manual test. Expected outcome: the metres moved; the standing watch must call it Drifting.
    [TestHook("stt.rideShove")]
    private static float Shove(GameObject troll, float metres)
    {
        Vector3 before = troll.transform.position;
        Vector3 target = before + troll.transform.forward * metres;
        troll.transform.position = target;
        Rigidbody body = troll.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.position = target;
            body.linearVelocity = Vector3.zero;
        }

        float moved = Vector3.Distance(before, troll.transform.position);
        ModLog.Info(
            $"RidingTestHooks: rideShove moved the root of {troll.name} by {moved:F2} m (asked {metres:F2} m) from " +
            $"{before:F1} - a deliberate foreign root write for the negative test");
        return moved;
    }

    [TestHook("stt.rideAnchorGap")]
    private static int AnchorGap(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.RoundToInt(s.AnchorGapCm);
    }

    /// D-214: the same, counted only in frames where the troll was attacking. Expected outcome: at most 2 cm - the seat
    /// follows an attack exactly.
    [TestHook("stt.rideAnchorGapAttack")]
    private static int AnchorGapAttack(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.RoundToInt(s.AnchorGapAttackCm);
    }

    /// D-214: how many sampled frames the ridden troll spent in an attack (a gap of 0 over 0 frames proves nothing).
    [TestHook("stt.rideAttackFrames")]
    private static int AttackFrames(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : s.AttackFrames;
    }

    /// D-214: the saddle presses the attack button by itself (on = 1) or stops (0). Expected outcome: the ridden troll
    /// swings again and again while on.
    [TestHook("stt.rideAttack")]
    private static string RideAttack(GameObject troll, int on)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        if (s == null)
        {
            return "no saddle";
        }

        s.TestAttack = on != 0;
        return $"attack {s.TestAttack}";
    }
}
