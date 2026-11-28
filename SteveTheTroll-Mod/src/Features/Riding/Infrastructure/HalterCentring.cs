using KydlCore.Common;
using SteveTheTroll.Features.Riding.Domain;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     2026-11-15 (user: "force the player's position always to be centered on the chair at the moment of mounting", "the back of the player goes through the chair"):
///     after the sitting pose has blended in, the rider's hips are measured against the chair (Seat / Cantle / Pommel) and the seat point is moved once so the hips sit on
///     the chair's middle line and in front of the chair back; the correction (FixX / FixZ, troll axes, m) is then frozen for the ride.
///     2026-11-17 (user): the back is GLUED a little in front of the chair back's inside face (ChairFitRules.ForwardMarginM, corrected both ways), and a finished
///     centring checks the back every 0.25 s and runs again when the back is 2 cm or more inside the chair back (the sitting animation moves the hips afterwards).
/// </summary>
internal sealed class HalterCentring
{
    private const float CentreFrom = 0.3f, CentreUntil = 2.5f, HipsDepth = 0.17f;
    private readonly Transform _troll, _rider, _body, _seatAnchor;
    private Transform _hips;
    private int _settled;
    private float _runStart = -1f, _nextWatch;
    private int _insideInARow;

    internal HalterCentring(Transform troll, Transform rider, Transform body, Transform seatAnchor)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.HalterCentring", 2d)) ModLog.Every("HalterCentring.HalterCentring", 2d, $"HalterCentring.HalterCentring(troll={troll}, rider={rider}, body={body}, seatAnchor={seatAnchor})");
        _troll = troll;
        _rider = rider;
        _body = body;
        _seatAnchor = seatAnchor;
        _character = troll != null ? troll.GetComponent<Character>() : null;
    }

    private readonly Character _character;

    // The troll's speed on the ground (m/s); 0 when there is no character (the centring then measures as before).
    private float FlatSpeedMps()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FlatSpeedMps", 2d)) ModLog.Every("HalterCentring.FlatSpeedMps", 2d, $"HalterCentring.FlatSpeedMps: entered (tick {System.Environment.TickCount})");
        if (_character == null)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FlatSpeedMps:none", 2d)) ModLog.Every("HalterCentring.FlatSpeedMps:none", 2d, $"HalterCentring.FlatSpeedMps: returns 0f (no character) (tick {System.Environment.TickCount})"); return 0f; }
        }

        Vector3 v = _character.GetVelocity();
        { var returnedSpeed = new Vector2(v.x, v.z).magnitude; if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FlatSpeedMps:speed", 2d)) ModLog.Every("HalterCentring.FlatSpeedMps:speed", 2d, $"HalterCentring.FlatSpeedMps: returns {returnedSpeed} (line speed)"); return returnedSpeed; }
    }

    /// The correction (troll axes, m) that centres the rider on the chair; zero until measured.
    internal float FixX { get; private set; }

    internal float FixZ { get; private set; }

    /// The centring is finished.
    internal bool Done { get; private set; }

    /// How often the centring ran again during this ride because the back went into the chair back (lab, diagnosis).
    internal int Recentres { get; private set; }

    /// Lab: the rider's hips off the chair's middle line, in cm (+ = to the troll's right); 0 when there is no hips bone yet.
    internal float SideCm()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HalterCentring.SideCm: entered (tick {System.Environment.TickCount})");
        if (!FindHips())
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.SideCm:50", 2d)) ModLog.Every("HalterCentring.SideCm:50", 2d, $"HalterCentring.SideCm: returns 0f (line 50) (tick {System.Environment.TickCount})"); return 0f; }
        }

        float ex, ez, into;
        Measure(out ex, out ez, out into);
        { var returnedAt55 = ex * 100f; if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.SideCm:55", 2d)) ModLog.Every("HalterCentring.SideCm:55", 2d, $"HalterCentring.SideCm: returns {returnedAt55} (line 55)"); return returnedAt55; }
    }

    /// Lab: how far (cm) the rider's back is INSIDE the chair back (behind its inside face); 0 when it is in front of it.
    internal float IntoBackCm()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HalterCentring.IntoBackCm: entered (tick {System.Environment.TickCount})");
        if (!FindHips())
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.IntoBackCm:64", 2d)) ModLog.Every("HalterCentring.IntoBackCm:64", 2d, $"HalterCentring.IntoBackCm: returns 0f (line 64) (tick {System.Environment.TickCount})"); return 0f; }
        }

        float ex, ez, into;
        Measure(out ex, out ez, out into);
        { var returnedAt69 = into * 100f; if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.IntoBackCm:69", 2d)) ModLog.Every("HalterCentring.IntoBackCm:69", 2d, $"HalterCentring.IntoBackCm: returns {returnedAt69} (line 69)"); return returnedAt69; }
    }

    /// One frame of the correction (moves the seat point once, smoothly, until the hips are on the middle line and in front of the chair back). `since` = seconds since the
    /// first frame of the ride, negative = not started. Does nothing once Done.
    internal void Step(float since)
    {
        if (since < 0f || _rider == null || since < CentreFrom)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Step:78", 2d)) ModLog.Every("HalterCentring.Step:78", 2d, $"HalterCentring.Step: returns (line 78) - inputs (since={since})"); return; }
        }

        if (Done)
        {
            Watch(since);
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Step:84", 2d)) ModLog.Every("HalterCentring.Step:84", 2d, $"HalterCentring.Step: returns (line 84) - inputs (since={since})"); return; }
        }

        if (!FindHips())
        {
            Done = true;
            ModLog.Warn($"HalterVisual: no Hips bone on the rider - not centred on the chair (tick {System.Environment.TickCount})");
            return;
        }

        // user 2026-11-28 (lab run q1stev1): the hips are only measured while the troll stands - a walking troll made them read 12 cm off and the frozen correction left the rider 13 cm sideways.
        // The window (CentreUntil) starts when the troll stands; after ChairFitRules.MeasureWaitMaxSeconds the centring measures anyway.
        float speed = FlatSpeedMps();
        if (!ChairFitRules.MayMeasure(speed, since))
        {
            _runStart = -1f;
            _settled = 0;
            ModLog.Every("HalterCentring.waitStand", 1d, $"HalterVisual: the troll walks ({speed:F2} m/s) - the rider is centred once it stands (measures anyway {ChairFitRules.MeasureWaitMaxSeconds:F0} s after the mount, now {since:F1} s)");
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Step:wait", 2d)) ModLog.Every("HalterCentring.Step:wait", 2d, $"HalterCentring.Step: returns (waits for the troll to stand) - inputs (since={since}, speed={speed})"); return; }
        }

        if (_runStart < 0f)
        {
            _runStart = since;
        }

        float ex, ez, into;
        Measure(out ex, out ez, out into);
        ex = ChairFitRules.SideErrorFor(Recentres > 0, ex); // a re-run keeps the sideways place found when mounting
        _settled = ChairFitRules.Settled(ex, ez) ? _settled + 1 : 0;
        FixX -= ex * 0.4f;
        FixZ -= ez * 0.4f;
        if (_settled >= 5 || since - _runStart > CentreUntil - CentreFrom)
        {
            Done = true;
            _nextWatch = since + ChairFitRules.WatchEverySeconds;
            string what = Recentres == 0 ? "centred on the chair" : $"centred again (re-run {Recentres})";
            ModLog.Info($"HalterVisual: rider {what} after {since - _runStart:F1} s - correction side {FixX * 100f:F1} cm, back/forward {FixZ * 100f:F1} cm (left over {ex * 100f:F1} / {ez * 100f:F1} cm, back {into * 100f:F1} cm inside the chair back, aim {ChairFitRules.ForwardMarginM * 100f:F1} cm in front of it)");
        }
    }

    // A finished centring: every WatchEverySeconds, the back 2 cm or more inside the chair back -> centre again (the sitting animation moves the hips after the centring).
    private void Watch(float since)
    {
        if (_hips == null || since < _nextWatch)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Watch:119", 2d)) ModLog.Every("HalterCentring.Watch:119", 2d, $"HalterCentring.Watch: returns (line 119) - inputs (since={since})"); return; }
        }

        _nextWatch = since + ChairFitRules.WatchEverySeconds;
        float ex, ez, into;
        Measure(out ex, out ez, out into);
        _insideInARow = ChairFitRules.TooFarInside(into) ? _insideInARow + 1 : 0;
        if (!ChairFitRules.NeedsRecentre(into, _insideInARow))
        {
            if (_insideInARow > 0)
            {
                ModLog.Verbose($"HalterVisual: the rider's back is {into * 100f:F1} cm inside the chair back - check {_insideInARow} of {ChairFitRules.RecentreAfterChecks} in a row before a new centring");
            }

            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Watch:133", 2d)) ModLog.Every("HalterCentring.Watch:133", 2d, $"HalterCentring.Watch: returns (line 133) - inputs (since={since})"); return; }
        }

        _insideInARow = 0;
        Recentres++;
        ModLog.Info($"HalterVisual: the rider's back is {into * 100f:F1} cm inside the chair back (limit {ChairFitRules.RecentreAtM * 100f:F0} cm from its inside face, {ChairFitRules.RecentreAfterChecks} checks in a row) - centring again, forward / back only (re-run {Recentres} this ride)");
        Done = false;
        _settled = 0;
        _runStart = -1f;
    }

    private bool FindHips()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FindHips", 2d)) ModLog.Every("HalterCentring.FindHips", 2d, $"HalterCentring.FindHips: entered (tick {System.Environment.TickCount})");
        if (_hips == null && _rider != null)
        {
            _hips = HalterVisual.FindDeep(_rider, "Hips");
        }

        { var returnedAt152 = _hips != null; if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.FindHips:152", 2d)) ModLog.Every("HalterCentring.FindHips:152", 2d, $"HalterCentring.FindHips: returns {returnedAt152} (line 152)"); return returnedAt152; }
    }

    // The extent (m) of a renderer along the troll's forward axis, and its centre, in the troll's frame.
    private bool PartZ(string part, out float centreZ, out float halfDepth, out float centreX)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.PartZ", 2d)) ModLog.Every("HalterCentring.PartZ", 2d, $"HalterCentring.PartZ(part={part})");
        Transform part_ = _body.Find(part);
        Renderer r = part_ != null ? part_.GetComponent<Renderer>() : null;
        centreZ = halfDepth = centreX = 0f;
        if (r == null)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.PartZ:164", 2d)) ModLog.Every("HalterCentring.PartZ:164", 2d, $"HalterCentring.PartZ: returns false (line 164) - inputs (part={part})"); return false; }
        }

        Vector3 c = _troll.InverseTransformPoint(r.bounds.center);
        Vector3 e = r.bounds.extents, f = _troll.forward;
        centreZ = c.z;
        centreX = c.x;
        halfDepth = Mathf.Abs(f.x) * e.x + Mathf.Abs(f.y) * e.y + Mathf.Abs(f.z) * e.z;
        { if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.PartZ:172", 2d)) ModLog.Every("HalterCentring.PartZ:172", 2d, $"HalterCentring.PartZ: returns true (line 172) - inputs (part={part})"); return true; }
    }

    // How far (m, in the troll's axes) the rider's hips are from the chair's middle line (ex), the forward correction still needed to glue the back to its place
    // in front of the chair back (ez, both ways), and how far the back is INSIDE the chair back (into, 0 = in front of its inside face).
    private void Measure(out float ex, out float ez, out float into)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HalterCentring.Measure", 2d)) ModLog.Every("HalterCentring.Measure", 2d, $"HalterCentring.Measure: entered (tick {System.Environment.TickCount})");
        Vector3 h = _troll.InverseTransformPoint(_hips.position);
        float seatX = _seatAnchor != null ? _troll.InverseTransformPoint(_seatAnchor.position).x : h.x;
        float sz, sHalf, sx;
        if (PartZ("Seat", out sz, out sHalf, out sx))
        {
            seatX = sx;
        }

        ex = h.x - seatX;
        ez = 0f;
        into = 0f;
        float cz, cHalf, cx, pz, pHalf, px;
        if (PartZ("Cantle", out cz, out cHalf, out cx) && PartZ("Pommel", out pz, out pHalf, out px))
        {
            float f = pz >= cz ? 1f : -1f; // + = towards the troll's head (the cantle is the back of the chair, the pommel the front)
            float gap = f * (h.z - (cz + f * cHalf)); // hips centre to the chair back's INSIDE face
            into = ChairFitRules.IntoBack(gap, HipsDepth);
            ez = -f * ChairFitRules.ForwardError(gap, HipsDepth);
        }
    }
}
