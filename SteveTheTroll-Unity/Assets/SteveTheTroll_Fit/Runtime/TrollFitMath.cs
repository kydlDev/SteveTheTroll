// TrollFitMath.cs - The foot the figure stands on: its world position, its forward (FootForward) and which ...

using System;
using UnityEngine;

namespace SteveTheTroll.Fit;

/// <summary>The foot the figure stands on: its world position, its forward (FootForward) and which foot it
/// is.</summary>
internal readonly record struct FootFrame
{
    internal FootFrame(Vector3 position, Vector3 forward, bool left)
    {
        Position = position;
        Forward = forward;
        Left = left;
    }

    internal Vector3 Position { get; }
    internal Vector3 Forward { get; }
    internal bool Left { get; }
}

/// <summary>Where the figure stands in the foot frame: offsets (m), yaw (degrees) and the lowest vertex below the
/// pivot.</summary>
internal readonly record struct FigureOffset
{
    internal FigureOffset(float forward, float side, float up, float yawDeg, float bottomBelowPivot)
    {
        Forward = forward;
        Side = side;
        Up = up;
        YawDeg = yawDeg;
        BottomBelowPivot = bottomBelowPivot;
    }

    internal float Forward { get; }
    internal float Side { get; }
    internal float Up { get; }
    internal float YawDeg { get; }
    internal float BottomBelowPivot { get; }
}

/// <summary>The troll's log: its root and the mesh that gives its size.</summary>
internal readonly record struct LogParts
{
    internal LogParts(Transform root, MeshFilter mesh)
    {
        Root = root;
        Mesh = mesh;
    }

    internal Transform Root { get; }
    internal MeshFilter Mesh { get; }
}

/// <summary>The fitted log placement: figure height, length ratio, offset ratio (figure frame) and euler
/// angles.</summary>
internal readonly record struct LogFit
{
    internal LogFit(float height, float lengthRatio, Vector3 offsetRatio, Vector3 euler)
    {
        Height = height;
        LengthRatio = lengthRatio;
        OffsetRatio = offsetRatio;
        Euler = euler;
    }

    internal float Height { get; }
    internal float LengthRatio { get; }
    internal Vector3 OffsetRatio { get; }
    internal Vector3 Euler { get; }
}

/// <summary>
///     The ONE place the mini troll's pose, size and placement are computed (D-014). Compiled into the Unity fit scene
///     AND into the mod (SteveTheTroll.csproj links Assets/SteveTheTroll_Fit/Runtime/*.cs), so what is fitted in Unity
///     is exactly what the game shows. Only UnityEngine types here (no game, no KydlCore.Common): the caller plugs its
///     logger into Log / Warn. Frame: the figure stands upright, faces the player's forward direction (flattened), its
///     lowest vertex sits `up` metres above the foot bone; `forward` / `side` move it in that frame (side + = outward
///     from the body, mirrored per foot).
/// </summary>
internal static class TrollFitMath
{
    /// Feet never turn further than this from the player's forward (D-029 clamp; the idle stance measured 16 / 64 deg).
    internal const float MaxFootTurnDeg = FitGeometry.MaxFootTurnDeg;

    internal static Action<string> Log { get; set; } = s => { };
    internal static Action<string> Warn { get; set; } = s => { };

    /// Bones the fit poses (the troll's own names; the player has bones with some of the same names).
    internal static readonly string[] PosedBones =
    {
        "Root", "Spine0", "Spine1", "Spine2", "Head",
        "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot",
        "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "RightShoulder", "RightArm", "RightForeArm", "RightHand",
        // D-017: the right hand grips the log
        "RightHandIndex1", "RightHandIndex2", "RightHandIndex3", "RightHandMiddle1", "RightHandMiddle2",
        "RightHandMiddle3",
        "RightHandRing1", "RightHandRing2", "RightHandRing3", "RightHandThumb1", "RightHandThumb2", "RightHandThumb3",
        // D-024: the left hand closed (user wants to see a fist)
        "LeftHandIndex1", "LeftHandIndex2", "LeftHandIndex3", "LeftHandMiddle1", "LeftHandMiddle2", "LeftHandMiddle3",
        "LeftHandRing1", "LeftHandRing2", "LeftHandRing3", "LeftHandThumb1", "LeftHandThumb2", "LeftHandThumb3"
    };

