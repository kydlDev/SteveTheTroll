// SlipperFit.cs - The player's foot the slipper goes on: its bones, the player's forward and which foot ...

using System;
using System.Collections.Generic;
using JetBrains.Annotations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Fit;

/// <summary>The player's foot the slipper goes on: its bones, the player's forward and which foot it is.</summary>
internal readonly record struct FootRig
{
    internal FootRig(Transform foot, Transform toe, Vector3 playerForward, bool left)
    {
        Foot = foot;
        Toe = toe;
        PlayerForward = playerForward;
        Left = left;
    }

    internal Transform Foot { get; }
    internal Transform Toe { get; }
    internal Vector3 PlayerForward { get; }
    internal bool Left { get; }
}

/// <summary>Where the slipper sits in the foot's frame: offsets (m), yaw (degrees), scale and width factor.</summary>
internal readonly record struct SlipperPose
{
    internal SlipperPose(float forward, float side, float up, float yawDeg, float scale, float width)
    {
        Forward = forward;
        Side = side;
        Up = up;
        YawDeg = yawDeg;
        Scale = scale;
        Width = width;
    }

    internal float Forward { get; }
    internal float Side { get; }
    internal float Up { get; }
    internal float YawDeg { get; }
    internal float Scale { get; }
    internal float Width { get; }
}

/// <summary>
///     D-025: the plush slipper on one foot, built at runtime and skinned to the PLAYER's own bones (shared by the
///     Unity fit scene and the mod). Parts (upper / rim / sole) come from the prefab "SlipperParts" (MeshFilter +
///     MeshRenderer each). Weights: with a SkinTransfer (TEST-007) every vertex copies the blended weights of the
///     player's nearest foot / toe / shin skin vertices, so the slipper bends exactly like the foot inside it; without
///     one (Unity fit scene) the toe bone gets a weight by how far the vertex lies in front of the toe joint (smooth
///     over BlendWidth), the rest the foot bone. Bindposes are taken once, with the slipper placed in the foot frame.
///     Mesh axes (FBX from Blender, see slipper_export.py): up = +Y, origin on the ground under the middle, TOE = -Z
///     (checked in Unity).
/// </summary>
internal static class SlipperFit
{
    private const int Fourth = 3;
    private const int Third = 2;
    private const int BonesPerPoint = 4;
    private const float MostlyToe = 0.5f;

    internal const float BlendWidth = FitGeometry.ToeBlendWidth; // m, foot -> toe weight blend around the toe joint
    internal const string RootName = "SteveTheTroll_Slipper";

    // D-147: the child of the prefab that says where and which way the mini troll stands
    internal const string SocketName = "TrollSocket";

    internal static readonly Quaternion MeshToFoot = Quaternion.Euler(0f, 180f, 0f); // mesh toe -Z -> foot forward +Z

    /// Builds the slipper next to `parent` with foot + toe weights (the Unity fit scene). See the full overload.
    internal static List<Part> Build([NotNull] GameObject partsPrefab, [NotNull] Transform parent, FootRig rig,
        SlipperPose pose, out Transform root)
    {
        Transform foot = rig.Foot, toe = rig.Toe;
        if (partsPrefab == null)
        {
            throw new ArgumentNullException(nameof(partsPrefab));
        }

        if (parent == null)
        {
            throw new ArgumentNullException(nameof(parent));
        }

        if (foot == null)
        {
            throw new ArgumentNullException(nameof(rig), "SlipperFit.Build: the rig has no foot");
        }

        if (toe == null)
        {
            throw new ArgumentNullException(nameof(rig), "SlipperFit.Build: the rig has no toe");
        }

        return Build(partsPrefab, parent, rig, pose, null, out root);
    }

