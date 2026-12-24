// T220TestHooks.cs - Hooks of the T-220 tests (2026-12-11): the first wild troll, the 3 m follow spacing ...

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     Hooks of the T-220 tests (2026-12-11): the first wild troll, the 3 m follow spacing and the steady riding
///     camera.
/// </summary>
internal static partial class TestHooks
{
    private const float NearestTroll = 45f;
    private const float FarthestTroll = 56f;

    private const float MillimetresPerMetre = 1000f;
    private const float TenthsPerDegree = 10f;
    private const float NearPlayerMetres = 80f;
    private const float ViewDegrees = 60f;

    /// 1 when a WILD (not tamed) troll stands 45 .. 56 m from the player (flat) and in front of the player (within 60
    /// degrees of where he looks), else 0.
    [TestHook("stt.wildTrollAhead")]
    private static int WildTrollAhead()
    {
        Player p = Player.m_localPlayer;
        Vector3 fwd = p.transform.forward;
        fwd.y = 0f;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c.IsDead() || c.IsTamed() || !TrollTaming.IsTroll(c))
            {
                continue;
            }

            Vector3 to = c.transform.position - p.transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d >= NearestTroll && d <= FarthestTroll && Vector3.Angle(fwd, to) <= ViewDegrees)
            {
                ModLog.Info("T220TestHooks: wild troll " + d.ToString("F1", CultureInfo.InvariantCulture)
                                                         + " m from the player, " +
                                                         Vector3.Angle(fwd, to).ToString("F0",
                                                             CultureInfo.InvariantCulture)
                                                         + " degrees off his view");
                return 1;
            }
        }

        return 0;
    }

    /// The player's living tamed trolls as the registry knows them (near and far) - the number the first-troll rule
    /// looks at.
    [TestHook("stt.livingTrolls")]
    private static int LivingTrolls()
    {
        return TrollRegistry.LivingCount();
    }

    /// How many wild trolls are within 80 m of the player.
    [TestHook("stt.wildTrollCount")]
    private static int WildTrollCount()
    {
        Player p = Player.m_localPlayer;
        int n = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            bool wild = c != null && !c.IsDead() && !c.IsTamed() && TrollTaming.IsTroll(c);
            if (wild && (c.transform.position - p.transform.position).magnitude <= NearPlayerMetres)
            {
                n++;
            }
        }

        return n;
    }

    /// Removes the wild trolls within 80 m of the player (the first-troll test ends with this). Expected outcome: how
    /// many.
    [TestHook("stt.removeWildTrolls")]
    private static int RemoveWildTrolls()
    {
        Player p = Player.m_localPlayer;
        var found = new List<Character>();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && !c.IsTamed() && TrollTaming.IsTroll(c) &&
                (c.transform.position - p.transform.position).magnitude <= NearPlayerMetres)
            {
                found.Add(c);
            }
        }

        foreach (Character c in found)
        {
            ZNetScene.instance.Destroy(c.gameObject);
        }

        return found.Count;
    }

    /// Flat distance between two trolls in centimetres.
    [TestHook("stt.gapCm")]
    private static int GapCm(GameObject a, GameObject b)
    {
        Vector3 d = a.transform.position - b.transform.position;
        d.y = 0f;
        return Mathf.RoundToInt(d.magnitude * CentimetresPerMetre);
    }

    /// Flat distance from a troll to the player in centimetres.
    [TestHook("stt.gapToPlayerCm")]
    private static int GapToPlayerCm(GameObject troll)
    {
        Vector3 d = troll.transform.position - Player.m_localPlayer.transform.position;
        d.y = 0f;
        return Mathf.RoundToInt(d.magnitude * CentimetresPerMetre);
    }

    /// Starts (on = 1) or stops (0) the camera sampler on the player: every frame it notes the camera's roll and how
    /// far the camera moved in the TROLL's own space. Expected outcome: 1 while sampling.
    [TestHook("stt.cameraSample")]
    private static int CameraSample(GameObject troll, int on)
    {
        Player p = Player.m_localPlayer;
        CameraSampler s = p.GetComponent<CameraSampler>();
        if (on == 0)
        {
            if (s != null)
            {
                s.Active = false;
            }

            return 0;
        }

        if (s == null)
        {
            s = p.gameObject.AddComponent<CameraSampler>();
        }

        s.Begin(troll.transform);
        return 1;
    }

    /// The largest roll of the camera while sampled, in tenths of a degree (0 = always level).
    [TestHook("stt.cameraMaxRollTenths")]
    private static int CameraMaxRollTenths()
    {
        CameraSampler s = Player.m_localPlayer.GetComponent<CameraSampler>();
        return s == null ? -1 : Mathf.RoundToInt(s.MaxRoll * TenthsPerDegree);
    }

    /// The largest movement of the camera between two frames in the troll's own space while sampled, in millimetres.
    [TestHook("stt.cameraMaxStepMm")]
    private static int CameraMaxStepMm()
    {
        CameraSampler s = Player.m_localPlayer.GetComponent<CameraSampler>();
        return s == null ? -1 : Mathf.RoundToInt(s.MaxStep * MillimetresPerMetre);
    }

    /// How many frames the sampler saw.
    [TestHook("stt.cameraFrames")]
    private static int CameraFrames()
    {
        CameraSampler s = Player.m_localPlayer.GetComponent<CameraSampler>();
        return s == null ? -1 : s.Frames;
    }
}

/// <summary>
///     TEST ONLY: samples the game camera every frame (roll, and its step in the sampled troll's space) for the
///     steady-camera test.
/// </summary>
internal sealed class CameraSampler : MonoBehaviour
{
    internal bool Active;
    internal int Frames;
    internal float MaxRoll;
    internal float MaxStep;
    private bool _has;
    private Vector3 _last;
    private Transform _troll;

    private void LateUpdate()
    {
        if (!Active || GameCamera.instance == null || _troll == null)
        {
            return;
        }

        Transform cam = GameCamera.instance.transform;
        float roll = Mathf.Abs(Mathf.Asin(Mathf.Clamp(cam.right.y, -1f, 1f)) * Mathf.Rad2Deg);
        MaxRoll = Mathf.Max(MaxRoll, roll);
        Vector3 local = _troll.InverseTransformPoint(cam.position);
        if (_has)
        {
            MaxStep = Mathf.Max(MaxStep, (local - _last).magnitude);
        }

        _last = local;
        _has = true;
        Frames++;
    }

    internal void Begin(Transform troll)
    {
        _troll = troll;
        _has = false;
        MaxRoll = 0f;
        MaxStep = 0f;
        Frames = 0;
        Active = true;
    }
}
