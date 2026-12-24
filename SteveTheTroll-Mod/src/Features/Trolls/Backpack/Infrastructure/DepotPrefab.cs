// DepotPrefab.cs - D-064: the troll depot frame as our own networked prefab "STT_TrollDepot" (built once ...

using System;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     D-064: the troll depot frame as our own networked prefab "STT_TrollDepot" (built once the game's prefabs exist):
///     copies of the wood poles / floors (meshes + solid colliders, nothing that wears or breaks, no material refund),
///     a Piece so the hammer can remove it. The 4 chests are the game's own reinforced chests, spawned next to it
///     (TrollDepot) - the game allows one Container per networked object.
/// </summary>
internal static class DepotPrefab
{
    private const int BoxCorners = 8;
    private const float ThinnestPart = 0.1f;
    private const float WorthACollider = 0.5f;

    internal const string Name = "STT_TrollDepot";

    private const string FloorPrefab = "wood_floor";
    private const float Clearance = 0.02f;
    private const float MaxLift = 0.15f;
    private static readonly string[] LowerDetail = { "lod1", "lod2", "lod3" };

    /// Level height (m): the next depot of a stack stands here (top of the wood floors); measured when the prefab is
    /// built.
    internal static float Height { get; set; } = 1.05f;

    /// D-090 / D-095: how far the floors were lifted above the chest lids at build (-1 = not built yet;
    /// World_DepotGround checks it).
    internal static float Lift { get; set; } = -1f;

    internal static void Install()
    {
        if (RuleLog.Due("DepotPrefab.Install", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.Install", RuleLog.StatusSeconds,
                $"DepotPrefab.Install: entered (tick {Environment.TickCount})");
        }

        KyPrefabs.WhenVanillaAvailable(Build);
    }

    /// How far the floors go up so the chest lids (chest on y 0) stay below the floors' underside. 0 when they already
    /// do.
    private static float FloorLift()
    {
        GameObject chest = KyPrefabs.Get(DepotData.ChestPrefab);
        GameObject floor = KyPrefabs.Get(FloorPrefab);
        if (chest == null || floor == null)
        {
            ModLog.Warn(
                $"DepotPrefab: chest / floor prefab missing - floors not lifted (tick {Environment.TickCount})");
            return 0f;
        }

        float chestBottom;
        float chestTop;
        float floorBottom;
        float floorTop;
        MeshSpan(chest, out chestBottom, out chestTop);
        MeshSpan(floor, out floorBottom, out floorTop);
        float floorY = 0f;
        foreach (DepotData.Part p in DepotData.Frame)
        {
            if (p.Prefab == FloorPrefab)
            {
                floorY = p.Y;
                break;
            }
        }

        // D-095 (TEST-040: an inactive chest part measured 1.61 m and lifted the floors 0.77 m): only drawn parts
        // count, and only the floors' TOP face has to clear the lid (a lid inside the floor slab is hidden; the flicker
        // was the two top faces at one height)
        float lift = DepotData.FloorLift(chestTop, floorY + floorTop, Clearance);
        if (lift > MaxLift)
        {
            ModLog.Warn("DepotPrefab: floor lift " + lift.ToString("F3", CultureInfo.InvariantCulture)
                                                   + " m is more than " + MaxLift +
                                                   " m - measuring went wrong, capped");
            lift = MaxLift;
        }

        ModLog.Info("DepotPrefab: chest lid at " + chestTop.ToString("F3", CultureInfo.InvariantCulture)
                                                 + " m, floor top at " +
                                                 (floorY + floorTop).ToString("F3", CultureInfo.InvariantCulture) +
                                                 " m (underside "
                                                 + (floorY + floorBottom).ToString("F3", CultureInfo.InvariantCulture) +
                                                 ") -> floors lifted " +
                                                 lift.ToString("F3", CultureInfo.InvariantCulture) + " m");
        float floorLift = lift;
        if (RuleLog.Due("DepotPrefab.FloorLift:89", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.FloorLift:89", RuleLog.StatusSeconds,
                $"DepotPrefab.FloorLift: returns {floorLift}");
        }

        return floorLift;
    }

    /// Lowest / highest mesh point of a prefab in its own space (inactive prefabs have no renderer bounds).
    private static void MeshSpan(GameObject prefab, out float bottom, out float top)
    {
        if (RuleLog.Due("DepotPrefab.MeshSpan", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.MeshSpan", RuleLog.StatusSeconds, $"DepotPrefab.MeshSpan(prefab={prefab})");
        }

        bottom = float.MaxValue;
        top = float.MinValue;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (Counts(mf, prefab))
            {
                Extend(mf, prefab, ref bottom, ref top);
            }
        }

        if (bottom > top)
        {
            bottom = 0f;
            top = 0f;
        }
    }

    // A drawn mesh that is not one of the LOD copies.
    private static bool Counts(MeshFilter mf, GameObject prefab)
    {
        Renderer r = mf.sharedMesh != null ? mf.GetComponent<Renderer>() : null;
        string n = mf.gameObject.name.ToLowerInvariant();
        bool lower = Array.Exists(LowerDetail, n.Contains);
        bool counts = r != null && r.enabled && Drawn(mf.transform, prefab.transform) && !lower;
        if (RuleLog.Due("DepotPrefab.Counts:130", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.Counts:130", RuleLog.StatusSeconds,
                $"DepotPrefab.Counts: returns {counts} - inputs (mf={mf})");
        }

        return counts;
    }

    // Widens the span by the 8 corners of the mesh bounds, in the prefab's space.
    private static void Extend(MeshFilter mf, GameObject prefab, ref float bottom, ref float top)
    {
        Bounds b = mf.sharedMesh.bounds;
        for (int k = 0; k < BoxCorners; k++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents,
                new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
            float y = prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(corner)).y;
            bottom = Mathf.Min(bottom, y);
            top = Mathf.Max(top, y);
        }

        if (RuleLog.Due("DepotPrefab.Extend:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.Extend:0", RuleLog.StatusSeconds,
                $"DepotPrefab.Extend: done - bottom {bottom}, top {top} - inputs (mf={mf})");
        }
    }

    // Every part between the mesh and the prefab root is switched on (worn / broken / open variants are off in the
    // prefab).
    private static bool Drawn(Transform t, Transform root)
    {
        if (RuleLog.Due("DepotPrefab.Drawn", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.Drawn", RuleLog.StatusSeconds, $"DepotPrefab.Drawn(t={t}, root={root})");
        }

        for (Transform c = t; c != null && c != root; c = c.parent)
        {
            if (!c.gameObject.activeSelf)
            {
                if (RuleLog.Due("DepotPrefab.Drawn:172", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("DepotPrefab.Drawn:172", RuleLog.StatusSeconds,
                        $"DepotPrefab.Drawn: returns false - inputs (t={t}, root={root})");
                }

                return false;
            }
        }

        if (RuleLog.Due("DepotPrefab.Drawn:184", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.Drawn:184", RuleLog.StatusSeconds,
                $"DepotPrefab.Drawn: returns true - inputs (t={t}, root={root})");
        }

        return true;
    }

    private static void Build()
    {
        if (KyPrefabs.Get(Name) == null)
        {
            BuildNew();
        }

        if (RuleLog.Due("DepotPrefab.Build:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.Build:0", RuleLog.StatusSeconds,
                $"DepotPrefab.Build: done - inputs (name={Name}, tick {Environment.TickCount})");
        }
    }

    // Builds the depot prefab from the frame parts and registers it.
    private static void BuildNew()
    {
        GameObject go = KyPrefabs.CreateEmpty(Name, false);
        foreach (Collider c in go.GetComponents<Collider>())
        {
            Object.DestroyImmediate(c);
        }

        foreach (MeshRenderer r in go.GetComponents<MeshRenderer>())
        {
            Object.DestroyImmediate(r);
        }

        foreach (MeshFilter f in go.GetComponents<MeshFilter>())
        {
            Object.DestroyImmediate(f);
        }

        ZNetView view = go.GetComponent<ZNetView>();
        if (view == null)
        {
            view = go.AddComponent<ZNetView>();
        }

        view.m_persistent = true;
        int parts = 0;
        int cols = 0;
        int missing = 0;
        float top = 0f;
        // D-090 (user: "the top of the chest structure is flickering"): the reinforced chests' lids reached the floors'
        // top face (z-fighting). The floors are lifted until their underside clears the chest lids by Clearance.
        float lift = FloorLift();
        Lift = lift;
        foreach (DepotData.Part p in DepotData.Frame)
        {
            GameObject prefab = KyPrefabs.Get(p.Prefab);
            if (prefab == null)
            {
                missing++;
                ModLog.Warn("DepotPrefab: piece '" + p.Prefab + "' not found");
            }
            else
            {
                cols += AddPart(go, prefab, p, lift, ref top);
                parts++;
            }
        }

        if (top > WorthACollider)
        {
            Height = top;
        }

        Piece piece = go.AddComponent<Piece>();
        piece.m_name = Loc.Token("stevethetroll_depot_piece");
        piece.m_description = Loc.Token("stevethetroll_depot_piece_desc");
        piece.m_canBeRemoved = true;
        piece.m_resources = new Piece.Requirement[0];
        KyPrefabs.Add(go);
        ModLog.Info("DepotPrefab: " + Name + " built: " + parts + " part(s), " + cols + " collider(s), " + missing +
                    " missing, level height " + Height.ToString("F2", CultureInfo.InvariantCulture) + " m");
        ModLog.Check("DepotPrefab: frame parts", parts, DepotData.Frame.Length, 0, "");
        if (RuleLog.Due("DepotPrefab.BuildNew:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.BuildNew:0", RuleLog.StatusSeconds,
                $"DepotPrefab.BuildNew: done - {parts} part(s), {cols} collider(s), {missing} missing");
        }
    }

    // One frame part: a visual copy in place (the floors lifted, the poles grown by the lift so the floors still rest
    // on them), its colliders, and the highest point so far. Returns the number of colliders added.
    private static int AddPart(GameObject go, GameObject prefab, DepotData.Part p, float lift, ref float top)
    {
        GameObject copy = BackpackVisual.VisualCopy(prefab, out int unused);
        copy.transform.SetParent(go.transform, false);
        copy.transform.localPosition = new Vector3(p.X, p.Y + (p.Prefab == FloorPrefab ? lift : 0f), p.Z);
        if (p.Prefab != FloorPrefab && lift > 0f)
        {
            float pb;
            float pt;
            MeshSpan(prefab, out pb, out pt);
            if (pt - pb > ThinnestPart)
            {
                float s = 1f + lift / (pt - pb);
                copy.transform.localScale = new Vector3(1f, s, 1f);
                copy.transform.localPosition = new Vector3(p.X, p.Y + pb - pb * s, p.Z);
            }
        }

        copy.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
        int cols = PieceCopy.Colliders(prefab, copy.transform);
        // the prefab container is inactive (no physics bounds): measure the meshes
        foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null)
            {
                top = TopOf(go, mf, top);
            }
        }

        if (RuleLog.Due("DepotPrefab.AddPart:303", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.AddPart:303", RuleLog.StatusSeconds,
                $"DepotPrefab.AddPart: returns {cols} - inputs (prefab={prefab}, lift={lift}, top={top})");
        }

        return cols;
    }

    // The highest point (in the depot's space) of the mesh's bounding box or `top`, whichever is higher.
    private static float TopOf(GameObject go, MeshFilter mf, float top)
    {
        float highest = top;
        Bounds b = mf.sharedMesh.bounds;
        for (int k = 0; k < BoxCorners; k++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents,
                new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
            highest = Mathf.Max(highest, go.transform.InverseTransformPoint(mf.transform.TransformPoint(corner)).y);
        }

        if (RuleLog.Due("DepotPrefab.TopOf:323", RuleLog.StatusSeconds))
        {
            RuleLog.Every("DepotPrefab.TopOf:323", RuleLog.StatusSeconds,
                $"DepotPrefab.TopOf: returns {highest} - inputs (mf={mf}, top={top})");
        }

        return highest;
    }
}
