// CostumeBareFeet.cs - D-089 / 2026-11-04 (user: the costume has no shoes of its own, just show the player's ...

using System;
using System.Collections.Generic;
using KydlCore.Common;
using UnityEngine;

namespace SteveTheTroll.Features.Costume.Infrastructure;

/// <summary>
///     D-089 / 2026-11-04 (user: the costume has no shoes of its own, just show the player's legs): the whole costume
///     hides the player's body (D-079), so this draws ONLY the player's own shins and feet (the body triangles skinned
///     to the lower-leg, foot and toe bones) while the body is hidden, with or without the slippers: same bones, same
///     materials and skin colour as the body. Sits on the character next to VisEquipment (added by CostumeBodyPatch).
/// </summary>
internal sealed class CostumeBareFeet : MonoBehaviour
{
    private const int MostTriangles = 20000;

    private const int TriangleCorners = 3;
    private const int ThirdCorner = 2;
    private const int FewestTriangles = 20;
    private const double StatusPause = 10d;

    /// A body vertex belongs to the feet when at least this much of its weight is on foot / toe bones (ankle vertices
    /// blend with the shin).
    internal const float MinFootWeight = 0.3f;

    private MaterialPropertyBlock _block;
    private SkinnedMeshRenderer _body;
    private Mesh _builtFrom;
    private bool _failed;
    private SkinnedMeshRenderer _feet;
    private int _logged = -1;
    private Mesh _mesh;

    private VisEquipment _vis;

    private void LateUpdate()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.status", StatusPause))
        {
            ModLog.Every("CostumeBareFeet.status", StatusPause, "CostumeBareFeet: " + name + " body hidden " +
                                                                (_body != null && _body.forceRenderingOff) +
                                                                ", feet built " + (_feet != null) + ", failed " +
                                                                _failed);
        }

        if (_vis == null)
        {
            _vis = GetComponent<VisEquipment>();
        }

        _body = _vis != null ? _vis.m_bodyModel : null;
        // 2026-11-04 (user): the costume has no shoes of its own - whenever the costume hides the body, the player's
        // own legs and feet show below the trousers (with or without the slippers)
        bool show = _body != null && _body.forceRenderingOff;
        BuildWhenNeeded(show);

        if (_feet != null)
        {
            Apply(show);
        }

