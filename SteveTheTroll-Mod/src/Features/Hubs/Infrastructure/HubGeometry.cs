using System.Collections.Generic;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-171 (P7): the two Vector3 helpers of the hub rules (nearest point, flat distance), moved out of the
///     game-free HubRules (Domain may not name Unity types).
/// </summary>
internal static class HubGeometry
{
    /// Index of the point nearest to `at` (-1 for an empty list); `distance` = flat metres to it (-1).
    internal static int Nearest(IList<Vector3> points, Vector3 at, out float distance)
    {
        if (RuleLog.Due("HubGeometry.Nearest", 2d)) RuleLog.Every("HubGeometry.Nearest", 2d, $"HubGeometry.Nearest(points={points}, at={at})");
        int best = -1;
        distance = -1f;
        if (points == null)
        {
            { var returnedAt22 = best; if (RuleLog.Due("HubGeometry.Nearest:22", 2d)) RuleLog.Every("HubGeometry.Nearest:22", 2d, $"HubGeometry.Nearest: returns {returnedAt22} (line 22)"); return returnedAt22; }
        }

        for (int i = 0; i < points.Count; i++)
        {
            float d = Flat(points[i] - at);
            if (best < 0 || d < distance)
            {
                best = i;
                distance = d;
            }
        }

        { var returnedAt35 = best; if (RuleLog.Due("HubGeometry.Nearest:35", 2d)) RuleLog.Every("HubGeometry.Nearest:35", 2d, $"HubGeometry.Nearest: returns {returnedAt35} (line 35)"); return returnedAt35; }
    }

    /// D-217: flat metres from the hub's OUTER edge to `at` (0 inside the building) - what every hub rule is given (HubRules.EdgeDistance).
    internal static float FromEdge(Vector3 hubPos, Vector3 at)
    {
        if (RuleLog.Due("HubGeometry.FromEdge", 2d)) RuleLog.Every("HubGeometry.FromEdge", 2d, $"HubGeometry.FromEdge(hubPos={hubPos}, at={at})");
        { var returnedAt42 = Domain.HubRules.EdgeDistance(Flat(hubPos - at)); if (RuleLog.Due("HubGeometry.FromEdge:42", 2d)) RuleLog.Every("HubGeometry.FromEdge:42", 2d, $"HubGeometry.FromEdge: returns {returnedAt42} (line 42)"); return returnedAt42; }
    }

    internal static float Flat(Vector3 v)
    {
        if (RuleLog.Due("HubGeometry.Flat", 2d)) RuleLog.Every("HubGeometry.Flat", 2d, $"HubGeometry.Flat(v={v})");
        v.y = 0f;
        { var returnedAt49 = v.magnitude; if (RuleLog.Due("HubGeometry.Flat:49", 2d)) RuleLog.Every("HubGeometry.Flat:49", 2d, $"HubGeometry.Flat: returns {returnedAt49} (line 49)"); return returnedAt49; }
    }
}
