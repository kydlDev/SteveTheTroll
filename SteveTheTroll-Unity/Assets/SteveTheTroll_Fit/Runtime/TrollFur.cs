// TrollFur.cs - D-020 shell fur, shared by the Unity fit scene and the mod (compiled into both). Adds ...

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SteveTheTroll.Fit;

/// <summary>
///     D-020 shell fur, shared by the Unity fit scene and the mod (compiled into both). Adds `shells` copies of the
///     troll's body renderer (same mesh, same bones) with the SteveTheTroll/ShellFur material, shell i at _Shell = i /
///     shells. The base body keeps the game's own material. Shells cast no shadows (cost). Values are pushed live with
///     Apply (Tunables in game, rig fields in Unity).
/// </summary>
internal static class TrollFur
{
    internal const string ShellPrefix = "FurShell_";

    /// Expected outcome: `shells` shell renderers exist next to the body (returns how many were made).
    internal static List<SkinnedMeshRenderer> AddShells(SkinnedMeshRenderer body, Material template, int shells)
    {
        var list = new List<SkinnedMeshRenderer>();
        if (body == null || template == null || shells <= 0)
        {
            TrollFitMath.Warn($"TrollFur: AddShells - body {body != null}, fur material {template != null}, {shells} " +
                $"shells");
            return list;
        }

        Texture albedo = body.sharedMaterial != null && body.sharedMaterial.HasProperty("_MainTex")
            ? body.sharedMaterial.GetTexture("_MainTex")
            : null;
        for (int i = 1; i <= shells; i++)
        {
            list.Add(AddShell(body, template, albedo, i, i / (float)shells));
        }

        TrollFitMath.Log("TrollFur: " + list.Count + " shell(s) on " + body.name + " (" + body.sharedMesh.vertexCount +
                         " verts each), albedo " + (albedo != null ? albedo.name : "none"));
        return list;
    }

    /// One shell: a copy of the body, drawn with the fur material at that height (0 - 1).
    private static SkinnedMeshRenderer AddShell(SkinnedMeshRenderer body, Material template, Texture albedo, int i,
        float height)
    {
        var go = new GameObject(ShellPrefix + i);
        go.layer = body.gameObject.layer;
        go.transform.SetParent(body.transform.parent, false);
        go.transform.localPosition = body.transform.localPosition;
        go.transform.localRotation = body.transform.localRotation;
        go.transform.localScale = body.transform.localScale;
        SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = body.sharedMesh;
        smr.bones = body.bones;
        smr.rootBone = body.rootBone;
        smr.localBounds = body.localBounds;
        smr.updateWhenOffscreen = body.updateWhenOffscreen;
        smr.shadowCastingMode = ShadowCastingMode.Off;
        var m = new Material(template) { name = "TrollFur_" + i };
        if (albedo != null)
        {
            m.SetTexture("_MainTex", albedo);
        }

        m.SetFloat("_Shell", height);
        smr.sharedMaterial = m;
        return smr;
    }

    /// D-027 smooth plush (user's choice "D"): a ShellFur material at _Shell 0 (no strands, no root darkening) with the
    /// body's own albedo and a light tint. Expected outcome: a new material (caller assigns it and keeps the original
    /// to give back).
    internal static Material MakePlush(SkinnedMeshRenderer body, Material template, Color tint, float smoothness)
    {
        if (body == null || template == null)
        {
            TrollFitMath.Warn("TrollFur: MakePlush without " + (body == null ? "body" : "material"));
            return null;
        }

        Texture albedo = body.sharedMaterial != null && body.sharedMaterial.HasProperty("_MainTex")
            ? body.sharedMaterial.GetTexture("_MainTex")
            : null;
        var m = new Material(template) { name = "TrollPlush" };
        if (albedo != null)
        {
            m.SetTexture("_MainTex", albedo);
        }

        m.SetFloat("_Shell", 0f);
        m.SetFloat("_Occlusion", 0f);
        SetPlush(m, tint, smoothness);
        TrollFitMath.Log("TrollFur: plush material for " + body.name + ", albedo " +
                         (albedo != null ? albedo.name : "none"));
        return m;
    }

    /// Live plush colour. Expected outcome: returns whether the material took the values.
    internal static bool SetPlush(Material m, Color tint, float smoothness)
    {
        if (m == null)
        {
            return false;
        }

        m.SetColor("_Color", tint);
        m.SetFloat("_Glossiness", smoothness);
        return m.GetColor("_Color") == tint;
    }

    /// Pushes the look into every shell. Expected outcome: returns how many shell materials were updated.
    internal static int Apply(List<SkinnedMeshRenderer> shells, float lengthM, float density, float thickness,
        float gravityM, Color tint, Color tip)
    {
        int n = 0;
        foreach (SkinnedMeshRenderer s in shells)
        {
            if (s == null || s.sharedMaterial == null)
            {
                continue;
            }

            Material m = s.sharedMaterial;
            m.SetFloat("_FurLength", lengthM);
            m.SetFloat("_Density", density);
            m.SetFloat("_Thickness", thickness);
            m.SetFloat("_Gravity", gravityM);
            m.SetColor("_Color", tint);
            m.SetColor("_TipColor", tip);
            n++;
        }

        TrollFitMath.Log("TrollFur: Apply length " + lengthM.ToString("F4") + " m, density " + density.ToString("F0") +
                         ", thickness " + thickness.ToString("F2") + ", droop " + gravityM.ToString("F4") + " m on " +
                         n + " shell(s)");
        return n;
    }
}
