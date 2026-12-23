// SlipperDropModel.cs - The look of the item lying on the ground: the cloned belt keeps its ground model in ...

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Fit;
using SteveTheTroll.Integrations.Unity;
using UnityEngine;

namespace SteveTheTroll.Features.Slippers.Infrastructure;

/// <summary>
///     The look of the item lying on the ground: the cloned belt keeps its ground model in the child "attach" (worn
///     parts are "attach_*"). Its belt mesh is replaced by a pair of plush slippers from the bundle prefab
///     "SlipperParts" (static meshes, toe at -Z) plus one box collider around both, so the item still lands, rolls and
///     can be picked up. Colours use the slipper brightness from the config.
/// </summary>
internal static class SlipperDropModel
{
    private const double LongestCollider = 0.6;

    private const int BoxCorners = 8;
    private const double ShortestCollider = 0.1;

    private const string PartsPrefab = BundleAssets.SlipperParts;
    private const string GroundChild = "attach";
    private const float PairGap = 0.015f; // m between the two slippers
    private const float PairToeIn = 8f; // deg each slipper turns inwards (looks placed, not lined up)

    /// Expected outcome: "attach" holds 2 slippers and a collider (returns that check; false keeps whatever was there).
    internal static bool Build(GameObject itemPrefab)
    {
        GameObject parts = BundleAssets.Load<GameObject>(PartsPrefab);
        Transform ground = itemPrefab != null ? itemPrefab.transform.Find(GroundChild) : null;
        if (parts == null || ground == null)
        {
            ModLog.Warn("SlipperDropModel: parts prefab " + (parts != null) + ", ground child '" + GroundChild + "' " +
                        (ground != null) + " - the dropped item keeps the belt look");
            if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.Build:35", RuleLog.StatusSeconds))
            {
                ModLog.Every("SlipperDropModel.Build:35", RuleLog.StatusSeconds,
                    $"SlipperDropModel.Build: returns false - inputs (itemPrefab={itemPrefab})");
            }

            return false;
        }

        int layer = ground.gameObject.layer;
        var old = new List<GameObject>();
        foreach (Transform c in ground)
        {
            old.Add(c.gameObject);
            layer = c.gameObject.layer;
        }

        foreach (GameObject go in old)
        {
            Object.DestroyImmediate(go, true);
        }

        foreach (Collider col in ground.GetComponents<Collider>())
        {
            Object.DestroyImmediate(col, true);
        }

        LODGroup lod = ground.GetComponent<LODGroup>();
        if (lod != null)
        {
            Object.DestroyImmediate(lod, true);
        }

        ModLog.Verbose("SlipperDropModel: removed " + old.Count + " belt part(s) under " + GroundChild + ", layer " +
                       LayerMask.LayerToName(layer));

        var mats = new Dictionary<Material, Material>();
        Bounds width = MeshBounds(parts);
        float dx = FitGeometry.PairOffset(width.size.x, PairGap);
        Transform left = AddSlipper(parts, ground, "SlipperDropLeft", new Vector3(-dx, 0f, 0f), PairToeIn, layer, mats);
        Transform right = AddSlipper(parts, ground, "SlipperDropRight", new Vector3(dx, 0f, 0f), -PairToeIn, layer,
            mats);

        BoxCollider box = ground.gameObject.AddComponent<BoxCollider>();
        var all = new Bounds(ground.InverseTransformPoint(left.position), Vector3.zero);
        foreach (MeshFilter r in ground.GetComponentsInChildren<MeshFilter>(true))
        {
            Encapsulate(ref all, ground, r);
        }

        box.center = all.center;
        box.size = all.size;
        ModLog.Verbose("SlipperDropModel: 2 slippers (width " + width.size.x.ToString("F3", CultureInfo.InvariantCulture) + " m), collider centre " +
                       box.center.ToString("F3", CultureInfo.InvariantCulture) + " size " + box.size.ToString("F3", CultureInfo.InvariantCulture) + " m");
        ModLog.CheckRange("SlipperDropModel: collider length", box.size.z, ShortestCollider, LongestCollider, "m");
        bool ok = left != null && right != null && box.size.sqrMagnitude > 0f;
        bool build = ok;
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.Build:85", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperDropModel.Build:85", RuleLog.StatusSeconds,
                $"SlipperDropModel.Build: returns {build}");
        }

        return build;
    }

    private static Transform AddSlipper(GameObject parts, Transform ground, string name, Vector3 pos, float yaw,
        int layer, Dictionary<Material, Material> mats)
    {
        GameObject go = Object.Instantiate(parts, ground, false);
        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
        }

        foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] shared = mr.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
            {
                shared[i] = Tinted(shared[i], mr.name, mats);
            }

            mr.sharedMaterials = shared;
        }

        return go.transform;
    }

    /// One tinted copy per source material: upper/lining x Brightness, rim x RimBrightness, sole unchanged (as
    /// SlipperDriver).
    private static Material Tinted(Material src, string part, Dictionary<Material, Material> mats)
    {
        if (src == null || !src.HasProperty("_Color"))
        {
            Material tintedResult = src;
            if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.Tinted:119", RuleLog.StatusSeconds))
            {
                ModLog.Every("SlipperDropModel.Tinted:119", RuleLog.StatusSeconds,
                    $"SlipperDropModel.Tinted: returns {tintedResult}");
            }

            return tintedResult;
        }

        Material copy;
        if (mats.TryGetValue(src, out copy))
        {
            Material copyResult = copy;
            if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.Tinted:125", RuleLog.StatusSeconds))
            {
                ModLog.Every("SlipperDropModel.Tinted:125", RuleLog.StatusSeconds,
                    $"SlipperDropModel.Tinted: returns {copyResult}");
            }

            return copyResult;
        }

        float k = 1f;
        if (part == "SlipperRim")
        {
            k = ModSettings.SlipperRimBrightness.Value;
        }
        else if (part == "SlipperUpper")
        {
            k = ModSettings.SlipperBrightness.Value;
        }
        else
        {
            // nothing else to do for this case
        }

        copy = new Material(src) { name = src.name + "_drop" };
        Color c = src.GetColor("_Color");
        copy.SetColor("_Color", new Color(c.r * k, c.g * k, c.b * k, c.a));
        mats[src] = copy;
        ModLog.Verbose("SlipperDropModel: material " + copy.name + " x" + k.ToString("F2", CultureInfo.InvariantCulture));
        return copy;
    }

    private static Bounds MeshBounds(GameObject parts)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.MeshBounds", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperDropModel.MeshBounds", RuleLog.StatusSeconds, $"SlipperDropModel.MeshBounds(parts={parts})");
        }

        var b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in parts.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null)
            {
                continue;
            }

            if (first)
            {
                b = mf.sharedMesh.bounds;
                first = false;
            }
            else
            {
                b.Encapsulate(mf.sharedMesh.bounds);
            }
        }

        Bounds meshBounds = b;
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.MeshBounds:161", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperDropModel.MeshBounds:161", RuleLog.StatusSeconds,
                $"SlipperDropModel.MeshBounds: returns {meshBounds}");
        }

        return meshBounds;
    }

    private static void Encapsulate(ref Bounds all, Transform ground, MeshFilter mf)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.Encapsulate", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperDropModel.Encapsulate", RuleLog.StatusSeconds,
                $"SlipperDropModel.Encapsulate(all={all}, ground={ground}, mf={mf})");
        }

        if (mf.sharedMesh == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("SlipperDropModel.Encapsulate:169", RuleLog.StatusSeconds))
            {
                ModLog.Every("SlipperDropModel.Encapsulate:169", RuleLog.StatusSeconds,
                    $"SlipperDropModel.Encapsulate: returns - inputs (all={all}, ground={ground}, " +
                    $"mf={mf})");
            }

            return;
        }

        Bounds mb = mf.sharedMesh.bounds;
        for (int i = 0; i < BoxCorners; i++)
        {
            all.Encapsulate(ground.InverseTransformPoint(mf.transform.TransformPoint(FitGeometry.BoxCorner(mb, i))));
        }
    }
}
