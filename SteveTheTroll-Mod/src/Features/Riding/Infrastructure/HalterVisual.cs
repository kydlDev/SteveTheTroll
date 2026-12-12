using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Integrations.Unity;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     T-213: what a ridden troll wears. The bundle prefab HalterParts has BodyParts (the leather X, seat straps, seat;
///     exported in the Spine1 bone's local space) and HeadParts (bit, side rings, anchors for the two leashes; Head
///     bone space). They are re-parented onto those bones, so they move with the troll's animation. The leash is a
///     leather line from each ring to the rider's hand. All placement offsets are Tunables (KydlTools, F7) read every
///     frame. Local only: other players do not see the halter yet.
/// </summary>
[DefaultExecutionOrder(-1000)]
internal sealed class HalterVisual : MonoBehaviour
{
    private readonly Transform[] _leashFrom = new Transform[2];
    private readonly Transform[] _leashTo = new Transform[2];
    private readonly LineRenderer[] _lines = new LineRenderer[2];

    // the seat parts are made narrower / wider along the troll's left-right axis (their own X); the base scale is
    // remembered once
    private readonly Dictionary<Transform, Vector3> _seatScale = new();

    private readonly Vector3[]
        _way = new Vector3[5]; // T-217 R8: the rein waypoints, reused (two new arrays per frame before)

    private Vector3 _bodyBase, _headBase, _seatSmooth, _lastPos;

    // 2026-11-15 (user: "force the player's position always to be centered on the chair at the moment of mounting",
    // "the back of the player goes through the chair"): see HalterCentring
    private HalterCentring _centring;

    private float
        _exactUntil; // D-214: the seat follows the bone exactly until this time (an attack or a stagger is playing)

    private bool _hasLastPos;
    private bool _hasRest;

    private float
        _mountedAt =
            // D-222: when the first frame of this ride ran (the chair's rest pose is learned for
            // SeatTilt.GlueSettleSeconds from here)
            -1f;

    private Quaternion
        _restRot = Quaternion
            // T-217 R3: the seat anchor's rotation in the troll's frame while no attack / stagger plays (eased, frozen
            // during one)
            .identity;

    private Transform _rider, _body, _head;

    private float
        _tiltWeight; // T-217 R3: fade weight of the lean (0..1) and the lean applied to the rider this frame (degrees)

    private Character _troll;

    /// Lab: how far (cm) the hands ended from where the reins want them, last frame.
    internal float HandErrorCm { get; private set; }

    /// Lab: the animated seat anchor on the bone (the rider's lean is compared with it).
    internal Transform SeatAnchor { get; private set; }

    /// Lab / log: the lean (degrees) the rider took over from the seat this frame.
    internal float LeanDeg { get; private set; }

    /// Lab / log: how far (m) the rider's seat point was from the bone anchor after the last frame (0 = the seat is
    /// exactly on the bone).
    internal float AnchorGap { get; private set; }

    /// Lab / log: an attack or stagger is playing (or ended less than SeatFollow.DeliberateHoldSeconds ago), so the
    /// seat follows the bone exactly.
    internal bool FollowsExactly => Time.time < _exactUntil;

    /// Height (m) of the name tag's anchor above the troll's root, measured at mount time (the tag is glued to it for
    /// the whole ride).
    internal float TopOffset { get; private set; }

    /// Lab / log: the correction (troll axes, m) that centres the rider on the chair; zero until measured.
    internal Vector2 CentreFix => new(_centring.FixX, _centring.FixZ);

    /// Lab / log: the centring is finished.
    internal bool Centred => _centring.Done;

    /// Lab: the chair has stopped swaying (see HalterCentring.Calm).
    internal bool Calm => _centring.Calm;

    /// How often the centring ran again during this ride (lab, diagnosis).
    internal int Recentres => _centring.Recentres;

    /// Where the rider's pelvis goes (offset by the SeatX/Y/Z tunables).
    internal Transform SeatPoint { get; private set; }

    private void LateUpdate()
    {
        if (_troll == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.LateUpdate:112", 2d))
                {
                    ModLog.Every("HalterVisual.LateUpdate:165", 2d,
                        $"HalterVisual.LateUpdate: returns (line 112) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        Apply();
        // the game moves the rider to the seat only in its physics step; here the rider is pinned to the seat's CURRENT
        // pose every frame (before the camera runs), so a walking troll cannot slide away from or through its rider
        Player p = Player.m_localPlayer;
        if (p != null && p.IsAttached() && RideSession.IsRidden(_troll))
        {
            p.transform.SetPositionAndRotation(SeatPoint.position, SeatPoint.rotation);
            _centring.Step(_mountedAt < 0f ? -1f : Time.time - _mountedAt);

            if (ModSettings.RideHandsOn.Value)
            {
                HandsOnReins();
            }
        }

        // T-217 R8: the status text is only built when it is due (it was formatted every frame)
        if (ModLog.IsDue("HalterVisual.status", 10d))
        {
            ModLog.Every("HalterVisual.status", 10d,
                $"HalterVisual: halter on {_troll.name}, seat " +
                $"offset" +
                $" {ModSettings.RideSeatX.Value:F2}/{ModSettings.RideSeatY.Value:F2}/" +
                $"{ModSettings.RideSeatZ.Value:F2} m, " +
                $"seat off the bone {AnchorGap * 100f:F1} cm, follows exactly {FollowsExactly}, " +
                $"glued to the chair {ModSettings.RideSeatGlue.Value}, rider lean {LeanDeg:F1} deg " +
                $"(weight {_tiltWeight:F2}, share {ModSettings.RideSeatTilt.Value:F2}), " +
                $"leash sag {ModSettings.RideLeashSag.Value:F2} of its length");
        }
    }

    /// Expected outcome: the halter is on the troll and has its anchors (null with the reason logged when the bundle
    /// part is missing).
    internal static HalterVisual Attach(Character troll, Player rider)
    {
        GameObject prefab = BundleAssets.Load<GameObject>(BundleAssets.HalterParts);
        HalterVisual v = prefab != null ? AttachParts(prefab, troll, rider) : null;
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.Attach:157", 2d))
        {
            ModLog.Every("HalterVisual.Attach:157", 2d, $"HalterVisual.Attach: returns {v} (line 157) - inputs (troll={troll}, rider={rider})");
        }

        return v;
    }

    // Puts the halter parts on the troll's spine and head bones. Returns null (and says why) when a bone or a part is
    // missing.
    private static HalterVisual AttachParts(GameObject prefab, Character troll, Player rider)
    {
        HalterVisual v = null;
        Transform spine, head;
        bool hasSpine = TryFindDeep(troll.transform, "Spine1", out spine);
        bool hasHead = TryFindDeep(troll.transform, "Head", out head);
        if (!hasSpine || !hasHead)
        {
            ModLog.Error($"HalterVisual: troll bones not found (Spine1 {spine != null}, Head {head != null})");
        }
        else
        {
            GameObject shell = Instantiate(prefab);
            Transform body = shell.transform.Find("BodyParts");
            Transform headParts = shell.transform.Find("HeadParts");
            if (body == null || headParts == null)
            {
                ModLog.Error($"HalterVisual: HalterParts has no BodyParts / HeadParts (tick {Environment.TickCount})");
                Destroy(shell);
            }
            else
            {
                FixShaders(body);
                FixShaders(headParts);
                body.SetParent(spine, false);
                headParts.SetParent(head, false);
                Destroy(shell);
                v = Assemble(troll, rider, body, headParts);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.AttachParts:198", 2d))
        {
            ModLog.Every("HalterVisual.AttachParts:198", 2d, $"HalterVisual.AttachParts: returns {v} (line 198) - inputs (troll={troll}, rider={rider})");
        }

        return v;
    }

    // The component with the seat, the centring, the reins and the first look.
    private static HalterVisual Assemble(Character troll, Player rider, Transform body, Transform headParts)
    {
        HalterVisual v = troll.gameObject.AddComponent<HalterVisual>();
        v._troll = troll;
        v.TopOffset = troll.GetTopPoint().y - troll.transform.position.y;
        v._rider = rider != null ? rider.transform : null;
        v._body = body;
        v._head = headParts;
        v._bodyBase = body.localPosition;
        v._headBase = headParts.localPosition;
        v.SeatAnchor = body.Find("STT_RideSeat");
        if (v.SeatAnchor == null)
        {
            v.SeatAnchor = body;
            ModLog.Warn(
                $"HalterVisual: STT_RideSeat missing in BodyParts - the seat is at the bone " +
                $"(tick {Environment.TickCount})");
        }

        v._centring = new HalterCentring(troll.transform, v._rider, body, v.SeatAnchor);
        // the seat hangs on the troll's ROOT, not on the animated bone: the game moves the attached rider in
        // FixedUpdate, a bone that bobs with the walk animation made the rider shake
        v.SeatPoint = new GameObject("STT_RideSeatPoint").transform;
        v.SeatPoint.SetParent(troll.transform, false);
        v._seatSmooth = troll.transform.InverseTransformPoint(v.SeatAnchor.position);
        for (int i = 0; i < 2; i++)
        {
            SetLeash(v, i, headParts, rider);
        }

        v.Apply();
        LogRiderAnimator(rider);
        ModLog.Info(
            $"HalterVisual: halter on {troll.name} (parts {body.childCount} + {headParts.childCount}, leash " +
            $"hands {v._leashTo[0] != null && v._leashTo[1] != null})");
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.Assemble:242", 2d))
        {
            ModLog.Every("HalterVisual.Assemble:242", 2d, $"HalterVisual.Assemble: returns {v} (line 242) - inputs (troll={troll}, rider={rider})");
        }

        return v;
    }

    // Leash `i` runs from the halter's anchor on the head to the rider's hand.
    private static void SetLeash(HalterVisual v, int i, Transform headParts, Player rider)
    {
        string[] hand = { "LeftHand", "RightHand" };
        string[] anchor = { "STT_LeashL", "STT_LeashR" };
        v._leashFrom[i] = headParts.Find(anchor[i]);
        Transform riderHand = null;
        if (rider != null)
        {
            TryFindDeep(rider.transform, hand[i], out riderHand);
        }

        v._leashTo[i] = riderHand;
        v._lines[i] = v._leashFrom[i] != null ? v._leashFrom[i].GetComponent<LineRenderer>() : null;
        if (v._lines[i] == null || v._leashTo[i] == null)
        {
            ModLog.Warn(
                $"HalterVisual: leash {i} not complete (anchor {v._leashFrom[i] != null}, " +
                $"line {v._lines[i] != null}, hand {v._leashTo[i] != null})");
        }
        else
        {
            v._lines[i].useWorldSpace = true;
            v._lines[i].positionCount = 28;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.SetLeash:0", 2d))
        {
            ModLog.Every("HalterVisual.SetLeash:0", 2d, $"HalterVisual.SetLeash: done - inputs (i={i}, rider={rider})");
        }
    }

    // 2026-11-06 (user: the reins are not in the rider's hands): which attach animations the player's animator has -
    // the sitting pose decides where the hands are.
    private static void LogRiderAnimator(Player rider)
    {
        Animator an = rider != null ? rider.GetComponentInChildren<Animator>() : null;
        if (an != null)
        {
            var names = new StringBuilder();
            foreach (AnimatorControllerParameter ap in an.parameters)
            {
                if (ap.name.IndexOf("attach", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ap.name.IndexOf("ride", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ap.name.IndexOf("lox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ap.name.IndexOf("saddle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    names.Append(ap.name).Append(" (").Append(ap.type).Append(") ");
                }
            }

            ModLog.Info(
                $"HalterVisual: rider animator parameters about attaching: {names}; IK pass on " +
                $"layers: {an.layerCount}");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.LogRiderAnimator:0", 2d))
        {
            ModLog.Every("HalterVisual.LogRiderAnimator:0", 2d, $"HalterVisual.LogRiderAnimator: done - inputs (rider={rider})");
        }
    }

    /// Lab: the rider's hips off the chair's middle line, in cm (+ = to the troll's right); 0 when there is no hips
    /// bone yet.
    internal float HipsSideCm()
    {
        {
            float sideCm = _centring.SideCm();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"HalterVisual.HipsSideCm: returns {sideCm} (line 318)");
            }

            return sideCm;
        }
    }

    /// Lab: how far (cm) the rider's hips still have to move forward to clear the chair back; 0 when clear.
    internal float HipsIntoBackCm()
    {
        {
            float intoBackCm = _centring.IntoBackCm();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"HalterVisual.HipsIntoBackCm: returns {intoBackCm} (line 332)");
            }

            return intoBackCm;
        }
    }

    private void SeatWidth()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.SeatWidth", 2d))
        {
            ModLog.Every("HalterVisual.SeatWidth", 2d,
                $"HalterVisual.SeatWidth: entered (tick {Environment.TickCount})");
        }

        if (_seatScale.Count == 0)
        {
            foreach (string n in new[] { "Seat", "SeatPad", "Cantle", "Pommel" })
            {
                Transform s = _body.Find(n);
                if (s != null)
                {
                    _seatScale[s] = s.localScale;
                }
            }

            if (_seatScale.Count == 0)
            {
                _seatScale[_body] =
                    // keeps the loop from searching every frame; nothing is scaled when no seat part exists
                    _body.localScale;
            }
        }

        float w = ModSettings.RideSeatWidth.Value;
        foreach (KeyValuePair<Transform, Vector3> kv in _seatScale)
        {
            if (kv.Key != null && kv.Key != _body)
            {
                kv.Key.localScale = new Vector3(kv.Value.x * w, kv.Value.y, kv.Value.z);
            }
        }
    }

    // 2026-11-06: two-bone arm IK after the animation has run: the upper arm and forearm are turned so each hand
    // reaches the rein position in front of the seat, elbows out and down.
    private void HandsOnReins()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.HandsOnReins", 2d))
        {
            ModLog.Every("HalterVisual.HandsOnReins", 2d,
                $"HalterVisual.HandsOnReins: entered (tick {Environment.TickCount})");
        }

        float err = 0f;
        for (int i = 0; i < 2; i++)
        {
            Transform hand = _leashTo[i];
            Transform fore = hand != null ? hand.parent : null;
            Transform upper = fore != null ? fore.parent : null;
            if (upper == null)
            {
                continue;
            }

            float side = i == 0 ? -1f : 1f; // 0 = left hand
            Vector3 target = SeatPoint.TransformPoint(new Vector3(side * ModSettings.RideHandX.Value,
                ModSettings.RideHandY.Value, ModSettings.RideHandZ.Value));
            Vector3 a = upper.position, b = fore.position, c = hand.position;
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, c);
            Vector3 toT = target - a;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.005f);
            Vector3 dir = toT.sqrMagnitude > 1e-6f ? toT.normalized : SeatPoint.forward;
            // the elbow: along the line to the target by `along`, pushed out and down (the pole) by `h`
            float along = (d * d + l1 * l1 - l2 * l2) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            Vector3 pole = SeatPoint.TransformDirection(new Vector3(side * 0.5f, -0.8f, -0.2f)).normalized;
            pole = Vector3.ProjectOnPlane(pole, dir).normalized;
            Vector3 elbow = a + dir * along + pole * h;
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, target - fore.position) *
                            fore.rotation;
            err = Mathf.Max(err, Vector3.Distance(hand.position, target));
        }

        HandErrorCm = err * 100f;
    }

    private Vector3 World(float x, float y, float z)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.World", 2d))
        {
            ModLog.Every("HalterVisual.World", 2d, $"HalterVisual.World(x={x}, y={y}, z={z})");
        }

        Transform t = _troll.transform;
        {
            Vector3 world = t.right * x + t.up * y + t.forward * z;
            if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.World:432", 2d))
            {
                ModLog.Every("HalterVisual.World:432", 2d, $"HalterVisual.World: returns {world} (line 432)");
            }

            return world;
        }
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.CatmullRom", 2d))
        {
            ModLog.Every("HalterVisual.CatmullRom", 2d,
                $"HalterVisual.CatmullRom(p0={p0}, p1={p1}, p2={p2}, p3={p3}, t={t})");
        }

        float t2 = t * t, t3 = t2 * t;
        {
            Vector3 catmullRom = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                                         (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
            if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.CatmullRom:454", 2d))
            {
                ModLog.Every("HalterVisual.CatmullRom:274", 2d,
                    $"HalterVisual.CatmullRom: returns {catmullRom} (line 454)");
            }

            return catmullRom;
        }
    }

    private void Apply()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.Apply", 2d))
        {
            ModLog.Every("HalterVisual.Apply", 2d, $"HalterVisual.Apply: entered (tick {Environment.TickCount})");
        }

        _body.localPosition = _bodyBase + _body.parent.InverseTransformVector(World(ModSettings.RideBodyX.Value,
            ModSettings.RideBodyY.Value, ModSettings.RideBodyZ.Value));
        _head.localPosition = _headBase + _head.parent.InverseTransformVector(World(ModSettings.RideHeadX.Value,
            ModSettings.RideHeadY.Value, ModSettings.RideHeadZ.Value));
        // the anchor's place in the troll's own space (the rider is pinned to the seat every frame in LateUpdate); the
        // offsets are in the troll's axes. A walking troll is followed exactly, a standing one eased (D-202): its
        // random idle clips move the spine fast and far, the rider jumped up to 22 cm in a frame
        Vector3 target = _troll.transform.InverseTransformPoint(SeatAnchor.position);
        Vector3 trollPos = _troll.transform.position;
        float dt = Time.deltaTime;
        float speed = _hasLastPos && dt > 0f
            ? new Vector2(trollPos.x - _lastPos.x, trollPos.z - _lastPos.z).magnitude / dt
            : 0f;
        _lastPos = trollPos;
        _hasLastPos = true;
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
        for (int i = 0; i < 2; i++)
        {
            Rein(i);
        }
    }

    // One rein: the line runs ring -> three waypoints outside the head and neck -> hand, sagging a little.
    // 2026-11-06 (user: the reins must go around the neck, not into it, and hook on the outside of the rings): the
    // waypoints are in the halter's own space, the troll has no collision for a line.
    private void Rein(int i)
    {
        LineRenderer lr = _lines[i];
        if (lr != null && _leashFrom[i] != null && _leashTo[i] != null)
        {
            Vector3 a = _leashFrom[i].position, b = _leashTo[i].position;
            float side = i == 0 ? -1f : 1f, wide = ModSettings.RideReinWiden.Value;
            Vector3[] way = _way;
            way[0] = a;
            way[1] = _head.TransformPoint(new Vector3(side * 1.25f * wide, 6.25f, 1.25f));
            way[2] = _head.TransformPoint(new Vector3(side * 1.05f * wide, 6.6f, 0.55f));
            way[3] = _head.TransformPoint(new Vector3(side * 0.7f * wide, 6.85f, 0.28f));
            way[4] = b;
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
                    pos += Vector3.down * (sag * 4f * lt * (1f - lt));
                }

                lr.SetPosition(k, pos);
            }

            lr.widthMultiplier = ModSettings.RideLeashWidth.Value;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.Rein:0", 2d))
        {
            ModLog.Every("HalterVisual.Rein:0", 2d, $"HalterVisual.Rein: done - inputs (i={i}, line={lr})");
        }
    }

    /// Takes the halter off again (parts and component). Expected outcome: the troll looks as before.
    internal void Remove()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.Remove", 2d))
        {
            ModLog.Every("HalterVisual.Remove", 2d, $"HalterVisual.Remove: entered (tick {Environment.TickCount})");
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
            $"HalterVisual: {(bad == 0 ? "all materials ok" : $"{bad} material slot(s) will show pink")} " +
            $"on {root.name}");
    }

    // Warns about the first three slots that will show pink.
    private static void WarnPink(Renderer r, Material m, int count)
    {
        if (count <= 3)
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
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.TryFindDeep", 2d))
        {
            ModLog.Every("HalterVisual.TryFindDeep", 2d, $"HalterVisual.TryFindDeep(root={root}, name={name})");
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
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.TryFindDeep:result", 2d))
        {
            ModLog.Every("HalterVisual.TryFindDeep:result", 2d,
                $"HalterVisual.TryFindDeep: returns {hasFound} (line 658) - name={name}, found={found}");
        }

        return hasFound;
    }
}
