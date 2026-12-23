// HalterCentring.Split1.cs - Size split of HalterCentring (PROJECT_RULES 7): the members of HalterCentring.cs that ...

using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

// Size split of HalterCentring (PROJECT_RULES 7): the members of HalterCentring.cs that did not fit the 500-line limit,
// unchanged.
internal sealed partial class HalterCentring
{
    private bool FindHips()
    {
        if (RuleLog.Due("HalterCentring.FindHips", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterCentring.FindHips", RuleLog.StatusSeconds,
                $"HalterCentring.FindHips: entered (tick {Environment.TickCount})");
        }

        if (_hips == null && _rider != null)
        {
            HalterVisual.TryFindDeep(_rider, "Hips", out _hips);
        }

        bool findHips = _hips != null;
        if (RuleLog.Due("HalterCentring.FindHips:488", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterCentring.FindHips:488", RuleLog.StatusSeconds,
                $"HalterCentring.FindHips: returns {findHips}");
        }

        return findHips;
    }


    // The extent (m) of a renderer along the troll's forward axis, and its centre, in the troll's frame.
    private bool PartZ(string part, out float centreZ, out float halfDepth, out float centreX)
    {
        if (RuleLog.Due("HalterCentring.PartZ", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterCentring.PartZ", RuleLog.StatusSeconds, $"HalterCentring.PartZ(part={part})");
        }

        Transform part_ = _body.Find(part);
        Renderer r = part_ != null ? part_.GetComponent<Renderer>() : null;
        centreZ = halfDepth = centreX = 0f;
        if (r == null)
        {
            if (RuleLog.Due("HalterCentring.PartZ:512", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HalterCentring.PartZ:512", RuleLog.StatusSeconds,
                    $"HalterCentring.PartZ: returns false - inputs (part={part})");
            }

            return false;
        }

        Vector3 c = _troll.InverseTransformPoint(r.bounds.center);
        Vector3 e = r.bounds.extents;
        Vector3 f = _troll.forward;
        centreZ = c.z;
        centreX = c.x;
        halfDepth = Mathf.Abs(f.x) * e.x + Mathf.Abs(f.y) * e.y + Mathf.Abs(f.z) * e.z;
        if (RuleLog.Due("HalterCentring.PartZ:528", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterCentring.PartZ:528", RuleLog.StatusSeconds,
                $"HalterCentring.PartZ: returns true - inputs (part={part})");
        }

        return true;
    }


    // How far (m, in the troll's axes) the rider's hips are from the chair's middle line (ex), the forward correction
    // still needed to glue the back to its place in front of the chair back (ez, both ways), and how far the back is
    // INSIDE the chair back (into, 0 = in front of its inside face).
    private void Measure(out float ex, out float ez, out float into)
    {
        if (RuleLog.Due("HalterCentring.Measure", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HalterCentring.Measure", RuleLog.StatusSeconds,
                $"HalterCentring.Measure: entered (tick {Environment.TickCount})");
        }

        Vector3 h = _troll.InverseTransformPoint(_hips.position);
        float seatX = SeatX(h);
        ex = h.x - seatX;
        ez = 0f;
        into = 0f;
        float cz;
        float cHalf;
        float cx;
        float pz;
        float pHalf;
        float px;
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

    /// The middle of the seat, sideways: the seat part, else the anchor, else the hips.
    private float SeatX(Vector3 h)
    {
        float seatX = _seatAnchor != null ? _troll.InverseTransformPoint(_seatAnchor.position).x : h.x;
        float sz;
        float sHalf;
        float sx;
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
        return RuleLog.Decision("HalterCentring.SeatX", seatX);
    }
}
