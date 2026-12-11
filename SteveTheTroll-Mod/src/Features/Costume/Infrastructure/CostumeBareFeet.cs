using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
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
    /// A body vertex belongs to the feet when at least this much of its weight is on foot / toe bones (ankle vertices
    /// blend with the shin).
    internal const float MinFootWeight = 0.3f;

    private MaterialPropertyBlock _block;
    private SkinnedMeshRenderer _body, _feet;
    private Mesh _builtFrom, _mesh;
    private bool _failed;
    private int _logged = -1;

    private VisEquipment _vis;

    private void LateUpdate()
    {
        if (ModLog.IsDue("CostumeBareFeet.status", 10d))
        {
            ModLog.Every("CostumeBareFeet.status", 10d, "CostumeBareFeet: " + name + " body hidden " +
                                                        (_body != null && _body.forceRenderingOff) +
                                                        ", feet built " + (_feet != null) + ", failed " + _failed);
        }

        if (_vis == null)
        {
            _vis = GetComponent<VisEquipment>();
        }

        _body = _vis != null ? _vis.m_bodyModel : null;
        // 2026-11-04 (user): the costume has no shoes of its own - whenever the costume hides the body, the player's
        // own legs and feet show below the trousers (with or without the slippers)
        bool show = _body != null && _body.forceRenderingOff;
        if (show && !_failed && (_feet == null || _builtFrom != _body.sharedMesh))
        {
            Build();
        }

        if (_feet == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.LateUpdate:51", 2d))
                {
                    ModLog.Every("CostumeBareFeet.LateUpdate:51", 2d,
                        $"CostumeBareFeet.LateUpdate: returns (line 51) (tick {Environment.TickCount})");
                }

                return;
            }
        }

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

        if (!show)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.LateUpdate:69", 2d))
                {
                    ModLog.Every("CostumeBareFeet.LateUpdate:69", 2d,
                        $"CostumeBareFeet.LateUpdate: returns (line 69) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        Material[] mats = _body.sharedMaterials; // the game may swap the body material (skin colour instance)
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

    private void Build()
    {
        Mesh src = _body.sharedMesh;
        _builtFrom = src;
        if (src == null || !src.isReadable)
        {
            _failed = true;
            ModLog.Warn("CostumeBareFeet: " + name + " body mesh " +
                        (src == null ? "missing" : "'" + src.name + "' not readable") + " - no feet under the costume");
            {
                if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.Build:110", 2d))
                {
                    ModLog.Every("CostumeBareFeet.Build:110", 2d,
                        $"CostumeBareFeet.Build: returns (line 110) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        Transform[] bones = _body.bones;
        bool[] foot = new bool[bones.Length];
        int footBones = 0;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] != null && IsLowerLegBone(bones[i].name))
            {
                foot[i] = true;
                footBones++;
            }
        }

        BoneWeight[] weights = src.boneWeights;
        bool[] keep = new bool[weights.Length];
        int kept = 0;
        for (int v = 0; v < weights.Length; v++)
        {
            keep[v] = FootWeight(weights[v], foot) >= MinFootWeight;
            if (keep[v])
            {
                kept++;
            }
        }

        if (footBones == 0 || kept == 0)
        {
            _failed = true;
            ModLog.Warn("CostumeBareFeet: " + name + " no foot bones / vertices in '" + src.name + "' (" + footBones +
                        " bone(s), " + kept + " vertex(es)) - no feet under the costume");
            {
                if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.Build:142", 2d))
                {
                    ModLog.Every("CostumeBareFeet.Build:142", 2d,
                        $"CostumeBareFeet.Build: returns (line 142) (tick {Environment.TickCount})");
                }

                return;
            }
        }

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
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                if (keep[t[i]] && keep[t[i + 1]] && keep[t[i + 2]])
                {
                    outT.Add(t[i]);
                    outT.Add(t[i + 1]);
                    outT.Add(t[i + 2]);
                }
            }

            _mesh.SetTriangles(outT, s);
            tris += outT.Count / 3;
        }

        _mesh.RecalculateBounds();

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
        ModLog.Verbose("CostumeBareFeet: " + name + " feet from '" + src.name + "': " + footBones +
                       " foot / toe bone(s), " + kept + " of " + weights.Length + " vertices, " + tris +
                       " triangle(s)");
        ModLog.CheckRange("CostumeBareFeet: " + name + " feet triangles", tris, 20, 20000, "");
    }

    /// The player's foot and toe bones (LeftFoot, LeftToeBase, RightFoot, RightToeBase, ...).
    internal static bool IsFootBone(string bone)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.IsFootBone", 2d))
        {
            ModLog.Every("CostumeBareFeet.IsFootBone", 2d, $"CostumeBareFeet.IsFootBone(bone={bone})");
        }

        return !string.IsNullOrEmpty(bone) && (bone.IndexOf("Foot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                               bone.IndexOf("Toe", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    /// The bones of the visible part under the trousers: the feet (IsFootBone) and the shins (LeftLeg / RightLeg, not
    /// the upper legs). The trousers enclose the whole body, so shin parts inside them are never seen.
    internal static bool IsLowerLegBone(string bone)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.IsLowerLegBone", 2d))
        {
            ModLog.Every("CostumeBareFeet.IsLowerLegBone", 2d, $"CostumeBareFeet.IsLowerLegBone(bone={bone})");
        }

        return IsFootBone(bone) || (!string.IsNullOrEmpty(bone) &&
                                    bone.EndsWith("Leg", StringComparison.OrdinalIgnoreCase) &&
                                    bone.IndexOf("Up", StringComparison.OrdinalIgnoreCase) < 0);
    }

    private static float FootWeight(BoneWeight w, bool[] foot)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.FootWeight", 2d))
        {
            ModLog.Every("CostumeBareFeet.FootWeight", 2d, $"CostumeBareFeet.FootWeight(w={w}, foot={foot})");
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

        {
            float footWeight = s;
            if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.FootWeight:244", 2d))
            {
                ModLog.Every("CostumeBareFeet.FootWeight:244", 2d,
                    $"CostumeBareFeet.FootWeight: returns {footWeight} (line 244)");
            }

            return footWeight;
        }
    }

    private static bool In(int i, bool[] foot)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.In", 2d))
        {
            ModLog.Every("CostumeBareFeet.In", 2d, $"CostumeBareFeet.In(i={i}, foot={foot})");
        }

        {
            bool result = i >= 0 && i < foot.Length && foot[i];
            if (RuleLog.IsOn() && ModLog.IsDue("CostumeBareFeet.In:250", 2d))
            {
                ModLog.Every("CostumeBareFeet.In:250", 2d, $"CostumeBareFeet.In: returns {result} (line 250)");
            }

            return result;
        }
    }
}