    /// The player's toe bone for a foot bone name (LeftFoot -> LeftToeBase).
    internal static string ToeOf(string footBone)
    {
        return footBone.Replace("Foot", "ToeBase");
    }

    /// A direction flattened to the ground; `fallback` (flattened) when it is (nearly) vertical or zero.
    internal static Vector3 Flat(Vector3 dir, Vector3 fallback)
    {
        return FitGeometry.Flat(dir, fallback);
    }

    /// D-016 / D-029: the foot's own forward on the ground. Taken from the foot's LATERAL axis (shin x foot->toe),
    /// which stays put when the foot pitches while running - the flattened foot->toe direction flipped 180 deg on every
    /// step (TEST-005: "foot turned 178 deg", trolls looked backwards). Sign: a foot never points backwards (dot with
    /// the player's forward > 0); clamped to +-MaxFootTurnDeg.
    internal static Vector3 FootForward(Transform foot, Transform toe, Vector3 playerForward)
    {
        if (foot == null || toe == null)
        {
            return Flat(playerForward, Vector3.forward);
        }

        Vector3 shin = foot.parent != null ? foot.position - foot.parent.position : Vector3.down;
        return FitGeometry.FootForward(toe.position - foot.position, shin, playerForward);
    }

    /// World pose of the figure root in the FOOT's frame (footForward from FootForward). Expected outcome: rotation is
    /// upright.
    internal static void Place(FootFrame foot, FigureOffset offset, out Vector3 position, out Quaternion rotation)
    {
        Vector3 footPos = foot.Position, footForward = foot.Forward;
        bool leftFoot = foot.Left;
        float forward = offset.Forward, side = offset.Side, up = offset.Up, yawDeg = offset.YawDeg;
        float bottomBelowPivot = offset.BottomBelowPivot;
        position = FitGeometry.FootFramePosition(footPos, footForward, leftFoot, forward, side, up, bottomBelowPivot);
        rotation = Quaternion.Euler(0f, FitGeometry.FigureYawDeg(footForward, yawDeg), 0f);
    }

    /// bone.localRotation = rest * delta * extra (extra = in-game fine tune, identity when none). Expected outcome:
    /// returns how many bones were posed (= bones.Length when every bone and rest exist).
    internal static int ApplyPose(Transform[] bones, Quaternion[] rest, Quaternion[] delta, Quaternion[] extra)
    {
        int posed = 0;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == null)
            {
                continue;
            }

            Quaternion q = rest[i] * delta[i];
            if (extra != null && i < extra.Length)
            {
                q = q * extra[i];
            }

