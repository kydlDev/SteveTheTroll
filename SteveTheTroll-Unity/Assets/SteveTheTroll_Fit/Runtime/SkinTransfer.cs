// SkinTransfer.cs - TEST-007 fix: the slipper (and the troll glued on it) take their skin weights from the ...

using System.Collections.Generic;
using UnityEngine;

namespace SteveTheTroll.Fit;

/// <summary>
///     TEST-007 fix: the slipper (and the troll glued on it) take their skin weights from the PLAYER's own body mesh,
///     so they bend exactly like the foot under them - ankle, foot and toes - instead of the two-bone guess that let
///     the foot poke through the sole while running. Source = the body's vertices in their current pose (BakeMesh,
///     world = TRS(position, rotation, one) * baked - MISTAKES "BakeMesh space") whose strongest bone is one of the
///     allowed bones (one leg: shin, foot, toe; never the other foot). A point gets the blended weights of its
///     Neighbours nearest source vertices (FitGeometry.NearestK / BlendWeights). Shared by the mod and the Unity fit
///     scene.
/// </summary>
internal sealed class SkinTransfer : System.IDisposable
{
    internal const int Neighbours = 4;
    private readonly HashSet<Transform> _allowed;

    private readonly SkinnedMeshRenderer _body;
    private readonly int[] _boneIdx = new int[4];
    private readonly float[] _dist = new float[Neighbours];
    private readonly int[] _idx = new int[Neighbours];
    private Mesh _bake;
    private Transform[] _bones = new Transform[0];
    private Vector3[] _pos = new Vector3[0];
    private BoneWeight[] _weights = new BoneWeight[0];

    internal SkinTransfer(SkinnedMeshRenderer body, IEnumerable<Transform> allowedBones)
    {
        _body = body;
        _allowed = new HashSet<Transform>();
        if (allowedBones != null)
        {
            foreach (Transform b in allowedBones)
            {
                if (b != null)
                {
                    _allowed.Add(b);
                }
            }
        }
    }

    /// Usable source vertices after the last Refresh.
    internal int Count => _pos.Length;

    /// Bakes the body in its CURRENT pose and keeps the vertices of the allowed bones. Call it right before building /
    /// binding. Expected outcome: returns the number of usable source vertices (0 = no body, no weights or no allowed
    /// bone).
    internal int Refresh()
    {
        _pos = new Vector3[0];
        BoneWeight[] src = _body != null && _body.sharedMesh != null ? _body.sharedMesh.boneWeights : new BoneWeight[0];
        _bones = _body != null ? _body.bones : new Transform[0];
        if (src.Length == 0 || _allowed.Count == 0 || _bones.Length == 0)
        {
            TrollFitMath.Warn($"SkinTransfer: {src.Length} bone weights, {_allowed.Count} allowed bones, " +
                              $"{_bones.Length} bones - slipper falls back to foot + toe weights");
            return 0;
        }

        _bake = _bake != null ? _bake : new Mesh();
        _body.BakeMesh(_bake);
        Vector3[] baked = _bake.vertices;
        var m = Matrix4x4.TRS(_body.transform.position, _body.transform.rotation, Vector3.one);
        KeepAllowed(src, baked, m);
        TrollFitMath.Log("SkinTransfer: " + _body.name + " " + baked.Length + " verts, " + _pos.Length + " on " +
                         _allowed.Count + " allowed bone(s)");
        return _pos.Length;
    }

    // The vertices whose strongest bone is an allowed one, in world space.
    private void KeepAllowed(BoneWeight[] src, Vector3[] baked, Matrix4x4 toWorld)
    {
        var pos = new List<Vector3>();
        var weights = new List<BoneWeight>();
        for (int i = 0; i < baked.Length && i < src.Length; i++)
        {
            int strongest = FitGeometry.StrongestBone(src[i]);
            if (strongest >= 0 && strongest < _bones.Length && _allowed.Contains(_bones[strongest]))
            {
                pos.Add(toWorld.MultiplyPoint3x4(baked[i]));
                weights.Add(src[i]);
            }
        }

        _pos = pos.ToArray();
        _weights = weights.ToArray();
    }

    /// Bones and weights (strongest first, sum 1) for a world point in the pose of the last Refresh. Returns how many
    /// (0..4).
    internal int WeightsAt(Vector3 world, Transform[] bones, float[] weights)
    {
        int n = FitGeometry.NearestK(world, _pos, Neighbours, _idx, _dist);
        int b = FitGeometry.BlendWeights(_weights, _idx, _dist, n, _boneIdx, weights);
        for (int i = 0; i < b; i++)
        {
            bones[i] = _boneIdx[i] >= 0 && _boneIdx[i] < _bones.Length ? _bones[_boneIdx[i]] : null;
        }

        return b;
    }

    /// A point that follows the skin like a vertex there would (null when there is no source). Uses the pose of the
    /// last Refresh.
    internal SkinPoint PointAt(Vector3 world)
    {
        var bones = new Transform[4];
        float[] weights = new float[4];
        int n = WeightsAt(world, bones, weights);
        return n > 0 ? new SkinPoint(world, bones, weights, n) : null;
    }

    public void Dispose()
    {
        if (_bake != null)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(_bake);
            }
            else
            {
                Object.DestroyImmediate(_bake);
            }
        }

        _bake = null;
    }
}

/// <summary>A world point bound to up to 4 bones with weights (linear blend skinning, like a mesh vertex).</summary>
internal sealed class SkinPoint
{
    private readonly Transform[] _bones;
    private readonly Vector3[] _local;
    private readonly float[] _w;

    /// Binds `world` in the bones' CURRENT pose. Missing bones are skipped and the rest renormalised.
    internal SkinPoint(Vector3 world, Transform[] bones, float[] weights, int count)
    {
        var b = new List<Transform>();
        var l = new List<Vector3>();
        var w = new List<float>();
        float total = 0f;
        for (int i = 0; i < count; i++)
        {
            if (bones[i] == null || weights[i] <= 0f)
            {
                continue;
            }

            b.Add(bones[i]);
            l.Add(bones[i].InverseTransformPoint(world));
            w.Add(weights[i]);
            total += weights[i];
        }

        for (int i = 0; i < w.Count; i++)
        {
            w[i] /= total;
        }

        _bones = b.ToArray();
        _local = l.ToArray();
        _w = w.ToArray();
    }

    internal int BoneCount => _bones.Length;

    /// Where the point is now (the weighted bone positions); Vector3.zero when no bone is left.
    internal Vector3 Position
    {
        get
        {
            Vector3 p = Vector3.zero;
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] != null)
                {
                    p += _bones[i].TransformPoint(_local[i]) * _w[i];
                }
            }

            return p;
        }
    }
}
