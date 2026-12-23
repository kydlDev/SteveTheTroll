// HubGeometry.cs - D-171 (P7): the two Vector3 helpers of the hub rules (nearest point, flat distance), ...

using System.Collections.Generic;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-171 (P7): the two Vector3 helpers of the hub rules (nearest point, flat distance), moved out of the game-free
///     HubRules (Domain may not name Unity types).
/// </summary>
internal static class HubGeometry
{
    /// Index of the point nearest to `at` (-1 for an empty list); `distance` = flat metres to it (-1).
    internal static int Nearest(IList<Vector3> points, Vector3 at, out float distance)
    {
        if (RuleLog.Due("HubGeometry.Nearest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubGeometry.Nearest", RuleLog.StatusSeconds,
                $"HubGeometry.Nearest(points={points}, at={at})");
        }

        int best = -1;
        distance = -1f;
        if (points == null)
        {
            int nearestResult = best;
            if (RuleLog.Due("HubGeometry.Nearest:22", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubGeometry.Nearest:22", RuleLog.StatusSeconds,
                    $"HubGeometry.Nearest: returns {nearestResult}");
            }

            return nearestResult;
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

        int bestResult = best;
        if (RuleLog.Due("HubGeometry.Nearest:35", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubGeometry.Nearest:35", RuleLog.StatusSeconds,
                $"HubGeometry.Nearest: returns {bestResult}");
        }

        return bestResult;
    }

    /// D-217: flat metres from the hub's OUTER edge to `at` (0 inside the building) - what every hub rule is given
    /// (HubRules.EdgeDistance).
    internal static float FromEdge(Vector3 hubPos, Vector3 at)
    {
        if (RuleLog.Due("HubGeometry.FromEdge", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubGeometry.FromEdge", RuleLog.StatusSeconds,
                $"HubGeometry.FromEdge(hubPos={hubPos}, at={at})");
        }

        float edgeDistance = HubRules.EdgeDistance(Flat(hubPos - at));
        if (RuleLog.Due("HubGeometry.FromEdge:42", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubGeometry.FromEdge:42", RuleLog.StatusSeconds,
                $"HubGeometry.FromEdge: returns {edgeDistance}");
        }

        return edgeDistance;
    }

    internal static float Flat(Vector3 v)
    {
        if (RuleLog.Due("HubGeometry.Flat", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubGeometry.Flat", RuleLog.StatusSeconds, $"HubGeometry.Flat(v={v})");
        }

        v.y = 0f;
        float flatResult = v.magnitude;
        if (RuleLog.Due("HubGeometry.Flat:49", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubGeometry.Flat:49", RuleLog.StatusSeconds, $"HubGeometry.Flat: returns {flatResult}");
        }

        return flatResult;
    }
}
