// CostumeItems.Split1.cs - Size split of CostumeItems (PROJECT_RULES 7): the members of CostumeItems.cs that did ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Costume.Infrastructure;

// Size split of CostumeItems (PROJECT_RULES 7): the members of CostumeItems.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class CostumeItems
{
    private const float ThinnestBox = 0.1f;
    private const int BoxCorners = 8;

    // The 8 corners of every mesh of the look, in the space of the item.
    private static List<Vector3> LookPoints(Transform root, GameObject look)
    {
        var points = new List<Vector3>();
        foreach (MeshFilter mf in look.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null)
            {
                Matrix4x4 m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < BoxCorners; i++)
                {
                    points.Add(m.MultiplyPoint3x4(Corner(mb, i)));
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.LookPoints:496", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeItems.LookPoints:496", RuleLog.StatusSeconds,
                $"CostumeItems.LookPoints: returns {points.Count} point(s) - inputs (look={look})");
        }

        return points;
    }


    // Corner `i` (0 .. 7) of the box: the three low bits pick the side on x, y and z.
    private static Vector3 Corner(Bounds mb, int i)
    {
        Vector3 corner = mb.center + Vector3.Scale(mb.extents,
            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.Corner:509", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeItems.Corner:509", RuleLog.StatusSeconds,
                $"CostumeItems.Corner: returns {corner} - inputs (mb={mb}, i={i})");
        }

        return corner;
    }


    private static Bounds BoxAround(List<Vector3> points)
    {
        var b = new Bounds(points[0], Vector3.zero);
        for (int i = 1; i < points.Count; i++)
        {
            b.Encapsulate(points[i]);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.BoxAround:525", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeItems.BoxAround:525", RuleLog.StatusSeconds,
                $"CostumeItems.BoxAround: returns {b} - {points.Count} point(s)");
        }

        return b;
    }


    // The vanilla colliders of the item go; one box of the look's size takes their place.
    private static string ReplaceColliders(GameObject item, Bounds b)
    {
        int removed = 0;
        foreach (Collider c in item.GetComponentsInChildren<Collider>(true))
        {
            Object.DestroyImmediate(c, true);
            removed++;
        }

        BoxCollider box = item.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = Vector3.Max(b.size, Vector3.one * ThinnestBox);
        string text = "box collider " + box.size.ToString("F2", CultureInfo.InvariantCulture) + " m at " + box.center.ToString("F2", CultureInfo.InvariantCulture) +
                      " (vanilla colliders removed " + removed + ")";
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.ReplaceColliders:548", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeItems.ReplaceColliders:548", RuleLog.StatusSeconds,
                $"CostumeItems.ReplaceColliders: returns {text} - inputs (item={item})");
        }

        return text;
    }


    /// Removes the vanilla worn visual: children named attach / attach_* (the ground model stays).
    private static int StripWorn(GameObject prefab)
    {
        var doomed = new List<GameObject>();
        foreach (Transform c in prefab.transform)
        {
            if (c.name == "attach" || c.name.StartsWith("attach_", StringComparison.Ordinal))
            {
                doomed.Add(c.gameObject);
            }
        }

        foreach (GameObject go in doomed)
        {
            ModLog.Verbose("CostumeItems: " + prefab.name + " removing vanilla part " + go.name);
            Object.DestroyImmediate(go, true);
        }

        int count = doomed.Count;
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.StripWorn:577", RuleLog.StatusSeconds))
        {
            ModLog.Every("CostumeItems.StripWorn:423", RuleLog.StatusSeconds,
                $"CostumeItems.StripWorn: returns {count}");
        }

        return count;
    }
}
