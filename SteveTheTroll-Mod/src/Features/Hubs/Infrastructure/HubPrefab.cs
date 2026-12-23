// HubPrefab.cs - D-135: the Troll Hub as our own networked prefab "STT_TrollHub" and as a hammer piece ...

using System.Globalization;
using System;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Integrations.KydlCore;
using SteveTheTroll.Integrations.Unity;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135: the Troll Hub as our own networked prefab "STT_TrollHub" and as a hammer piece (category KY-Items, recipe
///     HubData.Recipe, every item recoverable: removing it gives back exactly the recipe). Built from the game's own
///     pieces once their prefabs exist (meshes + solid colliders, nothing that wears: no WearNTear, so nothing in the
///     world can damage it) plus the sign (the game's sign board with HubSign instead of Sign).
/// </summary>
internal static class HubPrefab
{
    internal const string IconResource = "stevethetroll_hub_icon.png";

    private static bool _built;

    internal static void Install()
    {
        if (RuleLog.Due("HubPrefab.Install", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubPrefab.Install", RuleLog.StatusSeconds,
                $"HubPrefab.Install: entered (tick {Environment.TickCount})");
        }

        KyPrefabs.WhenVanillaAvailable(Build);
    }

    private static void Build()
    {
        if (_built)
        {
            if (RuleLog.Due("HubPrefab.Build:43", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubPrefab.Build:43", RuleLog.StatusSeconds,
                    $"HubPrefab.Build: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _built = true;
        try
        {
            Make();
        }
        catch (Exception e)
        {
            ModLog.Error(
                $"HubPrefab: building the Troll Hub failed with {e.GetType().FullName}: " +
                $"{e.Message}{Environment.NewLine}{e.StackTrace}");
        }
    }

    private static void Make()
    {
        GameObject go = KyPrefabs.CreateEmpty(HubData.PrefabName, false);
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
        foreach (HubData.Part p in HubData.Parts)
        {
            GameObject prefab = KyPrefabs.Get(p.Prefab);
            if (prefab == null)
            {
                missing++;
                ModLog.Warn("HubPrefab: piece '" + p.Prefab + "' not found");
                continue;
            }

            int r;
            GameObject copy = BackpackVisual.VisualCopy(prefab, out r);
            copy.transform.SetParent(go.transform, false);
            copy.transform.localPosition = new Vector3(p.X, p.Y, p.Z);
            copy.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
            copy.transform.localScale = Vector3.one * p.Scale;
            cols += PieceCopy.Colliders(prefab, copy.transform);
            parts++;
        }

        int lanterns = HubPrefabParts.AddLanterns(go);
        bool sign = HubPrefabParts.AddSign(go);
        bool noSpawn =
            HubPrefabParts.AddNoSpawnArea(go, HubRules.NoSpawnSphereRadius(ModSettings.HubNoSpawnRadius.Value));
        go.AddComponent<TrollHubPiece>();
        Piece piece = go.AddComponent<Piece>();
        piece.m_canBeRemoved = true;
        piece.m_groundOnly = true;
        piece.m_canRotate = true;
        // T-200 (user 2026-11-03: "a better hub icon ... or simply the word HUB"): the word HUB on a wooden plaque,
        // embedded in the DLL; the stone floor icon only as a fallback
        Sprite icon = EmbeddedImages.Sprite(IconResource);
        piece.m_icon = icon != null ? icon : HubPrefabParts.IconOf("stone_floor_2x2");
        piece.m_name = Loc.Token("stevethetroll_hub_piece");
        piece.m_description = Loc.Token("stevethetroll_hub_piece_desc");
        var spec = new ItemSpec { Name = piece.m_name, Description = piece.m_description };
        foreach (HubData.Cost line in HubData.Recipe)
        {
            spec.AddRequirement(line.Item, line.Amount);
        }

        bool listed = ItemKit.Publish("hub", go, spec, KyKind.Piece);
        ModLog.Info("HubPrefab: " + HubData.PrefabName + " built: " + parts + " of " + HubData.Parts.Length +
                    " part(s), " + cols + " collider(s), " + missing + " missing, " + lanterns + " lantern(s), sign " +
                    sign + ", no-spawn area " + noSpawn);
        ModLog.Check("HubPrefab: parts", parts, HubData.Parts.Length, 0, "");
    }

}
