// PieceCopy.cs - D-064: copies of a building piece's solid colliders (no networking, no WearNTear) for ...

using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     D-064: copies of a building piece's solid colliders (no networking, no WearNTear) for the troll depot frame.
/// </summary>
internal static class PieceCopy
{
    /// Copies the non-trigger colliders of the piece (not those of its worn / broken looks) under `to`. Expected
    /// outcome: how many.
    internal static int Colliders(GameObject prefab, Transform to)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("PieceCopy.Colliders", RuleLog.StatusSeconds))
        {
            ModLog.Every("PieceCopy.Colliders", RuleLog.StatusSeconds, $"PieceCopy.Colliders(prefab={prefab}, to={to})");
        }

        Transform src = prefab.transform;
        WearNTear wnt = prefab.GetComponent<WearNTear>();
        int n = 0;
        foreach (Collider col in prefab.GetComponentsInChildren<Collider>(true))
        {
            if (col.isTrigger || Skip(wnt, col.transform))
            {
                continue;
            }

            var part = new GameObject(col.name + "_col");
            part.layer = col.gameObject.layer;
            part.transform.SetParent(to, false);
            part.transform.localPosition = src.InverseTransformPoint(col.transform.position);
            part.transform.localRotation = Quaternion.Inverse(src.rotation) * col.transform.rotation;
            Vector3 ls = col.transform.lossyScale;
            Vector3 ps = src.lossyScale;
            part.transform.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z);
            var box = col as BoxCollider;
            var sph = col as SphereCollider;
            var cap = col as CapsuleCollider;
            var mesh = col as MeshCollider;
            if (box != null)
            {
                BoxCollider c = part.AddComponent<BoxCollider>();
                c.center = box.center;
                c.size = box.size;
            }
            else if (sph != null)
            {
                SphereCollider c = part.AddComponent<SphereCollider>();
                c.center = sph.center;
                c.radius = sph.radius;
            }
            else if (cap != null)
            {
                CapsuleCollider c = part.AddComponent<CapsuleCollider>();
                c.center = cap.center;
                c.radius = cap.radius;
                c.height = cap.height;
                c.direction = cap.direction;
            }
            else if (mesh != null && mesh.sharedMesh != null)
            {
                MeshCollider c = part.AddComponent<MeshCollider>();
                c.sharedMesh = mesh.sharedMesh;
                c.convex = mesh.convex;
            }
            else
            {
                Object.Destroy(part);
                continue;
            }

            n++;
        }

        int collidersResult = n;
        if (RuleLog.IsOn() && ModLog.IsDue("PieceCopy.Colliders:71", RuleLog.StatusSeconds))
        {
            ModLog.Every("PieceCopy.Colliders:71", RuleLog.StatusSeconds, $"PieceCopy.Colliders: returns {collidersResult}");
        }

        return collidersResult;
    }

    // Colliders of the worn / broken look (when those are separate from the new look) are left out.
    private static bool Skip(WearNTear wnt, Transform t)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("PieceCopy.Skip", RuleLog.StatusSeconds))
        {
            ModLog.Every("PieceCopy.Skip", RuleLog.StatusSeconds, $"PieceCopy.Skip(wnt={wnt}, t={t})");
        }

        if (wnt == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("PieceCopy.Skip:80", RuleLog.StatusSeconds))
            {
                ModLog.Every("PieceCopy.Skip:80", RuleLog.StatusSeconds,
                    $"PieceCopy.Skip: returns false - inputs (wnt={wnt}, t={t})");
            }

            return false;
        }

        if (wnt.m_new != null && t.IsChildOf(wnt.m_new.transform))
        {
            if (RuleLog.IsOn() && ModLog.IsDue("PieceCopy.Skip:85", RuleLog.StatusSeconds))
            {
                ModLog.Every("PieceCopy.Skip:85", RuleLog.StatusSeconds,
                    $"PieceCopy.Skip: returns false - inputs (wnt={wnt}, t={t})");
            }

            return false;
        }

        return (wnt.m_worn != null && t.IsChildOf(wnt.m_worn.transform)) ||
               (wnt.m_broken != null && t.IsChildOf(wnt.m_broken.transform));
    }
}
