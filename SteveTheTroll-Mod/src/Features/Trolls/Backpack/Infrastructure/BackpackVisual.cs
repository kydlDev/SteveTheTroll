// BackpackVisual.cs - T-008b (D-053, D-054, D-057): the backpack on every tamed Troll, on every client ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     T-008b (D-053, D-054, D-057): the backpack on every tamed Troll, on every client (visual only): the user's
///     construction (BackpackData) rebuilt from the game's own piece prefabs - only their mesh renderers (the "new"
///     look of WearNTear pieces, no lower LODs), no colliders, no networking. Placed each LateUpdate behind the troll's
///     Spine2 in the troll's own frame (TrollBackpack Tunables: scale, back / up / side offset in metres, pitch / yaw /
///     roll), so it moves with the body but does not twist with the spine. Storage comes in T-008c.
/// </summary>
internal sealed class BackpackVisual : MonoBehaviour
{
    private const float LogPause = 10f;
    private const float HalfTurnDegrees = 180f;
    private const double StatusPause = 10d;

    private const string RootName = "STT_Backpack";
    private const string Bone = "Spine2";
    private const float ScanSeconds = 2f;
    private static float _nextScan;
    private static readonly List<Character> Trolls = new();
    private float _nextLog;
    private int _pieces;
    private int _chests;

    private Transform _root;
    private Transform _spine;

    private void Start()
    {
        _spine = Utils.FindChild(transform, Bone);
        var root = new GameObject(RootName);
        _root = root.transform;
        _root.SetParent(transform, false);
        int missing = 0;
        int renderers = 0;
        int empty = 0;
        for (int idx = 0; idx < BackpackData.Pieces.Length; idx++)
        {
            BackpackData.Piece p = BackpackData.Pieces[idx];
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(p.Prefab) : null;
            if (prefab == null)
            {
                missing++;
                ModLog.Warn("BackpackVisual: piece prefab '" + p.Prefab + "' not found");
                continue;
            }

            GameObject copy = VisualCopy(prefab, out int r);
            renderers += r;
            if (r == 0)
            {
                empty++;
                ModLog.Warn("BackpackVisual: piece '" + p.Prefab + "' has no mesh to show");
            }

            copy.transform.SetParent(_root, false);
            copy.transform.localPosition = new Vector3(p.X, p.Y, p.Z);
            copy.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
            int chest = Array.IndexOf(BackpackData.Chests, idx);
            if (chest >= 0)
            {
                BackpackChest.Make(copy, GetComponent<Character>(), chest);
                _chests++;
            }

            _pieces++;
        }

        BackpackStore.Store(GetComponent<Character>()); // T-008c: the chests' storage (once per troll, every client)
        Place();
        ModLog.Check("BackpackVisual: " + name + " openable chests", _chests, BackpackData.Chests.Length, 0, "");
        ModLog.Info("BackpackVisual: " + name + " backpack built: " + _pieces + " piece(s), " + renderers +
                    " renderer(s), " + missing + " missing, bone " +
                    (_spine != null ? Bone : "NOT FOUND (troll root used)"));
        ModLog.Check("BackpackVisual: " + name + " backpack pieces", _pieces, BackpackData.Pieces.Length, 0, "");
        ModLog.Check("BackpackVisual: " + name + " pieces without a mesh", empty, 0, 0, "");
    }

