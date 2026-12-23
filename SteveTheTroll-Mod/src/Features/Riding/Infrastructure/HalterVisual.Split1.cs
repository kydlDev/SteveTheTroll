// HalterVisual.Split1.cs - Size split of HalterVisual (PROJECT_RULES 7): the members of HalterVisual.cs that did ...

using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

// Size split of HalterVisual (PROJECT_RULES 7): the members of HalterVisual.cs that did not fit the 500-line limit,
// unchanged.
internal sealed partial class HalterVisual
{
    private const float CheekWidth = 1.05f;
    private const float CheekHeight = 6.6f;
    private const float CheekForward = 0.55f;
    private const float MouthWidth = 0.7f;
    private const float MouthHeight = 6.85f;
    private const float MouthForward = 0.28f;

    private const int MouthPoint = 3;
    private const float SagShape = 4f;
    private const int LastPoint = 4;
    private const int CheekPoint = 2;
    private const float NeckWidth = 1.25f;

    private void Apply()
    {
        if (RuleLog.Due("HalterVisual.Apply", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterVisual.Apply", RuleLog.StatusSeconds,
                $"HalterVisual.Apply: entered (tick {Environment.TickCount})");
        }

        _body.localPosition = _bodyBase + _body.parent.InverseTransformVector(World(ModSettings.RideBodyX.Value,
            ModSettings.RideBodyY.Value, ModSettings.RideBodyZ.Value));
        _head.localPosition = _headBase + _head.parent.InverseTransformVector(World(ModSettings.RideHeadX.Value,
            ModSettings.RideHeadY.Value, ModSettings.RideHeadZ.Value));
        // the anchor's place in the troll's own space (the rider is pinned to the seat every frame in LateUpdate); the
        // offsets are in the troll's axes. A walking troll is followed exactly, a standing one eased (D-202): its
        // random idle clips move the spine fast and far, the rider jumped up to 22 cm in a frame
        Vector3 target = _troll.transform.InverseTransformPoint(SeatAnchor.position);
        float dt = Time.deltaTime;
        float speed = GroundSpeed(dt);
        // D-208: eased AND capped in speed, so a huge gap to the bone (the Candy idle) cannot throw the rider in one
        // frame D-214: ... but never while the troll swings or staggers: the game pins the rider to the saddle exactly,
        // and the basket on the bone moves with the animation
        if (_troll.InAttack() || _troll.IsStaggering())
        {
            _exactUntil = Time.time + SeatFollow.DeliberateHoldSeconds;
        }

        // D-222 (user 2026-11-10 10:37: "the player's ass is not glued to the chair ... the chair follows the troll but
        // the player goes too much forward and slides into the troll"): the chair hangs on the bone and moves with
        // every idle sway; with the glue on (Tunable SeatGlue, default) the seat point is ON the bone in every frame -
        // the easing of D-202 / D-207 / D-208 let the chair leave the rider. `swinging` = a real attack / stagger (the
        // rest pose never learns from it)
        bool glued = ModSettings.RideSeatGlue.Value;
        bool swinging = Time.time < _exactUntil;
        bool deliberate = glued || swinging;
        if (_mountedAt < 0f)
        {
            _mountedAt = Time.time;
        }

        _seatSmooth = Vector3.MoveTowards(_seatSmooth,
            Vector3.Lerp(_seatSmooth, target, SeatFollow.Share(speed, dt, deliberate)),
            SeatFollow.MaxStep(speed, dt, deliberate));
        AnchorGap = Vector3.Distance(_troll.transform.TransformPoint(_seatSmooth), SeatAnchor.position);
        SeatPoint.localPosition = _seatSmooth + new Vector3(ModSettings.RideSeatX.Value + _centring.FixX,
            ModSettings.RideSeatY.Value, ModSettings.RideSeatZ.Value + _centring.FixZ);
        // T-217 R3: the basket is on the bone and leans with it in a swing; the rider leans the same way (against the
        // bone's rest pose) while the animation is deliberate, and keeps the fixed rotation otherwise. Pose authority
        // (R4): this component owns the rider's pose - the game's Player.UpdateAttach copies the same seat point in its
        // own step, and the Vector3 given to Player.AttachStart is the DISMOUNT offset (m_detachOffset), not a seat
        // offset
        Quaternion anchorRot = Quaternion.Inverse(_troll.transform.rotation) * SeatAnchor.rotation;
        if (!_hasRest)
        {
            _restRot = anchorRot;
            _hasRest = true;
        }

        float restShare = glued
            ? SeatTilt.GluedRestShare(Time.time - _mountedAt, swinging, dt)
            : SeatTilt.RestShare(deliberate, dt);
        _restRot = Quaternion.Slerp(_restRot, anchorRot, restShare);
        _tiltWeight = SeatTilt.Weight(_tiltWeight, deliberate, dt);
        var lean = Quaternion.Slerp(Quaternion.identity, anchorRot * Quaternion.Inverse(_restRot),
            SeatTilt.Applied(_tiltWeight, ModSettings.RideSeatTilt.Value));
        LeanDeg = Quaternion.Angle(Quaternion.identity, lean);
        SeatPoint.localRotation = lean * Quaternion.Euler(ModSettings.RideRiderPitch.Value,
            ModSettings.RideRiderYaw.Value, -ModSettings.RideRiderRoll.Value);
        SeatWidth();
        for (int i = 0; i < CheekPoint; i++)
        {
            Rein(i);
        }
    }

