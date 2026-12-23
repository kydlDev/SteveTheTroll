// RidingTestHooks.Steer.cs - Steering and drive hooks of the rideable troll (split from RidingTestHooks.cs for the ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Riding.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     Steering and drive hooks of the rideable troll (split from RidingTestHooks.cs for the 500-line class limit,
///     G04).
/// </summary>
internal static partial class RidingTestHooks
{
    private const int RunForward = 2;

    /// The rider is centred AND the chair has stopped swaying (the walk animation of a troll mounted while it walked
    /// blends out for seconds, a repeat run a38sttfix showed the chair +-25 cm). Expected outcome: true a few seconds
    /// after the mount.
    [TestHook("stt.rideSettled")]
    private static bool RideSettled(GameObject troll)
    {
        HalterVisual v = troll.GetComponent<HalterVisual>();
        bool settled = v != null && v.Centred && v.Calm;
        ModLog.Info(
            $"RidingTestHooks: rideSettled {troll.name} -> {settled} (centred {v != null && v.Centred}, " +
            $"calm {v != null && v.Calm})");
        return settled;
    }

    /// The biggest jump of the rider inside the troll's frame between two frames, in cm (a shaking rider jumps).
    [TestHook("stt.rideStep")]
    private static int Step(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        return s == null ? -1 : Mathf.RoundToInt(s.StepCm);
    }

    /// The rider presses W (local input 0,0,1) while the camera looks along +X (east): the saddle must send the troll
    /// east. Returns the troll's move direction as text.
    [TestHook("stt.rideSteerW")]
    private static string SteerW(GameObject troll, int lookEast)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        if (s == null)
        {
            return "no saddle";
        }

        s.ApplyControlls(new Vector3(0f, 0f, 1f), lookEast != 0 ? Vector3.right : Vector3.back, false, false, false);
        return s.LastMove.ToString("F2", CultureInfo.InvariantCulture);
    }

    /// S alone (local 0,0,-1): the troll stops instead of walking backwards. Returns the move direction as text.
    [TestHook("stt.rideSteerS")]
    private static string SteerS(GameObject troll)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        if (s == null)
        {
            return "no saddle";
        }

        s.ApplyControlls(new Vector3(0f, 0f, -1f), Vector3.right, false, false, false);
        return s.LastMove.ToString("F2", CultureInfo.InvariantCulture);
    }

    /// Steers the ridden troll by itself: 0 = off, 1 = forward (what W does). Expected outcome: the saddle drives the
    /// troll while on.
    [TestHook("stt.rideDrive")]
    private static string Drive(GameObject troll, int forward)
    {
        TrollSaddle s = troll.GetComponent<TrollSaddle>();
        if (s == null)
        {
            return "no saddle";
        }

        s.TestDrive = forward != 0;
        s.TestRun = forward == RunForward;
        TrollSaddle.ForeignMoveSets = 0;
        return $"drive {s.TestDrive}, run {s.TestRun}";
    }
}