    private void LateUpdate()
    {
        if (ModLog.IsDue("BackpackVisual.status", StatusPause))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("BackpackVisual.status", StatusPause,
                    "BackpackVisual: " + name + " backpack root " + (_root != null ? "present" : "missing"));
            }
        }

        if (_root == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.LateUpdate:96", RuleLog.StatusSeconds))
            {
                ModLog.Every("BackpackVisual.LateUpdate:90", RuleLog.StatusSeconds,
                    $"BackpackVisual.LateUpdate: returns (tick {Environment.TickCount})");
            }

            return;
        }

        Place();
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"BackpackVisual.OnDestroy: entered (tick {Environment.TickCount})");
        }

        if (_root != null)
        {
            Destroy(_root.gameObject);
        }
    }

    /// Plugin.Update: adds the backpack to tamed trolls that have none and removes it from trolls that are no longer
    /// tamed. Expected outcome: returns how many backpacks were added this time.
    internal static int Tick()
    {
        int added = 0;
        if (Time.time >= _nextScan && ModSettings.On)
        {
            _nextScan = Time.time + ScanSeconds;
            added = Sync();
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.Tick:133", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.Tick:0", RuleLog.StatusSeconds,
                $"BackpackVisual.Tick: returns {added} (tick {Environment.TickCount})");
        }

        return added;
    }

    // Every tamed living troll gets a backpack, every other one loses it. Expected outcome: how many were added.
    private static int Sync()
    {
        int added = 0;
        Trolls.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && TrollTaming.IsTroll(c))
            {
                Trolls.Add(c);
            }
        }

        foreach (Character c in Trolls)
        {
            BackpackVisual v = c.GetComponent<BackpackVisual>();
            bool want = c.IsTamed() && !c.IsDead();
            if (want && v == null)
            {
                c.gameObject.AddComponent<BackpackVisual>();
                added++;
            }
            else if (!want && v != null)
            {
                ModLog.Verbose("BackpackVisual: " + TrollTaming.Tag(c) + " is not tamed (any more) - backpack removed");
                Destroy(v);
            }
            else
            {
                // nothing else to do for this case
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.Sync:170", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.Sync:170", RuleLog.StatusSeconds, $"BackpackVisual.Sync: returns {added}");
        }

        return added;
    }

    // A renderer-only copy of a piece: the WearNTear "new" look (or the whole prefab), no lower LODs. Nothing networked
    // is instantiated. D-057 (TEST-024: 50 pieces but only 35 renderers): the old code took the FIRST LODGroup of the
    // prefab (often the worn / broken look) as "LOD 0" and so dropped every renderer of the new look. Now only
    // renderers listed in LOD 1+ of any LODGroup are skipped, and a piece that still ends up empty falls back to the
    // whole prefab.
    internal static GameObject VisualCopy(GameObject prefab, out int renderers)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.VisualCopy", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.VisualCopy", RuleLog.StatusSeconds, $"BackpackVisual.VisualCopy(prefab={prefab})");
        }

        Transform src = prefab.transform;
        WearNTear wnt = prefab.GetComponent<WearNTear>();
        var go = new GameObject(prefab.name);
        renderers = 0;
        if (wnt != null && wnt.m_new != null)
        {
            renderers = CopyRenderers(wnt.m_new.transform, src, go.transform);
        }

        if (renderers == 0)
        {
            renderers = CopyRenderers(src, src, go.transform);
        }

        GameObject visualCopy = go;
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.VisualCopy:207", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.VisualCopy:165", RuleLog.StatusSeconds,
                $"BackpackVisual.VisualCopy: returns {visualCopy}");
        }

        return visualCopy;
    }

    /// Expected outcome: copies every mesh of `from` (MeshRenderer + SkinnedMeshRenderer, LOD 0 only) under `to`;
    /// returns how many.
    private static int CopyRenderers(Transform from, Transform src, Transform to)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.CopyRenderers", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.CopyRenderers", RuleLog.StatusSeconds,
                $"BackpackVisual.CopyRenderers(from={from}, src={src}, to={to})");
        }

        HashSet<Renderer> lowerLods = LowerLods(src);
        int n = 0;
        foreach (Renderer r in from.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = lowerLods.Contains(r) ? null : MeshOf(r);
            if (mesh != null)
            {
                CopyPart(r, mesh, src, to);
                n++;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.CopyRenderers:238", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.CopyRenderers:238", RuleLog.StatusSeconds,
                $"BackpackVisual.CopyRenderers: returns {n}");
        }

        return n;
    }

    // The renderers of the lower LOD levels (not copied).
    private static HashSet<Renderer> LowerLods(Transform src)
    {
        var lowerLods = new HashSet<Renderer>();
        foreach (LODGroup lod in src.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] lods = lod.GetLODs();
            for (int i = 1; i < lods.Length; i++)
            {
                foreach (Renderer r in lods[i].renderers)
                {
                    if (r != null)
                    {
                        lowerLods.Add(r);
                    }
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.LowerLods:265", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.LowerLods:265", RuleLog.StatusSeconds,
                $"BackpackVisual.LowerLods: returns {lowerLods} - inputs (src={src})");
        }

        return lowerLods;
    }

    // The mesh of a mesh or skinned mesh renderer; null when it has none.
    private static Mesh MeshOf(Renderer r)
    {
        Mesh mesh = null;
        if (r is MeshRenderer)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null)
            {
                mesh = mf.sharedMesh;
            }
        }
        else if (r is SkinnedMeshRenderer)
        {
            mesh = ((SkinnedMeshRenderer)r).sharedMesh;
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.MeshOf:290", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.MeshOf:290", RuleLog.StatusSeconds,
                $"BackpackVisual.MeshOf: returns {mesh} - inputs (r={r})");
        }

        return mesh;
    }

    // A static copy of the renderer under `to`, in the space of `src`.
    private static void CopyPart(Renderer r, Mesh mesh, Transform src, Transform to)
    {
        var part = new GameObject(r.name);
        part.transform.SetParent(to, false);
        part.transform.localPosition = src.InverseTransformPoint(r.transform.position);
        part.transform.localRotation = Quaternion.Inverse(src.rotation) * r.transform.rotation;
        Vector3 ls = r.transform.lossyScale;
        Vector3 ps = src.lossyScale;
        part.transform.localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackVisual.CopyPart:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("BackpackVisual.CopyPart:0", RuleLog.StatusSeconds,
                $"BackpackVisual.CopyPart: done - inputs (r={r}, mesh={mesh})");
        }
    }

    // Behind Spine2 in the troll's own frame (forward / up of the troll root); world scale = TrollBackpack Scale.
    private void Place()
    {
        Vector3 anchor = _spine != null ? _spine.position : transform.position + transform.up * 3f;
        Quaternion rot = transform.rotation;
        var offset = new Vector3(ModSettings.BackpackSide.Value, ModSettings.BackpackUp.Value,
            -ModSettings.BackpackBack.Value);
        _root.position = anchor + rot * offset;
        // local -Z of the data (the struts) points at the troll: the backpack's +Z = the troll's backward
        _root.rotation = rot * Quaternion.Euler(ModSettings.BackpackPitch.Value, HalfTurnDegrees + ModSettings.BackpackYaw.Value,
            ModSettings.BackpackRoll.Value);
        float parent = transform.lossyScale.x > 1e-4f ? transform.lossyScale.x : 1f;
        _root.localScale = Vector3.one * (ModSettings.BackpackScale.Value / parent);
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogPause;
            ModLog.Verbose("BackpackVisual: " + name + " backpack at " + _root.position.ToString("F2", CultureInfo.InvariantCulture) + ", " +
                           (anchor - transform.position).y.ToString("F2", CultureInfo.InvariantCulture) + " m above the troll's feet (spine), scale "
                           + ModSettings.BackpackScale.Value + " (parent " + parent.ToString("F3", CultureInfo.InvariantCulture) +
                           "), offset side / up / back " + offset.ToString("F2", CultureInfo.InvariantCulture));
        }
    }
}
