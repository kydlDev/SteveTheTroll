using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Movement.Domain;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Infrastructure;

/// <summary>
///     T-217 O3: the one place that asks a collider for its closest point. Shapes Unity cannot answer (a non-convex mesh such as a rock's base_model, terrain) get the
///     closest point of their bounds instead of Unity's warning and a wrong answer; each such collider is named once in the log with who asked.
/// </summary>
internal static class ColliderPoints
{
    private const int NamedLimit = 64;
    private static readonly HashSet<int> Named = new();

    /// How often the bounds were used instead of Collider.ClosestPoint this session (in-game test / lab).
    internal static int BoundsFallbacks { get; private set; }

    internal static ColliderShape ShapeOf(Collider c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf", 2d)) ModLog.Every("ColliderPoints.ShapeOf", 2d, $"ColliderPoints.ShapeOf(c={c})");
        switch (c)
        {
            case BoxCollider:
                { var returnedAt27 = ColliderShape.Box; if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:27", 2d)) ModLog.Every("ColliderPoints.ShapeOf:27", 2d, $"ColliderPoints.ShapeOf: returns {returnedAt27} (line 27)"); return returnedAt27; }
            case SphereCollider:
                { var returnedAt29 = ColliderShape.Sphere; if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:29", 2d)) ModLog.Every("ColliderPoints.ShapeOf:29", 2d, $"ColliderPoints.ShapeOf: returns {returnedAt29} (line 29)"); return returnedAt29; }
            case CapsuleCollider:
                { var returnedAt31 = ColliderShape.Capsule; if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:31", 2d)) ModLog.Every("ColliderPoints.ShapeOf:31", 2d, $"ColliderPoints.ShapeOf: returns {returnedAt31} (line 31)"); return returnedAt31; }
            case MeshCollider mesh:
                { var returnedAt33 = mesh.convex ? ColliderShape.ConvexMesh : ColliderShape.ConcaveMesh; if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:33", 2d)) ModLog.Every("ColliderPoints.ShapeOf:33", 2d, $"ColliderPoints.ShapeOf: returns {returnedAt33} (line 33)"); return returnedAt33; }
            default:
                { var returnedAt35 = ColliderShape.Other; if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:35", 2d)) ModLog.Every("ColliderPoints.ShapeOf:35", 2d, $"ColliderPoints.ShapeOf: returns {returnedAt35} (line 35)"); return returnedAt35; }
        }
    }

    /// Expected outcome: the point of `c` nearest to `from` - exact for the four shapes Unity supports, the nearest point of the collider's bounds otherwise.
    /// `asker` is a constant name ("TrollRecovery.Rage") for the one log line per collider.
    internal static Vector3 Closest(Collider c, Vector3 from, string asker)
    {
        ColliderShape shape = ShapeOf(c);
        if (ClosestPointRules.ExactSupported(shape))
        {
            { var returnedAt46 = c.ClosestPoint(from); if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.Closest:46", 2d)) ModLog.Every("ColliderPoints.Closest:46", 2d, $"ColliderPoints.Closest: returns {returnedAt46} (line 46)"); return returnedAt46; }
        }

        BoundsFallbacks++;
        Vector3 onBounds = c.bounds.ClosestPoint(from);
        if (Named.Count < NamedLimit && Named.Add(c.GetInstanceID()))
        {
            ModLog.Verbose($"ColliderPoints: {c.name} ({shape}, bounds {c.bounds.size:F1} m) cannot give an exact closest point - its bounds are used ({Vector3.Distance(from, onBounds):F1} m from the asked point), asked by {asker}; {BoundsFallbacks} fallback(s) so far");
        }

        { var returnedAt56 = onBounds; if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.Closest:56", 2d)) ModLog.Every("ColliderPoints.Closest:56", 2d, $"ColliderPoints.Closest: returns {returnedAt56} (line 56)"); return returnedAt56; }
    }
}