    /// Builds the slipper next to `parent` (the player root in game); width scales it across the foot only. skin
    /// (refreshed by the caller in the current pose) gives the weights; null or empty = foot + toe weights. Expected
    /// outcome: one skinned part per prefab child, all bound.
    internal static List<Part> Build(GameObject partsPrefab, Transform parent, FootRig rig, SlipperPose pose,
        SkinTransfer skin, out Transform root)
    {
        root = null;
        if (partsPrefab == null || rig.Foot == null)
        {
            TrollFitMath.Warn("SlipperFit: Build without " + (partsPrefab == null ? "parts prefab" : "foot"));
            return new List<Part>();
        }

        Vector3 ahead = TrollFitMath.FootForward(rig.Foot, rig.Toe, rig.PlayerForward);
        root = PlaceRoot(parent, rig, pose, ahead);
        SkinTransfer source = skin != null && skin.Count > 0 ? skin : null;
        List<Part> parts = BuildParts(partsPrefab, root, rig, ahead, source);
        AddSocket(partsPrefab, root);
        string weights = source != null ? $"the player's skin ({source.Count} source verts)" : "foot + toe";
        List<string> texts = parts.ConvertAll(p =>
            $"{p.Name} ({p.ToeWeighted} toe verts, {p.Renderer.bones.Length} bones)");
        TrollFitMath.Log($"SlipperFit: {root.name} at {root.position:F3}, foot forward {ahead:F2}, " +
                         $"scale {pose.Scale:F2} x width {pose.Width:F2}, weights from {weights}, " +
                         $"{parts.Count} part(s): {string.Join(", ", texts)}");
        return parts;
    }

    // The slipper's root next to the player, placed in the frame of the foot.
    private static Transform PlaceRoot(Transform parent, FootRig rig, SlipperPose pose, Vector3 ahead)
    {
        Transform root = new GameObject(RootName + (rig.Left ? "_L" : "_R")).transform;
        root.SetParent(parent, false);
        Vector3 pos = FitGeometry.FootFramePosition(rig.Foot.position, ahead, rig.Left, pose.Forward, pose.Side,
            pose.Up, 0f);
        Quaternion turn = Quaternion.Euler(0f, FitGeometry.FigureYawDeg(ahead, pose.YawDeg), 0f);
        root.SetPositionAndRotation(pos, turn * MeshToFoot);

        // the mesh is left/right symmetric: no mirroring
        root.localScale = new Vector3(pose.Scale * pose.Width, pose.Scale, pose.Scale);
        return root;
    }

    // One skinned part for every prefab child with a mesh and a renderer.
    private static List<Part> BuildParts(GameObject partsPrefab, Transform root, FootRig rig, Vector3 ahead,
        SkinTransfer skin)
    {
        var parts = new List<Part>();
        foreach (MeshFilter mf in partsPrefab.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh != null && mr != null)
            {
                parts.Add(BuildPart(root, mf, mr, rig, ahead, skin));
            }
        }

