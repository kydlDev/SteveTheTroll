using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     2026-11-15 (user: "force the player's position always to be centered on the chair at the moment of mounting",
///     "the back of the player goes through the chair"): after the sitting pose has blended in, the rider's hips are
///     measured against the chair (Seat / Cantle / Pommel) and the seat point is moved once so the hips sit on the
///     chair's middle line and in front of the chair back; the correction (FixX / FixZ, troll axes, m) is then frozen
///     for the ride. 2026-11-17 (user): the back is GLUED a little in front of the chair back's inside face
///     (ChairFitRules.ForwardMarginM, corrected both ways), and a finished centring checks the back every 0.25 s and
///     runs again when the back is 2 cm or more inside the chair back (the sitting animation moves the hips
///     afterwards).
/// </summary>
internal sealed class HalterCentring
{
    private const float CentreFrom = 0.3f, CentreUntil = 2.5f, HipsDepth = 0.17f;

    private readonly Character _character;
    private readonly Transform _troll, _rider, _body, _seatAnchor;
    private Vector2 _calmAnchor;
    private float _calmSince = -1f;
    private float _dbgHipsX, _dbgSeatX, _dbgAnchorX;
    private string _dbgSeatKind = "?";
    private Transform _hips;
    private int _insideInARow;
    private float _lastYaw, _lastSampleAt = -1f, _turnDegPerSec, _lastTurnAt = -1f, _turnYaw;
    private float _runStart = -1f, _nextWatch;
    private int _settled;
    private int _sideInARow;
    private bool _sideRerun;

    internal HalterCentring(Transform troll, Transform rider, Transform body, Transform seatAnchor)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.HalterCentring", 2d))
        {
            ModLog.Every("HalterCentring.HalterCentring", 2d,
                $"HalterCentring.HalterCentring(troll={troll}, rider={rider}, body={body}, seatAnchor={seatAnchor})");
        }

        _troll = troll;
        _rider = rider;
        _body = body;
        _seatAnchor = seatAnchor;
        _character = troll != null ? troll.GetComponent<Character>() : null;
    }

    /// The correction (troll axes, m) that centres the rider on the chair; zero until measured.
    internal float FixX { get; private set; }

    internal float FixZ { get; private set; }

    /// The centring is finished.
    internal bool Done { get; private set; }

    /// How often the centring ran again during this ride because the back went into the chair back (lab, diagnosis).
    internal int Recentres { get; private set; }

    /// Lab: the chair has stopped swaying (the walk animation of a troll that was mounted while it walked blends out
    /// for seconds): its seat anchor stayed within 1 cm sideways for 0.5 s.
    internal bool Calm => _calmSince >= 0f && Time.time - _calmSince >= 0.5f;

    // The troll's speed on the ground (m/s); 0 when there is no character (the centring then measures as before).
    private float FlatSpeedMps()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FlatSpeedMps", 2d))
        {
            ModLog.Every("HalterCentring.FlatSpeedMps", 2d,
                $"HalterCentring.FlatSpeedMps: entered (tick {Environment.TickCount})");
        }

        if (_character == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FlatSpeedMps:none", 2d))
                {
                    ModLog.Every("HalterCentring.FlatSpeedMps:none", 2d,
                        $"HalterCentring.FlatSpeedMps: returns 0f (no character) (tick {Environment.TickCount})");
                }

                return 0f;
            }
        }

        Vector3 v = _character.GetVelocity();
        {
            float returnedSpeed = new Vector2(v.x, v.z).magnitude;
            if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FlatSpeedMps:speed", 2d))
            {
                ModLog.Every("HalterCentring.FlatSpeedMps:speed", 2d,
                    $"HalterCentring.FlatSpeedMps: returns {returnedSpeed} (line speed)");
            }

            return returnedSpeed;
        }
    }

    /// Lab: the rider's hips off the chair's middle line, in cm (+ = to the troll's right); 0 when there is no hips
    /// bone yet.
    internal float SideCm()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HalterCentring.SideCm: entered (tick {Environment.TickCount})");
        }

        if (!FindHips())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.SideCm:120", 2d))
                {
                    ModLog.Every("HalterCentring.SideCm:50", 2d,
                        $"HalterCentring.SideCm: returns 0f (line 120) (tick {Environment.TickCount})");
                }

                return 0f;
            }
        }

        float ex, ez, into;
        Measure(out ex, out ez, out into);
        {
            float sideCm = ex * 100f;
            if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.SideCm:134", 2d))
            {
                ModLog.Every("HalterCentring.SideCm:55", 2d,
                    $"HalterCentring.SideCm: returns {sideCm} (line 134)");
            }

            return sideCm;
        }
    }

    /// Lab: how far (cm) the rider's back is INSIDE the chair back (behind its inside face); 0 when it is in front of
    /// it.
    internal float IntoBackCm()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HalterCentring.IntoBackCm: entered (tick {Environment.TickCount})");
        }

        if (!FindHips())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.IntoBackCm:156", 2d))
                {
                    ModLog.Every("HalterCentring.IntoBackCm:64", 2d,
                        $"HalterCentring.IntoBackCm: returns 0f (line 156) (tick {Environment.TickCount})");
                }

                return 0f;
            }
        }

        float ex, ez, into;
        Measure(out ex, out ez, out into);
        {
            float intoBackCm = into * 100f;
            if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.IntoBackCm:170", 2d))
            {
                ModLog.Every("HalterCentring.IntoBackCm:69", 2d,
                    $"HalterCentring.IntoBackCm: returns {intoBackCm} (line 170)");
            }

            return intoBackCm;
        }
    }

    /// One frame of the correction (moves the seat point once, smoothly, until the hips are on the middle line and in
    /// front of the chair back). `since` = seconds since the first frame of the ride, negative = not started. Does
    /// nothing once Done.
    internal void Step(float since)
    {
        TrackTurn();
        TrackCalm();
        if (since >= 0f && _rider != null && since >= CentreFrom)
        {
            if (Done)
            {
                Watch(since);
            }
            else
            {
                Centre(since);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Step:0", 2d))
        {
            ModLog.Every("HalterCentring.Step:0", 2d, $"HalterCentring.Step: done - inputs (since={since}, done={Done})");
        }
    }

    // The centring is not done yet: finds the hips, waits for the troll to stand, then runs a measuring pass.
    private void Centre(float since)
    {
        if (!FindHips())
        {
            Done = true;
            ModLog.Warn(
                $"HalterVisual: no Hips bone on the rider - not centred on the chair (tick {Environment.TickCount})");
        }
        else
        {
            // user 2026-11-28 (lab run q1stev1): the hips are only measured while the troll stands - a walking troll
            // made them read 12 cm off and the frozen correction left the rider 13 cm sideways. The window
            // (CentreUntil) starts when the troll stands; after ChairFitRules.MeasureWaitMaxSeconds the centring
            // measures anyway.
            float speed = FlatSpeedMps();
            if (!ChairFitRules.MayMeasureTurning(speed, _turnDegPerSec, since) ||
                !(Calm || since >= ChairFitRules.MeasureCalmWaitMaxSeconds))
            {
                _runStart = -1f;
                _settled = 0;
                ModLog.Every("HalterCentring.waitStand", 1d,
                    $"HalterVisual: the troll walks ({speed:F2} m/s), turns ({_turnDegPerSec:F0} deg/s) or its chair " +
                    $"sways (calm {Calm}) - the rider is centred once it stands (measures " +
                    $"anyway {ChairFitRules.MeasureWaitMaxSeconds:F0} s after the mount, now {since:F1} s)");
            }
            else
            {
                Run(since, speed);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Centre:0", 2d))
        {
            ModLog.Every("HalterCentring.Centre:0", 2d, $"HalterCentring.Centre: done {Done} - inputs (since={since})");
        }
    }

    // One measuring pass: moves the correction towards the hips and finishes when settled or the window is over.
    private void Run(float since, float speed)
    {
        if (_runStart < 0f)
        {
            _runStart = since;
        }

        float ex, ez, into;
        Measure(out ex, out ez, out into);
        Sample(since, ex, ez, speed);
        ex = ChairFitRules.SideErrorFor(Recentres > 0 && !_sideRerun,
            ex); // a re-run keeps the sideways place found when mounting
        _settled = ChairFitRules.Settled(ex, ez) ? _settled + 1 : 0;
        FixX -= ex * 0.4f;
        FixZ -= ez * 0.4f;
        if (_settled >= 5 || since - _runStart > CentreUntil - CentreFrom)
        {
            Done = true;
            _sideRerun = false;
            _nextWatch = since + ChairFitRules.WatchEverySeconds;
            string what = Recentres == 0 ? "centred on the chair" : $"centred again (re-run {Recentres})";
            ModLog.Info(
                $"HalterVisual: rider {what} after {since - _runStart:F1} s - correction side {FixX * 100f:F1} cm, " +
                $"back/forward {FixZ * 100f:F1} cm (left over {ex * 100f:F1} / {ez * 100f:F1} cm, " +
                $"back {into * 100f:F1} cm inside the chair back, " +
                $"aim {ChairFitRules.ForwardMarginM * 100f:F1} cm in front of it)");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Run:0", 2d))
        {
            ModLog.Every("HalterCentring.Run:0", 2d,
                $"HalterCentring.Run: done {Done} - inputs (since={since}, speed={speed})");
        }
    }

    private void TrackCalm()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.TrackCalm", 2d))
        {
            ModLog.Every("HalterCentring.TrackCalm", 2d,
                $"HalterCentring.TrackCalm: entered (calm since {_calmSince:F2}, tick {Environment.TickCount})");
        }

        if (_seatAnchor == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.TrackCalm:none", 2d))
                {
                    ModLog.Every("HalterCentring.TrackCalm:none", 2d,
                        $"HalterCentring.TrackCalm: returns (no seat anchor: {_seatAnchor == null})");
                }

                return;
            }
        }

        Vector3 a = _troll.InverseTransformPoint(_seatAnchor.position);
        var
            flat = new Vector2(a.x,
                // only the sideways sway counts: the breathing of the plain idle moves the chair back and forward by a
                // few cm and is not a centring error
                0f);
        if (_calmSince < 0f || (flat - _calmAnchor).magnitude > 0.01f)
        {
            _calmAnchor = flat;
            _calmSince = Time.time;
        }
    }

    // The troll's turn speed (deg/s, smoothed over the last frames), from its yaw between two Steps.
    private void TrackTurn()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.TrackTurn", 2d))
        {
            ModLog.Every("HalterCentring.TrackTurn", 2d,
                $"HalterCentring.TrackTurn: entered (turn {_turnDegPerSec:F1} deg/s, tick {Environment.TickCount})");
        }

        float now = Time.time, yaw = _troll.eulerAngles.y;
        if (_lastTurnAt >= 0f && now > _lastTurnAt)
        {
            float rate = Mathf.DeltaAngle(_turnYaw, yaw) / (now - _lastTurnAt);
            _turnDegPerSec = Mathf.Lerp(_turnDegPerSec, rate, 0.3f);
        }

        _lastTurnAt = now;
        _turnYaw = yaw;
    }

    private string ClipName()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.ClipName", 2d))
        {
            ModLog.Every("HalterCentring.ClipName", 2d,
                $"HalterCentring.ClipName: entered (tick {Environment.TickCount})");
        }

        Animator an = _troll != null ? _troll.GetComponentInChildren<Animator>() : null;
        string name = "no animator";
        if (an != null)
        {
            AnimatorClipInfo[] clips = an.GetCurrentAnimatorClipInfo(0);
            name = clips.Length == 0 ? "no clip" : clips[0].clip.name + " (+" + (clips.Length - 1) + " blended)";
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.ClipName:end", 2d))
            {
                ModLog.Every("HalterCentring.ClipName:end", 2d, $"HalterCentring.ClipName: returns {name}");
            }

            return name;
        }
    }

    // Diagnosis (repeat runs a38sttfix2/5 2026-11-28: the hips kept moving for seconds after the troll stopped): every
    // 0.25 s of a centring run, how the hips, the troll's turning and its speed behave, so a red run shows what moves
    // them.
    private void Sample(float since, float ex, float ez, float speed)
    {
        float yaw = _troll.eulerAngles.y;
        if (_lastSampleAt >= 0f && since - _lastSampleAt >= 0.25f)
        {
            float turn = Mathf.DeltaAngle(_lastYaw, yaw) / (since - _lastSampleAt);
            ModLog.Info(
                $"HalterVisual: centring sample at {since:F2} s - hips {ex * 100f:F1} cm side / {ez * 100f:F1} cm " +
                $"back-forward off, the troll turns {turn:F0} deg/s, flat speed {speed:F2} m/s, " +
                $"correction {FixX * 100f:F1} / {FixZ * 100f:F1} cm; hips x {_dbgHipsX * 100f:F1}, seat part " +
                $"x {_dbgSeatX * 100f:F1} ({_dbgSeatKind}), seat anchor x {_dbgAnchorX * 100f:F1} cm " +
                $"(troll frame), troll animation: {ClipName()}");
        }

        if (_lastSampleAt < 0f || since - _lastSampleAt >= 0.25f)
        {
            _lastSampleAt = since;
            _lastYaw = yaw;
        }
    }

    // A finished centring: every WatchEverySeconds, the back 2 cm or more inside the chair back -> centre again (the
    // sitting animation moves the hips after the centring).
    private void Watch(float since)
    {
        bool due = _hips != null && since >= _nextWatch;
        if (due)
        {
            Judge(since);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Watch:0", 2d))
        {
            ModLog.Every("HalterCentring.Watch:0", 2d, $"HalterCentring.Watch: due {due} - inputs (since={since})");
        }
    }

    // Measures the centred rider again: a sideways error or a back inside the chair starts a new centring.
    private void Judge(float since)
    {
        _nextWatch = since + ChairFitRules.WatchEverySeconds;
        // the troll's own idle fidgets (Idle_Smelling_Something sways the chair 25 cm) are not a centring error: the
        // hips lag the chair while it moves, so Watch only judges a calm chair
        bool stands = ChairFitRules.Stands(FlatSpeedMps()) && Calm;
        float ex, ez, into;
        Measure(out ex, out ez, out into);
        Sample(since, ex, ez, FlatSpeedMps());
        _sideInARow = stands && ChairFitRules.SideTooFar(ex) ? _sideInARow + 1 : 0;
        if (ChairFitRules.NeedsSideRecentre(ex, _sideInARow, stands))
        {
            _sideInARow = 0;
            _insideInARow = 0;
            _sideRerun = true;
            Recentres++;
            ModLog.Info(
                $"HalterVisual: the rider's hips are {ex * 100f:F1} cm off the chair's middle line " +
                $"(limit {ChairFitRules.SideRecentreAtM * 100f:F0} cm, {ChairFitRules.RecentreAfterChecks} " +
                $"checks in a row, the troll stands) - centring again, sideways too (re-run {Recentres} this " +
                $"ride, tick {Environment.TickCount})");
            Done = false;
            _settled = 0;
            _runStart = -1f;
        }
        else if (!stands)
        {
            _insideInARow = 0;
        }
        else
        {
            Inside(into);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Judge:0", 2d))
        {
            ModLog.Every("HalterCentring.Judge:0", 2d,
                $"HalterCentring.Judge: done {Done} - inputs (since={since}, side={ex}, into={into})");
        }
    }

    // The troll stands: counts the checks with the back inside the chair back, and centres again (forward / back only)
    // after enough of them in a row.
    private void Inside(float into)
    {
        _insideInARow = ChairFitRules.TooFarInside(into) ? _insideInARow + 1 : 0;
        if (ChairFitRules.NeedsRecentre(into, _insideInARow))
        {
            _insideInARow = 0;
            Recentres++;
            ModLog.Info(
                $"HalterVisual: the rider's back is {into * 100f:F1} cm inside the chair back " +
                $"(limit {ChairFitRules.RecentreAtM * 100f:F0} cm from its inside " +
                $"face, {ChairFitRules.RecentreAfterChecks} checks in a row) - centring again, forward / back " +
                $"only (re-run {Recentres} this ride)");
            Done = false;
            _settled = 0;
            _runStart = -1f;
        }
        else if (_insideInARow > 0)
        {
            ModLog.Verbose(
                $"HalterVisual: the rider's back is {into * 100f:F1} cm inside the chair back - " +
                $"check {_insideInARow} of {ChairFitRules.RecentreAfterChecks} in a row before a new centring");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Inside:0", 2d))
        {
            ModLog.Every("HalterCentring.Inside:0", 2d,
                $"HalterCentring.Inside: done {Done} - inputs (into={into}, inARow={_insideInARow})");
        }
    }

    private bool FindHips()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FindHips", 2d))
        {
            ModLog.Every("HalterCentring.FindHips", 2d,
                $"HalterCentring.FindHips: entered (tick {Environment.TickCount})");
        }

        if (_hips == null && _rider != null)
        {
            HalterVisual.TryFindDeep(_rider, "Hips", out _hips);
        }

        {
            bool findHips = _hips != null;
            if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FindHips:488", 2d))
            {
                ModLog.Every("HalterCentring.FindHips:152", 2d,
                    $"HalterCentring.FindHips: returns {findHips} (line 488)");
            }

            return findHips;
        }
    }

    // The extent (m) of a renderer along the troll's forward axis, and its centre, in the troll's frame.
    private bool PartZ(string part, out float centreZ, out float halfDepth, out float centreX)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.PartZ", 2d))
        {
            ModLog.Every("HalterCentring.PartZ", 2d, $"HalterCentring.PartZ(part={part})");
        }

        Transform part_ = _body.Find(part);
        Renderer r = part_ != null ? part_.GetComponent<Renderer>() : null;
        centreZ = halfDepth = centreX = 0f;
        if (r == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.PartZ:512", 2d))
                {
                    ModLog.Every("HalterCentring.PartZ:164", 2d,
                        $"HalterCentring.PartZ: returns false (line 512) - inputs (part={part})");
                }

                return false;
            }
        }

        Vector3 c = _troll.InverseTransformPoint(r.bounds.center);
        Vector3 e = r.bounds.extents, f = _troll.forward;
        centreZ = c.z;
        centreX = c.x;
        halfDepth = Mathf.Abs(f.x) * e.x + Mathf.Abs(f.y) * e.y + Mathf.Abs(f.z) * e.z;
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.PartZ:528", 2d))
            {
                ModLog.Every("HalterCentring.PartZ:172", 2d,
                    $"HalterCentring.PartZ: returns true (line 528) - inputs (part={part})");
            }

            return true;
        }
    }

    // How far (m, in the troll's axes) the rider's hips are from the chair's middle line (ex), the forward correction
    // still needed to glue the back to its place in front of the chair back (ez, both ways), and how far the back is
    // INSIDE the chair back (into, 0 = in front of its inside face).
    private void Measure(out float ex, out float ez, out float into)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Measure", 2d))
        {
            ModLog.Every("HalterCentring.Measure", 2d,
                $"HalterCentring.Measure: entered (tick {Environment.TickCount})");
        }

        Vector3 h = _troll.InverseTransformPoint(_hips.position);
        float seatX = _seatAnchor != null ? _troll.InverseTransformPoint(_seatAnchor.position).x : h.x;
        float sz, sHalf, sx;
        if (PartZ("Seat", out sz, out sHalf, out sx))
        {
            seatX = sx;
        }

        _dbgHipsX = h.x;
        _dbgSeatX = seatX;
        _dbgAnchorX = _seatAnchor != null ? _troll.InverseTransformPoint(_seatAnchor.position).x : 0f;
        Transform seatPart = _body != null ? _body.Find("Seat") : null;
        Renderer seatRenderer = seatPart != null ? seatPart.GetComponent<Renderer>() : null;
        _dbgSeatKind = seatRenderer == null ? "none" : seatRenderer.GetType().Name;
        ex = h.x - seatX;
        ez = 0f;
        into = 0f;
        float cz, cHalf, cx, pz, pHalf, px;
        if (PartZ("Cantle", out cz, out cHalf, out cx) && PartZ("Pommel", out pz, out pHalf, out px))
        {
            float
                f = pz >= cz
                    ? 1f
                    : -1f; // + = towards the troll's head (the cantle is the back of the chair, the pommel the front)
            float gap = f * (h.z - (cz + f * cHalf)); // hips centre to the chair back's INSIDE face
            into = ChairFitRules.IntoBack(gap, HipsDepth);
            ez = -f * ChairFitRules.ForwardError(gap, HipsDepth);
        }
    }
}
