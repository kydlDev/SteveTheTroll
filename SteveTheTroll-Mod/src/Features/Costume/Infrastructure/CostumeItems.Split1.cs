using System;
using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Integrations.KydlCore;
using SteveTheTroll.Integrations.Unity;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Costume.Infrastructure;

// Size split of CostumeItems (PROJECT_RULES 7): the members of CostumeItems.cs that did not fit the 500-line limit, unchanged.
internal static partial class CostumeItems
{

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
                for (int i = 0; i < 8; i++)
                {
                    points.Add(m.MultiplyPoint3x4(Corner(mb, i)));
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.LookPoints:496", 2d))
        {
            ModLog.Every("CostumeItems.LookPoints:496", 2d, $"CostumeItems.LookPoints: returns {points.Count} point(s) (line 496) - inputs (look={look})");
        }

        return points;
    }


    // Corner `i` (0 .. 7) of the box: the three low bits pick the side on x, y and z.
    private static Vector3 Corner(Bounds mb, int i)
    {
        Vector3 corner = mb.center + Vector3.Scale(mb.extents,
            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.Corner:509", 2d))
        {
            ModLog.Every("CostumeItems.Corner:509", 2d, $"CostumeItems.Corner: returns {corner} (line 509) - inputs (mb={mb}, i={i})");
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

        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.BoxAround:525", 2d))
        {
            ModLog.Every("CostumeItems.BoxAround:525", 2d, $"CostumeItems.BoxAround: returns {b} (line 525) - {points.Count} point(s)");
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
        box.size = Vector3.Max(b.size, Vector3.one * 0.1f);
        string text = "box collider " + box.size.ToString("F2") + " m at " + box.center.ToString("F2") +
                      " (vanilla colliders removed " + removed + ")";
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.ReplaceColliders:548", 2d))
        {
            ModLog.Every("CostumeItems.ReplaceColliders:548", 2d, $"CostumeItems.ReplaceColliders: returns {text} (line 548) - inputs (item={item})");
        }

        return text;
    }


    /// Removes the vanilla worn visual: children named attach / attach_* (the ground model stays).
    private static int StripWorn(GameObject prefab)
    {
        var doomed = new List<GameObject>();
        foreach (Transform c in prefab.transform)
        {
            if (c.name == "attach" || c.name.StartsWith("attach_"))
            {
                doomed.Add(c.gameObject);
            }
        }

        foreach (GameObject go in doomed)
        {
            ModLog.Verbose("CostumeItems: " + prefab.name + " removing vanilla part " + go.name);
            Object.DestroyImmediate(go, true);
        }

        {
            int count = doomed.Count;
            if (RuleLog.IsOn() && ModLog.IsDue("CostumeItems.StripWorn:577", 2d))
            {
                ModLog.Every("CostumeItems.StripWorn:423", 2d,
                    $"CostumeItems.StripWorn: returns {count} (line 577)");
            }

            return count;
        }
    }
}
