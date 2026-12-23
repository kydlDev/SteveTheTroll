// TrollHomeSpot.cs - D-097 (user: "when you log out, they are brought as close as 15m from the bed, not ...

using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-097 (user: "when you log out, they are brought as close as 15m from the bed, not right on top of the bed (I
///     had to break down parts of my house cause the trolls were inside it)"): where a troll is put / waits near the
///     bed - on a ring HomeRadius (15 m) around it, further rings 3 m apart when the near spots are taken, a free spot
///     on the ground with nothing built above it (when the bed area is loaded; far away only the world's ground height
///     is known).
/// </summary>
internal static class TrollHomeSpot
{
    private const float RoofMetres = 40f;
    private const float AboveGround = 0.2f;

    internal const int PerRing = 24;
    internal const int Rings = 6;
    internal const float RingStep = 3f;
    internal const float Lift = 0.5f;
    internal const float FarLift = 1.5f;
    internal const float TrollRadius = 1.6f;
    private static int _pieceMask;
    private static int _roofMask;

    /// Pure: the n-th candidate around the bed (0 = first), flat offset from the bed. Ring k = n / PerRing at radius +
    /// k *
    /// RingStep;
    /// rings are turned by half a step against each other. Expected outcome: length radius + k * RingStep.
    internal static Vector3 Candidate(int n, float radius)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Candidate", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHomeSpot.Candidate", RuleLog.StatusSeconds, $"TrollHomeSpot.Candidate(n={n}, radius={radius})");
        }

        if (n < 0)
        {
            n = 0;
        }

        int ring = n / PerRing;
        int k = n % PerRing;
        float a = (k + ring % 2 * 0.5f) * Mathf.PI * 2f / PerRing;
        float r = radius + ring * RingStep;
        var candidateResult = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Candidate:48", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHomeSpot.Candidate:48", RuleLog.StatusSeconds,
                $"TrollHomeSpot.Candidate: returns {candidateResult}");
        }

        return candidateResult;
    }

    /// The `index`-th free spot (0 = first troll) around the bed. Expected outcome: a position on the ground (never
    /// inside a house when the area is loaded); the plain ring point when no free spot is found.
    internal static Vector3 Spot(Vector3 bed, int index)
    {
        float radius = ModSettings.HomeRadius.Value;
        int found = 0;
        for (int n = 0; n < PerRing * Rings; n++)
        {
            Vector3 at;
            if (!Free(bed + Candidate(n, radius), out at))
            {
                continue;
            }

            if (found++ == index)
            {
                Vector3 spotResult = at;
                if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Spot:76", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TrollHomeSpot.Spot:76", RuleLog.StatusSeconds,
                        $"TrollHomeSpot.Spot: returns {spotResult}");
                }

                return spotResult;
            }
        }

        Vector3 plain = bed + Candidate(index, radius);
        plain.y = Ground(plain, out bool _) + FarLift;
        ModLog.Warn("TrollHomeSpot: no free spot around the bed for troll " + (index + 1) + " - plain ring point " +
                    plain.ToString("F1", CultureInfo.InvariantCulture));
        Vector3 plainResult = plain;
        if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Spot:92", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHomeSpot.Spot:92", RuleLog.StatusSeconds, $"TrollHomeSpot.Spot: returns {plainResult}");
        }

        return plainResult;
    }

    private static bool Free(Vector3 p, out Vector3 at)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Free", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHomeSpot.Free", RuleLog.StatusSeconds, $"TrollHomeSpot.Free(p={p})");
        }

        bool loaded;
        float h = Ground(p, out loaded);
        at = new Vector3(p.x, h + (loaded ? Lift : FarLift), p.z);
        bool free = true; // far away (not loaded): nothing to check against
        if (loaded)
        {
            if (_pieceMask == 0)
            {
                _pieceMask = LayerMask.GetMask("piece", "piece_nonsolid", "static_solid", "Default_small");
                _roofMask = LayerMask.GetMask("piece");
            }

            // not inside a piece, and not under a roof (= inside a house)
            free = !Physics.CheckSphere(at + Vector3.up * (TrollRadius + AboveGround), TrollRadius, _pieceMask) &&
                   !Physics.Raycast(at + Vector3.up * 1f, Vector3.up, RoofMetres, _roofMask);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Free:125", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHomeSpot.Free:125", RuleLog.StatusSeconds,
                $"TrollHomeSpot.Free: returns {free} - inputs (p={p})");
        }

        return free;
    }

    // The ground where it is loaded (terrain changes included), else the world generator's height.
    private static float Ground(Vector3 p, out bool loaded)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Ground", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHomeSpot.Ground", RuleLog.StatusSeconds, $"TrollHomeSpot.Ground(p={p})");
        }

        float h = 0f;
        loaded = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(p) &&
                 ZoneSystem.instance.GetGroundHeight(p, out h);
        if (loaded)
        {
            float groundResult = h;
            if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Ground:149", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollHomeSpot.Ground:149", RuleLog.StatusSeconds,
                    $"TrollHomeSpot.Ground: returns {groundResult}");
            }

            return groundResult;
        }

        float groundValue = WorldGenerator.instance != null ? WorldGenerator.instance.GetHeight(p.x, p.z) : p.y;
        if (RuleLog.IsOn() && RuleLog.Due("TrollHomeSpot.Ground:161", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollHomeSpot.Ground:161", RuleLog.StatusSeconds,
                $"TrollHomeSpot.Ground: returns {groundValue}");
        }

        return groundValue;
    }
}
