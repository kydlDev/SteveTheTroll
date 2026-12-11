using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Movement.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Infrastructure;

/// <summary>
///     T-217 O3: the one place that asks a collider for its closest point. Shapes Unity cannot answer (a non-convex
///     mesh such as a rock's base_model, terrain) get the closest point of their bounds instead of Unity's warning and
///     a wrong answer; each such collider is named once in the log with who asked.
/// </summary>
internal static class ColliderPoints
{
    private const int NamedLimit = 64;
    private static readonly HashSet<int> Named = new();

    /// How often the bounds were used instead of Collider.ClosestPoint this session (in-game test / lab).
    internal static int BoundsFallbacks { get; private set; }

    internal static ColliderShape ShapeOf(Collider c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf", 2d))
        {
            ModLog.Every("ColliderPoints.ShapeOf", 2d, $"ColliderPoints.ShapeOf(c={c})");
        }

        switch (c)
        {
            case BoxCollider:
            {
                ColliderShape box = ColliderShape.Box;
                if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:27", 2d))
                {
                    ModLog.Every("ColliderPoints.ShapeOf:27", 2d,
                        $"ColliderPoints.ShapeOf: returns {box} (line 27)");
                }

                return box;
            }
            case SphereCollider:
            {
                ColliderShape sphere = ColliderShape.Sphere;
                if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:29", 2d))
                {
                    ModLog.Every("ColliderPoints.ShapeOf:29", 2d,
                        $"ColliderPoints.ShapeOf: returns {sphere} (line 29)");
                }

                return sphere;
            }
            case CapsuleCollider:
            {
                ColliderShape capsule = ColliderShape.Capsule;
                if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:31", 2d))
                {
                    ModLog.Every("ColliderPoints.ShapeOf:31", 2d,
                        $"ColliderPoints.ShapeOf: returns {capsule} (line 31)");
                }

                return capsule;
            }
            case MeshCollider mesh:
            {
                ColliderShape shapeOf = mesh.convex ? ColliderShape.ConvexMesh : ColliderShape.ConcaveMesh;
                if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:33", 2d))
                {
                    ModLog.Every("ColliderPoints.ShapeOf:33", 2d,
                        $"ColliderPoints.ShapeOf: returns {shapeOf} (line 33)");
                }

                return shapeOf;
            }
            default:
            {
                ColliderShape other = ColliderShape.Other;
                if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.ShapeOf:35", 2d))
                {
                    ModLog.Every("ColliderPoints.ShapeOf:35", 2d,
                        $"ColliderPoints.ShapeOf: returns {other} (line 35)");
                }

                return other;
            }
        }
    }

    /// Expected outcome: the point of `c` nearest to `from` - exact for the four shapes Unity supports, the nearest
    /// point of the collider's bounds otherwise. `asker` is a constant name ("TrollRecovery.Rage") for the one log line
    /// per collider.
    internal static Vector3 Closest(Collider c, Vector3 from, string asker)
    {
        ColliderShape shape = ShapeOf(c);
        if (ClosestPointRules.ExactSupported(shape))
        {
            {
                Vector3 closestPoint = c.ClosestPoint(from);
                if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.Closest:46", 2d))
                {
                    ModLog.Every("ColliderPoints.Closest:46", 2d,
                        $"ColliderPoints.Closest: returns {closestPoint} (line 46)");
                }

                return closestPoint;
            }
        }

        BoundsFallbacks++;
        Vector3 onBounds = c.bounds.ClosestPoint(from);
        if (Named.Count < NamedLimit && Named.Add(c.GetInstanceID()))
        {
            ModLog.Verbose(
                $"ColliderPoints: {c.name} ({shape}, bounds {c.bounds.size:F1} m) cannot give an exact closest point " +
                $"- its bounds are used ({Vector3.Distance(from, onBounds):F1} m from the asked point), asked " +
                $"by {asker}; {BoundsFallbacks} fallback(s) so far");
        }

        {
            Vector3 closestResult = onBounds;
            if (RuleLog.IsOn() && ModLog.IsDue("ColliderPoints.Closest:56", 2d))
            {
                ModLog.Every("ColliderPoints.Closest:56", 2d,
                    $"ColliderPoints.Closest: returns {closestResult} (line 56)");
            }

            return closestResult;
        }
    }
}
