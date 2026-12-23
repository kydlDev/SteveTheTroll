// FarmAim.cs - Where a farming troll aims (D-059 / D-082), moved out of TrollFarmer unchanged (D-170, ...

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     Where a farming troll aims (D-059 / D-082), moved out of TrollFarmer unchanged (D-170, class size). Trees: the
///     trunk at chest height. Logs and other long sources: the nearest point on the collider's long axis (D-059,
///     TEST-025: a lying log's world bounds are a big box - the troll stood inside it, "0.0 m" away, and swung at
///     nothing). Others: the nearest point of the collider bounds (its centre when the troll stands inside them).
///     Always at chest height.
/// </summary>
internal static class FarmAim
{
    private const int Axes = 3;

    private const float Doubled = 2f;
    private const float Halved = 0.5f;
    private const float ChestMetres = 1.5f;
    private const float TinySquare = 0.01f;

    /// Expected outcome: the aim point; `hit` becomes the source's nearest live hit area when it has one (a vein / big
    /// rock).
    internal static Vector3 Point(GameObject target, ref Collider hit, Vector3 me)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmAim.Point", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmAim.Point", RuleLog.StatusSeconds, $"FarmAim.Point(target={target}, hit={hit}, me={me})");
        }

        Collider area = TrollFarming.LiveArea(target, me); // D-082
        if (area != null && area != hit)
        {
            hit = area;
        }

        Bounds b = hit.bounds;
        Vector3 p;
        Vector3 a;
        Vector3 e;
        if (target.GetComponent<TreeBase>() != null)
        {
            p = target.transform.position;
        }
        else if (LongAxis(hit, out a, out e))
        {
            p = Vector3.Lerp(a, e, TamingRules.SegmentT(a.x, a.z, e.x, e.z, me.x, me.z));
        }
        else
        {
            p = b.ClosestPoint(me);
            p.y = me.y;
            if ((p - me).sqrMagnitude < TinySquare)
            {
                p = b.center;
            }
        }

        p.y = Mathf.Clamp(me.y + ChestMetres, b.min.y, b.max.y);
        Vector3 pointResult = p;
        if (RuleLog.IsOn() && ModLog.IsDue("FarmAim.Point:60", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmAim.Point:60", RuleLog.StatusSeconds, $"FarmAim.Point: returns {pointResult}");
        }

        return pointResult;
    }

    // The long axis of an elongated collider (box / capsule / mesh), as two world points. Expected outcome: false when
    // it is not clearly longer in one direction (then the bounds are used).
    private static bool LongAxis(Collider c, out Vector3 a, out Vector3 b)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("FarmAim.LongAxis", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmAim.LongAxis", RuleLog.StatusSeconds, $"FarmAim.LongAxis(c={c})");
        }

        a = b = Vector3.zero;
        Vector3 centre;
        Vector3 size;
        bool longAxis;
        if (Shape(c, out centre, out size))
        {
            Vector3 ls = c.transform.lossyScale;
            var world = new Vector3(Mathf.Abs(size.x * ls.x), Mathf.Abs(size.y * ls.y), Mathf.Abs(size.z * ls.z));
            int k = world.y >= world.z ? 1 : 2;
            if (world.x >= world.y && world.x >= world.z)
            {
                k = 0;
            }

            float longest = world[k];
            float other = Mathf.Max(world[(k + 1) % 3], world[(k + 2) % 3]);
            longAxis = longest >= ChestMetres * other;
            if (longAxis)
            {
                Vector3 dir = Vector3.zero;
                dir[k] = Mathf.Max(0f, size[k] - Mathf.Min(size[(k + 1) % Axes], size[(k + Axes - 1) % Axes])) * Halved;
                a = c.transform.TransformPoint(centre - dir);
                b = c.transform.TransformPoint(centre + dir);
            }
        }
        else
        {
            longAxis = c == null;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("FarmAim.LongAxis:106", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmAim.LongAxis:106", RuleLog.StatusSeconds, $"FarmAim.LongAxis: returns {longAxis}");
        }

        return longAxis;
    }

    // The local centre and size of a box, capsule or mesh collider. Expected outcome: false for any other collider.
    private static bool Shape(Collider c, out Vector3 centre, out Vector3 size)
    {
        centre = size = Vector3.zero;
        var box = c as BoxCollider;
        var cap = c as CapsuleCollider;
        var mesh = c as MeshCollider;
        bool known = true;
        if (box != null)
        {
            centre = box.center;
            size = box.size;
        }
        else if (cap != null)
        {
            centre = cap.center;
            size = Vector3.one * cap.radius * Doubled;
            size[cap.direction] = Mathf.Max(cap.height, cap.radius * Doubled);
        }
        else if (mesh != null && mesh.sharedMesh != null)
        {
            centre = mesh.sharedMesh.bounds.center;
            size = mesh.sharedMesh.bounds.size;
        }
        else
        {
            known = false;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("FarmAim.Shape:143", RuleLog.StatusSeconds))
        {
            ModLog.Every("FarmAim.Shape:143", RuleLog.StatusSeconds, $"FarmAim.Shape: returns {known} - inputs (c={c})");
        }

        return known;
    }
}
