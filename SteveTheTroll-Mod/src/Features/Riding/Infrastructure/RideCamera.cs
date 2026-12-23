// RideCamera.cs - User 2026-12-11: a steady camera while riding (see CameraSteady). Called every frame ...

using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     User 2026-12-11: a steady camera while riding (see CameraSteady). Called every frame from the GameCamera patch:
///     returns at once when nobody rides.
/// </summary>
internal static class RideCamera
{
    private static Vector3 _headLocal;
    private static bool _has;

    /// Expected outcome: true when the camera was steadied this frame (rolled level, head anchor eased), false when not
    /// riding / the setting is off (state reset).
    internal static bool Steady(float dt, ref Vector3 pos, ref Quaternion rot)
    {
        Character troll = RideSession.Troll;
        Player me = Player.m_localPlayer;
        if (troll == null || me == null || !me.IsAttached() || !ModSettings.RideCameraSteady.Value)
        {
            _has = false;
            if (RuleLog.IsOn() && RuleLog.Due("RideCamera.Steady:20", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RideCamera.Steady:20", RuleLog.StatusSeconds,
                    $"RideCamera.Steady: returns false - not steadied (troll={troll}, player={me}, " +
                    $"setting={ModSettings.RideCameraSteady.Value})");
            }

            return false;
        }

        Vector3 head = me.GetHeadPoint();
        Vector3 local = troll.transform.InverseTransformPoint(head);
        float share = CameraSteady.Share(dt, CameraSteady.Seconds);
        _headLocal = _has ? Vector3.Lerp(_headLocal, local, share) : local;
        _has = true;
        Vector3 eased = troll.transform.TransformPoint(_headLocal);
        pos += eased - head;
        rot = Quaternion.LookRotation(rot * Vector3.forward, Vector3.up);
        if (RuleLog.IsOn() && RuleLog.Due("RideCamera.Steady:36", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideCamera.Steady:36", RuleLog.StatusSeconds,
                $"RideCamera.Steady: returns true - head moved {(eased - head).magnitude:F3} m back towards the " +
                $"eased anchor (share {share:F3}), rolled level");
        }

        return true;
    }
}
