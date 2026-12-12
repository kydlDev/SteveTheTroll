using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Integrations.Unity;
using UnityEngine;
using UnityEngine.Rendering;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     2026-12-12 (user): the rage aura is an outline like the one FocusFollowedPlayer draws around the followed
///     player, not a tint of the troll's skin. Same technique: one shader (StTRageOutline, from the mod's asset bundle)
///     and three clones of every body renderer - "clear" wipes the stencil around the troll, "mask" marks the troll's
///     own pixels, "hull" draws the red ring of constant pixel width where the mask is not set. The clones follow the
///     troll because they use its bones.
/// </summary>
internal sealed class RageOutline : MonoBehaviour
{
    private const string Prefix = "StT_RageOutline";

    private static readonly int ColorId = Shader.PropertyToID("_Color"),
        WidthId = Shader.PropertyToID("_Width"),
        ZTestId = Shader.PropertyToID("_ZTest"),
        CullId = Shader.PropertyToID("_Cull"),
        StencilCompId = Shader.PropertyToID("_StencilComp"),
        StencilOpId = Shader.PropertyToID("_StencilOp"),
        ColorMaskId = Shader.PropertyToID("_ColorMask");

    private static Material _clearMat, _maskMat, _hullMat;
    private static bool _failed;
    private readonly List<Renderer[]> _clones = new();

    private readonly List<Renderer> _sources = new();

    /// How many body renderers carry the outline.
    internal int Count => _sources.Count;

    private void Awake()
    {
        if (!EnsureMaterials())
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("RageOutline.Awake:43", 2d,
                        $"RageOutline.Awake: returns (line 43) - {gameObject.name} gets no outline, materials " +
                        $"missing (failed={_failed})");
                }