        return parts;
    }

    /// D-147: copies the prefab's TrollSocket (position + rotation relative to the prefab root) under the slipper root,
    /// so it carries the slipper scale / width. Its +Z is the way the troll faces. Missing socket = Warn (the caller
    /// then has no anchor).
    private static void AddSocket(GameObject partsPrefab, Transform root)
    {
        if (!TryFindSocket(partsPrefab.transform, out Transform src))
        {
            TrollFitMath.Warn("SlipperFit: prefab '" + partsPrefab.name + "' has no '" + SocketName +
                              "' child - the troll has no anchor (rebuild the bundle)");
            return;
        }

        Transform s = new GameObject(SocketName).transform;
        s.SetParent(root, false);
        s.localPosition = src.localPosition;
        s.localRotation = src.localRotation;
        TrollFitMath.Log("SlipperFit: " + root.name + " socket at " + s.position.ToString("F3") + ", faces " +
                         s.forward.ToString("F2"));
    }

    /// The prefab's socket child (inactive children included). Expected outcome: true with it, or false with null.
    private static bool TryFindSocket(Transform t, out Transform socket)
    {
        socket = null;
        foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
        {
            if (c.name == SocketName)
            {
                socket = c;
                break;
            }
        }

        return socket != null;
    }

    private static Part BuildPart(Transform root, MeshFilter mf, MeshRenderer mr, FootRig rig, Vector3 fwd,
        SkinTransfer skin)
    {
        Transform foot = rig.Foot, toe = rig.Toe;
        var go = new GameObject(mf.name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = mf.transform.localPosition;
        go.transform.localRotation = mf.transform.localRotation;
        go.transform.localScale = mf.transform.localScale;
        Mesh mesh = Object.Instantiate(mf.sharedMesh);
        mesh.name = mf.sharedMesh.name + "_skinned";
        Vector3[] verts = mesh.vertices;
        Matrix4x4 toPart = go.transform.localToWorldMatrix;
        var bones = new List<Transform> { foot };
        if (skin == null && toe != null)
        {
            bones.Add(toe);
        }

        BoneWeight[] weights =
            skin != null ? FromSkin(verts, toPart, skin, bones) : FootAndToe(verts, toPart, toe, fwd);
        int toeIndex = toe != null ? bones.IndexOf(toe) : -1;
        int toeVerts = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            if (toeIndex >= 0 && Weight(weights[i], toeIndex) > MostlyToe)
            {
                toeVerts++;
            }
        }

        var binds = new Matrix4x4[bones.Count];
        for (int b = 0; b < bones.Count; b++)
        {
            binds[b] = bones[b].worldToLocalMatrix * toPart;
        }

        mesh.boneWeights = weights;
        mesh.bindposes = binds;
        SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = bones.ToArray();
        smr.rootBone = foot;
        smr.sharedMaterials = mr.sharedMaterials;
        smr.updateWhenOffscreen = true;
        return new Part { Name = mf.name, Renderer = smr, ToeWeighted = toeVerts };
    }

    // D-025 two-bone weights: toe by the distance in front of the toe joint, foot the rest (bones = [foot, toe]).
    private static BoneWeight[] FootAndToe(Vector3[] verts, Matrix4x4 toPart, Transform toe, Vector3 fwd)
    {
        var weights = new BoneWeight[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            float w = toe != null
                ? FitGeometry.ToeWeight(FitGeometry.ToeAlong(toPart.MultiplyPoint3x4(verts[i]), toe.position, fwd))
                : 0f;
            weights[i] = new BoneWeight
            { boneIndex0 = 0, weight0 = 1f - w, boneIndex1 = toe != null ? 1 : 0, weight1 = w };
        }

        return weights;
    }

    // TEST-007: the player's own weights at each vertex; `bones` grows with every player bone used (foot stays index
    // 0).
    private static BoneWeight[] FromSkin(Vector3[] verts, Matrix4x4 toPart, SkinTransfer skin, List<Transform> bones)
    {
        var weights = new BoneWeight[verts.Length];
        var b = new Transform[4];
        float[] w = new float[4];
        int[] index = new int[4];
        for (int i = 0; i < verts.Length; i++)
        {
            int n = skin.WeightsAt(toPart.MultiplyPoint3x4(verts[i]), b, w);
            if (n == 0)
            {
                weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
                continue;
            }

            System.Array.Clear(index, 0, index.Length);   // slots not set below stay on bone 0 (the foot)
            for (int k = 0; k < BonesPerPoint; k++)
            {
                if (k >= n)
                {
                    w[k] = 0f;
                    continue;
                }

                if (b[k] == null)
                {
                    continue; // weight stays, on the foot
                }

                int at = bones.IndexOf(b[k]);
                if (at < 0)
                {
                    bones.Add(b[k]);
                    at = bones.Count - 1;
                }

                index[k] = at;
            }

            weights[i] = new BoneWeight
            {
                boneIndex0 = index[0],
                weight0 = w[0],
                boneIndex1 = index[1],
                weight1 = w[1],
                boneIndex2 = index[Third],
                weight2 = w[Third],
                boneIndex3 = index[Fourth],
                weight3 = w[Fourth]
            };
        }

        return weights;
    }

    private static float Weight(BoneWeight w, int bone)
    {
        float s = 0f;
        if (w.boneIndex0 == bone)
        {
            s += w.weight0;
        }

        if (w.boneIndex1 == bone)
        {
            s += w.weight1;
        }

        if (w.boneIndex2 == bone)
        {
            s += w.weight2;
        }

        if (w.boneIndex3 == bone)
        {
            s += w.weight3;
        }

        return s;
    }

    internal sealed class Part
    {
        internal string Name { get; set; }
        internal SkinnedMeshRenderer Renderer { get; set; }
        internal int ToeWeighted { get; set; }
    }
}