        if (RuleLog.Due("CostumeBareFeet.LateUpdate:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.LateUpdate:0", RuleLog.StatusSeconds,
                $"CostumeBareFeet.LateUpdate: show {show}, feet {_feet != null} (tick {Environment.TickCount})");
        }
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"CostumeBareFeet.OnDestroy: entered (tick {Environment.TickCount})");
        }

        if (_feet != null)
        {
            Destroy(_feet.gameObject);
        }

        if (_mesh != null)
        {
            Destroy(_mesh);
        }
    }

    // Shows or hides the own feet and, while shown, gives them the body's material (the game may swap it: skin colour
    // instance) and property block.
    private void BuildWhenNeeded(bool show)
    {
        bool old = show && (_feet == null || _builtFrom != _body.sharedMesh);
        if (old && !_failed)
        {
            Build();
        }

        if (RuleLog.Due("CostumeBareFeet.BuildWhenNeeded", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.BuildWhenNeeded", RuleLog.StatusSeconds,
                $"CostumeBareFeet.BuildWhenNeeded: old={old}, failed={_failed}");
        }
    }

    private void Apply(bool show)
    {
        if (_feet.enabled != show)
        {
            _feet.enabled = show;
        }

        int state = show ? 1 : 0;
        if (_logged != state)
        {
            _logged = state;
            ModLog.Verbose("CostumeBareFeet: " + name + " own feet " +
                           (show ? "shown (costume hides the body)" : "hidden"));
        }

        if (show)
        {
            CopyLook();
        }

        if (RuleLog.Due("CostumeBareFeet.Apply:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.Apply:0", RuleLog.StatusSeconds,
                $"CostumeBareFeet.Apply: done - inputs (show={show})");
        }
    }

    /// The feet look like the body: its materials and the colours of its property block.
    private void CopyLook()
    {
        Material[] mats = _body.sharedMaterials;
        if (_feet.sharedMaterials.Length != mats.Length || (mats.Length > 0 && _feet.sharedMaterials[0] != mats[0]))
        {
            _feet.sharedMaterials = mats;
        }

        if (_block == null)
        {
            _block = new MaterialPropertyBlock();
        }

        _body.GetPropertyBlock(_block);
        _feet.SetPropertyBlock(_block);

        if (RuleLog.Due("CostumeBareFeet.CopyLook", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.CopyLook", RuleLog.StatusSeconds,
                $"CostumeBareFeet.CopyLook: {mats.Length} material(s)");
        }
    }

    private void Build()
    {
        Mesh src = _body.sharedMesh;
        _builtFrom = src;
        if (src == null || !src.isReadable)
        {
            _failed = true;
            ModLog.Warn("CostumeBareFeet: " + name + " body mesh " +
                        (src == null ? "missing" : "'" + src.name + "' not readable") + " - no feet under the costume");
        }
        else
        {
            BuildFeet(src);
        }

        if (RuleLog.Due("CostumeBareFeet.Build:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.Build:0", RuleLog.StatusSeconds,
                $"CostumeBareFeet.Build: done - src {src}, failed {_failed} (tick {Environment.TickCount})");
        }
    }

    // The feet mesh: the vertices that hang on the lower leg / foot bones, and a skinned renderer for it.
    private void BuildFeet(Mesh src)
    {
        Transform[] bones = _body.bones;
        int footBones;
        bool[] foot = FootFlags(bones, out footBones);
        BoneWeight[] weights = src.boneWeights;
        int kept;
        bool[] keep = KeepFlags(weights, foot, out kept);
        if (footBones == 0 || kept == 0)
        {
            _failed = true;
            ModLog.Warn("CostumeBareFeet: " + name + " no foot bones / vertices in '" + src.name + "' (" + footBones +
                        " bone(s), " + kept + " vertex(es)) - no feet under the costume");
        }
        else
        {
            int tris = BuildMesh(src, weights, keep);
            PlaceFeet(bones);
            ModLog.Verbose("CostumeBareFeet: " + name + " feet from '" + src.name + "': " + footBones +
                           " foot / toe bone(s), " + kept + " of " + weights.Length + " vertices, " + tris +
                           " triangle(s)");
            ModLog.CheckRange("CostumeBareFeet: " + name + " feet triangles", tris, FewestTriangles, MostTriangles, "");
        }

        if (RuleLog.Due("CostumeBareFeet.BuildFeet:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.BuildFeet:0", RuleLog.StatusSeconds,
                $"CostumeBareFeet.BuildFeet: done - {footBones} foot bone(s), {kept} kept - inputs (src={src})");
        }
    }

    // Which bones are lower leg / foot bones; `count` says how many.
    private static bool[] FootFlags(Transform[] bones, out int count)
    {
        bool[] foot = new bool[bones.Length];
        count = 0;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] != null && IsLowerLegBone(bones[i].name))
            {
                foot[i] = true;
                count++;
            }
        }

        if (RuleLog.Due("CostumeBareFeet.FootFlags:193", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.FootFlags:193", RuleLog.StatusSeconds,
                $"CostumeBareFeet.FootFlags: returns {foot.Length} flag(s) - {count} foot bone(s)");
        }

        return foot;
    }

    // Which vertices hang mostly on the foot bones; `kept` says how many.
    private static bool[] KeepFlags(BoneWeight[] weights, bool[] foot, out int kept)
    {
        bool[] keep = new bool[weights.Length];
        kept = 0;
        for (int v = 0; v < weights.Length; v++)
        {
            keep[v] = FootWeight(weights[v], foot) >= MinFootWeight;
            if (keep[v])
            {
                kept++;
            }
        }

        if (RuleLog.Due("CostumeBareFeet.KeepFlags:215", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.KeepFlags:215", RuleLog.StatusSeconds,
                $"CostumeBareFeet.KeepFlags: returns {keep.Length} flag(s) - {kept} kept");
        }

        return keep;
    }

    // Copies the body mesh and keeps only the triangles whose three vertices are kept. Returns the triangle count.
    private int BuildMesh(Mesh src, BoneWeight[] weights, bool[] keep)
    {
        if (_mesh != null)
        {
            Destroy(_mesh);
        }

        _mesh = new Mesh { name = src.name + "_SteveTheTrollFeet", indexFormat = src.indexFormat };
        _mesh.vertices = src.vertices;
        _mesh.normals = src.normals;
        _mesh.tangents = src.tangents;
        _mesh.uv = src.uv;
        _mesh.boneWeights = weights;
        _mesh.bindposes = src.bindposes;
        _mesh.subMeshCount = src.subMeshCount;
        int tris = 0;
        for (int s = 0; s < src.subMeshCount; s++)
        {
            int[] t = src.GetTriangles(s);
            var outT = new List<int>(t.Length / 8);
            for (int i = 0; i + ThirdCorner < t.Length; i += TriangleCorners)
            {
                if (keep[t[i]] && keep[t[i + 1]] && keep[t[i + ThirdCorner]])
                {
                    outT.Add(t[i]);
                    outT.Add(t[i + 1]);
                    outT.Add(t[i + ThirdCorner]);
                }
            }

            _mesh.SetTriangles(outT, s);
            tris += outT.Count / TriangleCorners;
        }

        _mesh.RecalculateBounds();
        if (RuleLog.Due("CostumeBareFeet.BuildMesh:259", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.BuildMesh:259", RuleLog.StatusSeconds,
                $"CostumeBareFeet.BuildMesh: returns {tris} - inputs (src={src})");
        }

        return tris;
    }

    // The feet renderer sits on the body renderer's transform, with its bones and materials.
    private void PlaceFeet(Transform[] bones)
    {
        if (_feet == null)
        {
            var go = new GameObject("SteveTheTroll_BareFeet");
            go.transform.SetParent(_body.transform.parent, false);
            _feet = go.AddComponent<SkinnedMeshRenderer>();
        }

        Transform tr = _feet.transform;
        tr.localPosition = _body.transform.localPosition;
        tr.localRotation = _body.transform.localRotation;
        tr.localScale = _body.transform.localScale;
        _feet.gameObject.layer = _body.gameObject.layer;
        _feet.sharedMesh = _mesh;
        _feet.bones = bones;
        _feet.rootBone = _body.rootBone;
        _feet.sharedMaterials = _body.sharedMaterials;
        _feet.updateWhenOffscreen = true;
        _feet.shadowCastingMode = _body.shadowCastingMode;
        _feet.enabled = false;
        if (RuleLog.Due("CostumeBareFeet.PlaceFeet:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.PlaceFeet:0", RuleLog.StatusSeconds,
                $"CostumeBareFeet.PlaceFeet: done - {bones.Length} bone(s)");
        }
    }

    /// The player's foot and toe bones (LeftFoot, LeftToeBase, RightFoot, RightToeBase, ...).
    internal static bool IsFootBone(string bone)
    {
        if (RuleLog.Due("CostumeBareFeet.IsFootBone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.IsFootBone", RuleLog.StatusSeconds,
                $"CostumeBareFeet.IsFootBone(bone={bone})");
        }

        return !string.IsNullOrEmpty(bone) && (bone.IndexOf("Foot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               bone.IndexOf("Toe", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    /// The bones of the visible part under the trousers: the feet (IsFootBone) and the shins (LeftLeg / RightLeg, not
    /// the upper legs). The trousers enclose the whole body, so shin parts inside them are never seen.
    internal static bool IsLowerLegBone(string bone)
    {
        if (RuleLog.Due("CostumeBareFeet.IsLowerLegBone", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.IsLowerLegBone", RuleLog.StatusSeconds,
                $"CostumeBareFeet.IsLowerLegBone(bone={bone})");
        }

        return IsFootBone(bone) || (!string.IsNullOrEmpty(bone) &&
                                    bone.EndsWith("Leg", StringComparison.OrdinalIgnoreCase) &&
                                    bone.IndexOf("Up", StringComparison.OrdinalIgnoreCase) < 0);
    }

    private static float FootWeight(BoneWeight w, bool[] foot)
    {
        if (RuleLog.Due("CostumeBareFeet.FootWeight", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.FootWeight", RuleLog.StatusSeconds,
                $"CostumeBareFeet.FootWeight(w={w}, foot={foot})");
        }

        float s = 0f;
        if (In(w.boneIndex0, foot))
        {
            s += w.weight0;
        }

        if (In(w.boneIndex1, foot))
        {
            s += w.weight1;
        }

        if (In(w.boneIndex2, foot))
        {
            s += w.weight2;
        }

        if (In(w.boneIndex3, foot))
        {
            s += w.weight3;
        }

        float footWeight = s;
        if (RuleLog.Due("CostumeBareFeet.FootWeight:352", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.FootWeight:352", RuleLog.StatusSeconds,
                $"CostumeBareFeet.FootWeight: returns {footWeight}");
        }

        return footWeight;
    }

    private static bool In(int i, bool[] foot)
    {
        if (RuleLog.Due("CostumeBareFeet.In", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.In", RuleLog.StatusSeconds, $"CostumeBareFeet.In(i={i}, foot={foot})");
        }

        bool result = i >= 0 && i < foot.Length && foot[i];
        if (RuleLog.Due("CostumeBareFeet.In:370", RuleLog.StatusSeconds))
        {
            RuleLog.Every("CostumeBareFeet.In:370", RuleLog.StatusSeconds, $"CostumeBareFeet.In: returns {result}");
        }

        return result;
    }
}
