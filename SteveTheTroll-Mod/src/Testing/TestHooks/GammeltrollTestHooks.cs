// GammeltrollTestHooks.cs - T-220 (user 2026-12-11): hooks of attack-key-gammeltroll. The Petrified Gammeltroll ...

using KydlCore.Common;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     T-220 (user 2026-12-11): hooks of attack-key-gammeltroll. The Petrified Gammeltroll (TrollFrost_Dead) is a 22 m
///     concave mesh: the test player stands next to one of its legs and looks at it, then the REAL attack key (pressKey
///     Mouse3) and the real camera ray do the rest.
/// </summary>
internal static class GammeltrollTestHooks
{
    private const float RayStart = 40f, LegDirections = 24f;

    private static Vector3 _leg;

    /// The player stands `metres` from the surface of the target's biggest mesh at `height` m above the ground and
    /// looks at that surface point (the leg). Expected outcome: the surface point, "no surface" when no ray met it.
    [TestHook("stt.standNearLeg")]
    private static string StandNearLeg(GameObject target, float metres, float height)
    {
        Player p = Player.m_localPlayer;
        Collider col = null;
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
        {
            if (c != null && !c.isTrigger && (col == null || c.bounds.size.sqrMagnitude > col.bounds.size.sqrMagnitude))
            {
                col = c;
            }
        }

        if (col == null)
        {
            ModLog.Warn("GammeltrollTestHooks: " + target.name + " has no collider");
            return "no collider";
        }

        Vector3 centre = col.bounds.center;
        float y = ZoneSystem.instance.GetGroundHeight(centre) + height;
        Vector3 toPlayer = p.transform.position - centre;
        toPlayer.y = 0f;
        Vector3 best = Vector3.zero;
        Vector3 bestDir = Vector3.zero;
        float bestDot = -2f;
        for (int i = 0; i < LegDirections; i++)
        {
            float a = i * Mathf.PI * 2f / LegDirections;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 from = new Vector3(centre.x, y, centre.z) + dir * RayStart;
            var ray = new Ray(from, -dir);
            if (col.Raycast(ray, out RaycastHit hit, RayStart * 2f) && Vector3.Dot(dir, toPlayer.normalized) > bestDot)
            {
                bestDot = Vector3.Dot(dir, toPlayer.normalized);
                best = hit.point;
                bestDir = dir;
            }
        }

        if (bestDot < -1f)
        {
            ModLog.Warn("GammeltrollTestHooks: no surface of " + target.name + " at " + height.ToString("F1") + " m");
            return "no surface";
        }

        _leg = best;
        Vector3 stand = best + bestDir * metres;
        stand.y = ZoneSystem.instance.GetGroundHeight(stand) + 0.5f;
        p.TeleportTo(stand, Quaternion.LookRotation(-bestDir), false);
        ModLog.Info("GammeltrollTestHooks: player stands " + metres.ToString("F1") + " m from the leg of " +
                    target.name + " at " + best.ToString("F1") + " (ground " + stand.ToString("F1") + ")");
        return best.ToString("F1");
    }

    /// The player looks at the leg point of stt.standNearLeg with the real look direction. Expected outcome: the pitch
    /// in degrees.
    [TestHook("stt.lookAtLeg")]
    private static float LookAtLeg()
    {
        Player p = Player.m_localPlayer;
        Vector3 dir = (_leg - p.GetEyePoint()).normalized;
        p.SetLookDir(dir);
        float pitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
        ModLog.Info("GammeltrollTestHooks: player looks at the leg point " + _leg.ToString("F1") + ", pitch " +
                    pitch.ToString("F0"));
        return pitch;
    }

    /// Where the 3rd-person camera is and where it looks (the attack key's ray starts there). Expected outcome: the
    /// text.
    [TestHook("stt.cameraState")]
    private static string CameraState()
    {
        Transform cam = GameCamera.instance != null ? GameCamera.instance.transform : null;
        Player p = Player.m_localPlayer;
        string text = cam == null
            ? "no camera"
            : "camera " + cam.position.ToString("F1") + " forward " + cam.forward.ToString("F2") + ", eyes " +
              p.GetEyePoint().ToString("F1") + ", look " + p.GetLookDir().ToString("F2") + ", player " +
              p.transform.position.ToString("F1");
        ModLog.Info("GammeltrollTestHooks: " + text);
        return text;
    }
}