            bones[i].localRotation = q;
            posed++;
        }

        return posed;
    }

    /// World Y range of the posed, baked body. Expected outcome: returns whether the bake had vertices.
    internal static bool MeasureY(SkinnedMeshRenderer body, Mesh scratch, out float minY, out float maxY)
    {
        minY = float.MaxValue;
        maxY = float.MinValue;
        if (body == null || scratch == null)
        {
            Warn("TrollFitMath: MeasureY without " + (body == null ? "body" : "scratch mesh"));
            return false;
        }

        // BakeMesh (useScale false) returns vertices at WORLD size, only un-rotated / un-translated into the renderer's
        // frame (measured in Unity 6000.0.75: troll Body with lossyScale 130 baked 11 m wide). So: position + rotation,
        // NO scale.
        body.BakeMesh(scratch);
        var m = Matrix4x4.TRS(body.transform.position, body.transform.rotation, Vector3.one);
        Vector3[] verts = scratch.vertices;
        for (int i = 0; i < verts.Length; i++)
        {
            float y = m.MultiplyPoint3x4(verts[i]).y;
            if (y < minY)
            {
                minY = y;
            }

            if (y > maxY)
            {
                maxY = y;
            }
        }

        Log("TrollFitMath: MeasureY " + body.name + " " + verts.Length + " verts, y " + minY.ToString("F3") + " .. " +
            maxY.ToString("F3") + " m");
        return verts.Length > 0;
    }

    /// Puts the troll's log (a child of the figure root, NOT of the hand: the troll's bones carry ~x130 scales, so the
    /// item's own attach offsets give a log 100x too long - seen in the Unity fit scene 2026-10-27) next to the posed
    /// right hand: longest mesh axis = lengthRatio * height (world m), mesh centre = hand + figure-frame offset
    /// (offsetRatio * height), rotation = figure rotation * euler. Expected outcome: returns the log's world length (m)
    /// after scaling.
    internal static float PlaceLog(LogParts log, Transform figure, Transform hand, LogFit fit)
    {
        return PlaceLog(log, figure, hand, fit, Vector3.zero, Quaternion.identity);
    }

    /// Same, plus the in-game fine tune (D-019): extraOffset in metres in the figure frame (x right, y up, z forward)
    /// and extraTurn applied in the figure frame on top of the fitted rotation (yaw about up, pitch about right, roll
    /// about forward).
    internal static float PlaceLog(LogParts log, Transform figure, Transform hand, LogFit fit, Vector3 extraOffset,
        Quaternion extraTurn)
    {
        Transform logRoot = log.Root;
        MeshFilter logMesh = log.Mesh;
        float height = fit.Height, lengthRatio = fit.LengthRatio;
        Vector3 offsetRatio = fit.OffsetRatio, euler = fit.Euler;
        bool noLog = logRoot == null || logMesh == null || logMesh.sharedMesh == null;
        if (noLog || figure == null || hand == null)
        {
            Warn("TrollFitMath: PlaceLog missing a part");
            return 0f;
        }

        offsetRatio = FitGeometry.LogOffsetRatio(offsetRatio, extraOffset, height);
        logRoot.rotation = figure.rotation * extraTurn * Quaternion.Euler(euler);
        Vector3 size = logMesh.sharedMesh.bounds.size;
        float meshLong = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        logRoot.localScale *=
            FitGeometry.LogScaleFactor(size, logMesh.transform.lossyScale.x, lengthRatio,
                height); // uniform scales only
        Vector3 centre = logMesh.transform.TransformPoint(logMesh.sharedMesh.bounds.center);
        Vector3 want = hand.position + figure.rotation * (offsetRatio * height);
        logRoot.position += want - centre;
        float length = meshLong * logMesh.transform.lossyScale.x;
        // Runs every frame in game: no world position in the text, so the shared 2.5 s repeat filter throttles it
        // (session 145215 spam).
        Log("TrollFitMath: PlaceLog length " + length.ToString("F3") + " m (want " +
            (lengthRatio * height).ToString("F3") + "), lossy " + logMesh.transform.lossyScale.ToString("F4"));
        return length;
    }

    /// Extra log turn in the figure frame from yaw / pitch / roll degrees (yaw about up, then pitch about right, then
    /// roll about the log).
    internal static Quaternion LogTurn(float yawDeg, float pitchDeg, float rollDeg)
    {
        return Quaternion.AngleAxis(yawDeg, Vector3.up) * Quaternion.AngleAxis(pitchDeg, Vector3.right) *
               Quaternion.AngleAxis(rollDeg, Vector3.forward);
    }

    /// The right hand's knuckle line (index root -> ring root) in world space; the axis fingers curl around. Zero when
    /// a bone is missing.
    internal static Vector3 KnuckleLine(Transform figure)
    {
        bool hasIndex = TryFindDeep(figure, "RightHandIndex1", out Transform i);
        bool hasRing = TryFindDeep(figure, "RightHandRing1", out Transform r);
        return hasIndex && hasRing ? (r.position - i.position).normalized : Vector3.zero;
    }

    /// The SkinnedMeshRenderer with the most vertices (the troll's Body, not its Hair).
    internal static SkinnedMeshRenderer FindBody(Transform root)
    {
        SkinnedMeshRenderer best = null;
        foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh != null && (best == null || smr.sharedMesh.vertexCount > best.sharedMesh.vertexCount))
            {
                best = smr;
            }
        }

        return best;
    }

    /// Depth-first search by exact name, `root` itself first. Expected outcome: true with the transform named `name`,
    /// or false with null.
    internal static bool TryFindDeep(Transform root, string name, out Transform found)
    {
        found = root.name == name ? root : null;
        for (int i = 0; found == null && i < root.childCount; i++)
        {
            TryFindDeep(root.GetChild(i), name, out found);
        }

        return found != null;
    }
}