                return;
            }
        }

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            bool body = (r is SkinnedMeshRenderer || r is MeshRenderer) &&
                        r.shadowCastingMode != ShadowCastingMode.ShadowsOnly &&
                        !r.name.StartsWith(Prefix, StringComparison.Ordinal);
            if (!body)
            {
                continue;
            }

            Renderer[] three =
            {
                Clone(r, _clearMat, Prefix + "Clear"), Clone(r, _maskMat, Prefix + "Mask"),
                Clone(r, _hullMat, Prefix + "Hull")
            };
            if (three[0] != null && three[1] != null && three[2] != null)
            {
                _sources.Add(r);
                _clones.Add(three);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RageOutline.Awake: {gameObject.name} has {_sources.Count} outlined renderer(s)");
        }
    }

    /// A clone shows only when its source does (a hidden club or a switched-off part gets no outline).
    private void LateUpdate()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RageOutline.LateUpdate", 2d,
                $"RageOutline.LateUpdate: {_sources.Count} outlined renderer(s) of {gameObject.name}");
        }

        for (int i = 0; i < _sources.Count; i++)
        {
            bool on = _sources[i] != null && _sources[i].enabled;
            foreach (Renderer clone in _clones[i])
            {
                if (clone != null)
                {
                    clone.enabled = on;
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RageOutline.OnDestroy: {_clones.Count} clone set(s) of {gameObject.name}");
        }

        foreach (Renderer[] three in _clones)
        {
            foreach (Renderer clone in three)
            {
                if (clone != null)
                {
                    Destroy(clone.gameObject);
                }
            }
        }
    }

    /// The three materials, made once from the shader in the bundle. False (warned once) when the shader is missing.
    private static bool EnsureMaterials()
    {
        if (_hullMat != null)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("RageOutline.EnsureMaterials:111", 2d,
                        $"RageOutline.EnsureMaterials: returns true (line 111) - materials exist (hull={_hullMat})");
                }

                return true;
            }
        }

        if (_failed)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("RageOutline.EnsureMaterials:116", 2d,
                        $"RageOutline.EnsureMaterials: returns false (line 116) - shader missing before " +
                        $"(failed={_failed})");
                }

                return false;
            }
        }

        Shader shader = BundleAssets.Load<Shader>(BundleAssets.RageOutlineShader);
        if (shader == null)
        {
            _failed = true;
            ModLog.Warn($"RageOutline: shader {BundleAssets.RageOutlineShader} is not in the bundle, no outline");
            return false;
        }

        _clearMat = new Material(shader) { name = Prefix + "ClearMat", renderQueue = 3099 };
        _clearMat.SetFloat(CullId, (float)CullMode.Off);
        _clearMat.SetFloat(StencilCompId, (float)CompareFunction.Always);
        _clearMat.SetFloat(StencilOpId, (float)StencilOp.Zero);
        _clearMat.SetFloat(ColorMaskId, 0f);

        _maskMat = new Material(shader) { name = Prefix + "MaskMat", renderQueue = 3100 };
        _maskMat.SetFloat(CullId, (float)CullMode.Back);
        _maskMat.SetFloat(StencilCompId, (float)CompareFunction.Always);
        _maskMat.SetFloat(StencilOpId, (float)StencilOp.Replace);
        _maskMat.SetFloat(ColorMaskId, 0f);
        _maskMat.SetFloat(WidthId, 0f);

        _hullMat = new Material(shader) { name = Prefix + "HullMat", renderQueue = 3101 };
        _hullMat.SetFloat(CullId, (float)CullMode.Front);
        _hullMat.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);
        _hullMat.SetFloat(StencilOpId, (float)StencilOp.Keep);
        _hullMat.SetFloat(ColorMaskId, 15f);
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("RageOutline.EnsureMaterials:145", 2d,
                    $"RageOutline.EnsureMaterials: returns true (line 145) - materials made (hull={_hullMat})");
            }

            return true;
        }
    }

    /// Colour, width (screen pixels) and depth test of every outline, once per frame from the troll's rage.
    internal static void Apply(Color color, float width, bool throughWalls)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RageOutline.Apply", 2d,
                $"RageOutline.Apply(color={color}, width={width}, throughWalls={throughWalls})");
        }

        if (_hullMat == null)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("RageOutline.Apply:154", 2d,
                        $"RageOutline.Apply: returns (line 154) - inputs (color={color}, width={width}, " +
                        $"throughWalls={throughWalls})");
                }

                return;
            }
        }

        float z = throughWalls ? (float)CompareFunction.Always : (float)CompareFunction.LessEqual;
        _hullMat.SetColor(ColorId, color);
        _hullMat.SetFloat(WidthId, width);
        _clearMat.SetFloat(WidthId, width + 2f);
        _hullMat.SetFloat(ZTestId, z);
        _maskMat.SetFloat(ZTestId, z);
        _clearMat.SetFloat(ZTestId, z);
    }

    /// A renderer with the same mesh (and bones) as the source, drawn with the given material only.
    private static Renderer Clone(Renderer src, Material mat, string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RageOutline.Clone", 2d, $"RageOutline.Clone(src={src}, mat={mat}, name={name})");
        }

        GameObject go = new(name);
        go.transform.SetParent(src.transform, false);
        go.layer = src.gameObject.layer;
        Renderer clone;
        int subMeshes;
        if (src is SkinnedMeshRenderer smr)
        {
            if (smr.sharedMesh == null)
            {
                Destroy(go);
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("RageOutline.Clone:180", 2d,
                            $"RageOutline.Clone: returns null (line 180) - inputs (src={src}, mat={mat}, name={name})");
                    }

                    return null;
                }
            }

            SkinnedMeshRenderer c = go.AddComponent<SkinnedMeshRenderer>();
            c.sharedMesh = smr.sharedMesh;
            c.bones = smr.bones;
            c.rootBone = smr.rootBone;
            c.updateWhenOffscreen = smr.updateWhenOffscreen;
            c.localBounds = smr.localBounds;
            clone = c;
            subMeshes = smr.sharedMesh.subMeshCount;
        }
        else
        {
            MeshFilter filter = src.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                Destroy(go);
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("RageOutline.Clone:198", 2d,
                            $"RageOutline.Clone: returns null (line 198) - inputs (src={src}, mat={mat}, name={name})");
                    }

                    return null;
                }
            }

            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            clone = go.AddComponent<MeshRenderer>();
            subMeshes = filter.sharedMesh.subMeshCount;
        }

        Dress(clone, src, mat, subMeshes);
        {
            Renderer cloneResult = clone;
            if (RuleLog.IsOn())
            {
                ModLog.Every("RageOutline.Clone:219", 2d, $"RageOutline.Clone: returns {cloneResult} (line 219)");
            }

            return cloneResult;
        }
    }

    /// The outline material on every sub mesh of the clone; no shadows, probes or motion vectors; on when the source
    /// is.
    private static void Dress(Renderer clone, Renderer src, Material mat, int subMeshes)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RageOutline.Dress", 2d,
                $"RageOutline.Dress(clone={clone}, src={src}, subMeshes={subMeshes})");
        }

        var mats = new Material[subMeshes];
        for (int i = 0; i < subMeshes; i++)
        {
            mats[i] = mat;
        }

        clone.sharedMaterials = mats;
        clone.shadowCastingMode = ShadowCastingMode.Off;
        clone.receiveShadows = false;
        clone.lightProbeUsage = LightProbeUsage.Off;
        clone.reflectionProbeUsage = ReflectionProbeUsage.Off;
        clone.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        clone.enabled = src.enabled;
    }
}
