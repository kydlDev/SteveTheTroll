// SlipperTestHooks.cs - D-166: TestLab hooks for the baked slipper skin (suite slipper-skin)

using System;
using System.Globalization;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>D-166: TestLab hooks for the baked slipper skin (suite slipper-skin).</summary>
internal static class SlipperTestHooks
{
    private const double SkinHeight = 0.5;

    private const float SkinTolerance = 0.1f;
    private const double BottomTolerance = 0.08;
    private const double HeightTolerance = 0.3;

    /// D-166: the slippers are a skinned mesh with the trolls baked on (prefab SlipperSkinParts, attach_skin): what the
    /// local player wears now, as "n skin(s), 'height' m high, bottom x m above the feet".
    [TestHook("stt.slipperSkins")]
    private static string SlipperSkins()
    {
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            return "no player";
        }

        int n = 0;
        float lo = float.MaxValue;
        float hi = float.MinValue;
        int bones = 0;
        foreach (SkinnedMeshRenderer r in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name != "SlipperSkin" || r.sharedMesh == null)
            {
                continue;
            }

            n++;
            bones = r.bones.Length;
            float l;
            float h;
            MeshSpan(r, out l, out h);
            lo = Mathf.Min(lo, l);
            hi = Mathf.Max(hi, h);
        }

        return n == 0
            ? "no slipper skin"
            : n + " skin(s), " + bones + " bones, " + (hi - lo).ToString("F3", CultureInfo.InvariantCulture)
              + " m high, bottom " +
              (lo - p.transform.position.y).ToString("F3", CultureInfo.InvariantCulture) + " m above the feet";
    }

    /// World-space lowest / highest point of the skinned mesh AS POSED NOW (BakeMesh without scale, then the renderer's
    /// position + rotation). Not `r.bounds`: for a SkinnedMeshRenderer that is the mesh's stored local box around the
    /// root bone, not the skinned vertices - the 2026-11-02 lab run read 0.46 m 'above the feet' from it while the
    /// screenshot showed the slippers on the feet (Claude-Agent-19).
    private static void MeshSpan(SkinnedMeshRenderer r, out float lo, out float hi)
    {
        lo = float.MaxValue;
        hi = float.MinValue;
        var baked = new Mesh();
        try
        {
            // useScale false = world-SIZED vertices in the renderer's rotated / translated frame (MISTAKES 2026-10-27);
            // true scaled them again (0.004 m)
            r.BakeMesh(baked);
            Transform t = r.transform;
            foreach (Vector3 v in baked.vertices)
            {
                float y = (t.position + t.rotation * v).y;
                if (y < lo)
                {
                    lo = y;
                }

                if (y > hi)
                {
                    hi = y;
                }
            }

            Bounds b = r.bounds;
            ModLog.Verbose("TestHooks: slipper skin baked y " + lo.ToString("F3", CultureInfo.InvariantCulture) + " .. "
                           + hi.ToString("F3", CultureInfo.InvariantCulture) +
                           " m (" + baked.vertexCount + " verts, renderer lossyScale "
                           + t.lossyScale.ToString("F3", CultureInfo.InvariantCulture) +
                           "); renderer bounds y " + b.min.y.ToString("F3", CultureInfo.InvariantCulture) + " .. "
                           + b.max.y.ToString("F3", CultureInfo.InvariantCulture) +
                           " m (not used)");
        }
        finally
        {
            Object.Destroy(baked);
        }
    }

    /// Exactly one slipper skin on the player, all its bones exist, it is 0.2 - 0.8 m high (slippers plus the baked
    /// trolls) and stands on the player's feet (not under them).
    [TestHook("stt.slipperSkinsOk")]
    private static bool SlipperSkinsOk()
    {
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            return false;
        }

        int n = 0;
        bool ok = true;
        foreach (SkinnedMeshRenderer r in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.name != "SlipperSkin" || r.sharedMesh == null)
            {
                continue;
            }

            n++;
            ok = SkinOk(r, p) && ok;
        }

        return n == 1 && ok;
    }

    /// Every bone is there, the skin is as high as slippers with their trolls, stands on the ground and is shown.
    private static bool SkinOk(SkinnedMeshRenderer r, Player p)
    {
        MeshSpan(r, out float lo, out float hi);
        float h = hi - lo;
        float bottom = lo - p.transform.position.y;
        bool height = ModLog.Check("TestHooks: slipper skin height (slippers + baked trolls)", h, SkinHeight,
            HeightTolerance, "m");
        ModLog.Check("TestHooks: slipper skin bottom above the feet", bottom, 0.0, BottomTolerance, "m");
        bool shown = r.enabled && r.gameObject.activeInHierarchy;
        bool whole = Array.TrueForAll(r.bones, bone => bone != null);
        return RuleLog.Decision("SlipperTestHooks.SkinOk", height && whole && shown
                                                           && Mathf.Abs(bottom) <= SkinTolerance);
    }
}