    /// How fast the troll moved over the ground since the last frame (m/s).
    private float GroundSpeed(float dt)
    {
        Vector3 trollPos = _troll.transform.position;
        float speed = _hasLastPos && dt > 0f
            ? new Vector2(trollPos.x - _lastPos.x, trollPos.z - _lastPos.z).magnitude / dt
            : 0f;
        _lastPos = trollPos;
        _hasLastPos = true;
        return RuleLog.Decision("HalterVisual.GroundSpeed", speed);
    }


    // One rein: the line runs ring -> three waypoints outside the head and neck -> hand, sagging a little. 2026-11-06
    // (user: the reins must go around the neck, not into it, and hook on the outside of the rings): the waypoints are
    // in the halter's own space, the troll has no collision for a line.
    private void Rein(int i)
    {
        LineRenderer lr = _lines[i];
        if (lr != null && _leashFrom[i] != null && _leashTo[i] != null)
        {
            Vector3 a = _leashFrom[i].position;
            Vector3 b = _leashTo[i].position;
            float side = i == 0 ? -1f : 1f;
            float wide = ModSettings.RideReinWiden.Value;
            Vector3[] way = _way;
            way[0] = a;
            way[1] = _head.TransformPoint(new Vector3(side * NeckWidth * wide, 6.25f, 1.25f));
            way[CheekPoint] = _head.TransformPoint(new Vector3(side * CheekWidth * wide, CheekHeight, CheekForward));
            way[MouthPoint] = _head.TransformPoint(new Vector3(side * MouthWidth * wide, MouthHeight, MouthForward));
            way[LastPoint] = b;
            int lastWay = way.Length - 1;
            float sag = ModSettings.RideLeashSag.Value * (b - way[lastWay - 1]).magnitude;
            for (int k = 0; k < lr.positionCount; k++)
            {
                float u = k / (float)(lr.positionCount - 1) * lastWay;
                int sg = Mathf.Min(lastWay - 1, (int)u);
                float lt = u - sg;
                Vector3 pos = CatmullRom(way[Mathf.Max(sg - 1, 0)], way[sg], way[sg + 1],
                    way[Mathf.Min(sg + 2, lastWay)], lt);
                if (sg == lastWay - 1)
                {
                    pos += Vector3.down * (sag * SagShape * lt * (1f - lt));
                }

                lr.SetPosition(k, pos);
            }

            lr.widthMultiplier = ModSettings.RideLeashWidth.Value;
        }

        if (RuleLog.Due("HalterVisual.Rein:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterVisual.Rein:0", RuleLog.StatusSeconds,
                $"HalterVisual.Rein: done - inputs (i={i}, line={lr})");
        }
    }


    /// Takes the halter off again (parts and component). Expected outcome: the troll looks as before.
    internal void Remove()
    {
        if (RuleLog.Due("HalterVisual.Remove", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterVisual.Remove", RuleLog.StatusSeconds,
                $"HalterVisual.Remove: entered (tick {Environment.TickCount})");
        }

        if (_body != null)
        {
            Destroy(_body.gameObject);
        }

        if (_head != null)
        {
            Destroy(_head.gameObject);
        }

        Destroy(this);
    }


    /// Checks every renderer of the halter and logs what could come out pink in game: a slot without a material (the
    /// bit and the chest rings had none once), or a shader the player cannot run. Expected outcome: nothing is changed;
    /// the log says "all materials ok" when the bundle is fine.
    private static void FixShaders(Transform root)
    {
        int bad = 0;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || m.shader == null || !m.shader.isSupported)
                {
                    bad++;
                    WarnPink(r, m, bad);
                }
            }
        }

        ModLog.Info(
            $"HalterVisual: {(bad == 0 ? "all materials ok" : $"{bad} material slot(s) will show pink")} on " +
            $"{root.name}");
    }


    // Warns about the first three slots that will show pink.
    private static void WarnPink(Renderer r, Material m, int count)
    {
        if (count <= MouthPoint)
        {
            string what = m == null ? "no material" : $"material {m.name} with an unsupported shader";
            ModLog.Warn($"HalterVisual: renderer {r.name} has {what} - it will show pink");
        }
    }


    /// The first transform named `name` under `root` (inactive children included). Expected outcome: true with the
    /// transform, or false with null when no child has that name.
    internal static bool TryFindDeep(Transform root, string name, out Transform found)
    {
        found = null;
        if (RuleLog.Due("HalterVisual.TryFindDeep", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterVisual.TryFindDeep", RuleLog.StatusSeconds,
                $"HalterVisual.TryFindDeep(root={root}, name={name})");
        }

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name)
            {
                found = t;
                break;
            }
        }

        bool hasFound = found != null;
        if (RuleLog.Due("HalterVisual.TryFindDeep:result", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterVisual.TryFindDeep:result", RuleLog.StatusSeconds,
                $"HalterVisual.TryFindDeep: returns {hasFound} - name={name}, found={found}");
        }

        return hasFound;
    }
}
