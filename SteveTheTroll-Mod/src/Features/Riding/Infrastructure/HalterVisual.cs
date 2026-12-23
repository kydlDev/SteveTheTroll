// HalterVisual.cs - T-213: what a ridden troll wears. The bundle prefab HalterParts has BodyParts (the ...

using System;
using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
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
internal sealed partial class HalterVisual : MonoBehaviour
{
    private const float CentimetresPerMetre = 100f;
    private const int Sides = 2;
    private const int LinePoints = 28;
    private const double StatusPause = 10d;

    private readonly Transform[] _leashFrom = new Transform[2];
    private readonly Transform[] _leashTo = new Transform[2];
    private readonly LineRenderer[] _lines = new LineRenderer[2];

    // the seat parts are made narrower / wider along the troll's left-right axis (their own X); the base scale is
    // remembered once
    private readonly Dictionary<Transform, Vector3> _seatScale = new();

    private readonly Vector3[]
        _way = new Vector3[5]; // T-217 R8: the rein waypoints, reused (two new arrays per frame before)

    private Vector3 _bodyBase;
    private Vector3 _headBase;
    private Vector3 _seatSmooth;
    private Vector3 _lastPos;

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

    private Transform _rider;
    private Transform _body;
    private Transform _head;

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
            if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.LateUpdate:112", RuleLog.StatusSeconds))
            {
                ModLog.Every("HalterVisual.LateUpdate:165", RuleLog.StatusSeconds,
                    $"HalterVisual.LateUpdate: returns (tick {Environment.TickCount})");
            }

            return;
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
        if (ModLog.IsDue("HalterVisual.status", StatusPause))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HalterVisual.status", StatusPause,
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
    }

    /// Expected outcome: the halter is on the troll and has its anchors (null with the reason logged when the bundle
    /// part is missing).
    internal static HalterVisual Attach(Character troll, Player rider)
    {
        GameObject prefab = BundleAssets.Load<GameObject>(BundleAssets.HalterParts);
        HalterVisual v = prefab != null ? AttachParts(prefab, troll, rider) : null;
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.Attach:157", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.Attach:157", RuleLog.StatusSeconds,
                $"HalterVisual.Attach: returns {v} - inputs (troll={troll}, rider={rider})");
        }

        return v;
    }

    // Puts the halter parts on the troll's spine and head bones. Returns null (and says why) when a bone or a part is
    // missing.
    private static HalterVisual AttachParts(GameObject prefab, Character troll, Player rider)
    {
        HalterVisual v = null;
        Transform spine;
        Transform head;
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

        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.AttachParts:198", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.AttachParts:198", RuleLog.StatusSeconds,
                $"HalterVisual.AttachParts: returns {v} - inputs (troll={troll}, rider={rider})");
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
        for (int i = 0; i < Sides; i++)
        {
            SetLeash(v, i, headParts, rider);
        }

        v.Apply();
        LogRiderAnimator(rider);
        ModLog.Info(
            $"HalterVisual: halter on {troll.name} (parts {body.childCount} + {headParts.childCount}, leash " +
            $"hands {v._leashTo[0] != null && v._leashTo[1] != null})");
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.Assemble:242", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.Assemble:242", RuleLog.StatusSeconds,
                $"HalterVisual.Assemble: returns {v} - inputs (troll={troll}, rider={rider})");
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
            v._lines[i].positionCount = LinePoints;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.SetLeash:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.SetLeash:0", RuleLog.StatusSeconds, $"HalterVisual.SetLeash: done - inputs (i={i}, rider={rider})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.LogRiderAnimator:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.LogRiderAnimator:0", RuleLog.StatusSeconds,
                $"HalterVisual.LogRiderAnimator: done - inputs (rider={rider})");
        }
    }

    /// Lab: the rider's hips off the chair's middle line, in cm (+ = to the troll's right); 0 when there is no hips
    /// bone yet.
    internal float HipsSideCm()
    {
        float sideCm = _centring.SideCm();
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HalterVisual.HipsSideCm: returns {sideCm}");
        }

        return sideCm;
    }

    /// Lab: how far (cm) the rider's hips still have to move forward to clear the chair back; 0 when clear.
    internal float HipsIntoBackCm()
    {
        float intoBackCm = _centring.IntoBackCm();
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HalterVisual.HipsIntoBackCm: returns {intoBackCm}");
        }

        return intoBackCm;
    }

    private void SeatWidth()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.SeatWidth", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.SeatWidth", RuleLog.StatusSeconds,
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
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.HandsOnReins", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.HandsOnReins", RuleLog.StatusSeconds,
                $"HalterVisual.HandsOnReins: entered (tick {Environment.TickCount})");
        }

        float err = 0f;
        for (int i = 0; i < Sides; i++)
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
            Vector3 a = upper.position;
            Vector3 b = fore.position;
            Vector3 c = hand.position;
            float l1 = Vector3.Distance(a, b);
            float l2 = Vector3.Distance(b, c);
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

        HandErrorCm = err * CentimetresPerMetre;
    }

    private Vector3 World(float x, float y, float z)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.World", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.World", RuleLog.StatusSeconds, $"HalterVisual.World(x={x}, y={y}, z={z})");
        }

        Transform t = _troll.transform;
        Vector3 world = t.right * x + t.up * y + t.forward * z;
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.World:432", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.World:432", RuleLog.StatusSeconds, $"HalterVisual.World: returns {world}");
        }

        return world;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.CatmullRom", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.CatmullRom", RuleLog.StatusSeconds,
                $"HalterVisual.CatmullRom(p0={p0}, p1={p1}, p2={p2}, p3={p3}, t={t})");
        }

        float t2 = t * t;
        float t3 = t2 * t;
        Vector3 catmullRom = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                                     (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        if (RuleLog.IsOn() && ModLog.IsDue("HalterVisual.CatmullRom:454", RuleLog.StatusSeconds))
        {
            ModLog.Every("HalterVisual.CatmullRom:274", RuleLog.StatusSeconds,
                $"HalterVisual.CatmullRom: returns {catmullRom}");
        }

        return catmullRom;
    }
}
