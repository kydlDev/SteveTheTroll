using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Orders.Infrastructure;

/// <summary>Which troll the player is looking at (split out of TrollOrders, release gate G04).</summary>
internal static class TrollOrderTarget
{
    internal static Character Nearest(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Nearest", 2d))
        {
            ModLog.Every("KeyRecord.Nearest", 2d, $"KeyRecord.Nearest(p={p})");
        }

        Character best = null;
        float bestD = TrollOrders.OrderRange;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == null || c.IsDead() || !c.IsTamed() || !TrollTaming.IsTroll(c) ||
                TrollTaming.Owner(c) != p.GetPlayerID() || TrollRiding.Is(c))
            {
                continue;
            }

            float d = Vector3.Distance(c.transform.position, p.transform.position);
            if (d < bestD)
            {
                bestD = d;
                best = c;
            }
        }

        {
            Character nearest = best;
            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Nearest:49", 2d))
            {
                ModLog.Every("KeyRecord.Nearest:49", 2d, $"KeyRecord.Nearest: returns {nearest} (line 49)");
            }

            return nearest;
        }
    }

    /// Test seam: what the attack key would act on right now (real camera position and forward, same mask and rules).
    /// Expected outcome: the name of the creature or source under the crosshair, "" for nothing.
    internal static string Aimed(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Aimed", 2d))
        {
            ModLog.Every("KeyRecord.Aimed", 2d, $"KeyRecord.Aimed(p={p})");
        }

        TrollOrders._probing = true;
        try
        {
            GameObject source;
            Character ch = Look(p, out source);
            {
                string aimedResult = source != null ? source.name : "";
                if (ch != null)
                {
                    aimedResult = ch.name;
                }

                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Aimed:79", 2d))
                {
                    ModLog.Every("KeyRecord.Aimed:79", 2d, $"KeyRecord.Aimed: returns {aimedResult} (line 79)");
                }

                return aimedResult;
            }
        }
        finally
        {
            TrollOrders._probing = false;
        }
    }

    internal static Character Look(Player p, out GameObject source)
    {
        source = null;
        if (TrollOrders._mask == 0)
        {
            TrollOrders._mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid",
                "terrain",
                "character", "character_net", "character_noenv", "hitbox", "vehicle");
        }

        Transform cam = GameCamera.instance != null ? GameCamera.instance.transform : null;
        if (cam == null)
        {
            TrollOrders._lastRay = "no camera";
            {
                if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Look:108", 2d))
                {
                    ModLog.Every("KeyRecord.Look:108", 2d, $"KeyRecord.Look: returns null (line 108) - inputs (p={p})");
                }

                return null;
            }
        }

        Vector3 dir = cam.forward;
        if (TrollOrders.AimOverride != null)
        {
            // D-172: the trunk / body, not the bounds centre of the first collider (a tree's is up in the canopy: the
            // ray passed the planted tree and ordered one 67 m away)
            Vector3 chest = TrollOrders.AimOverride.transform.position + Vector3.up * 1.5f;
            Vector3 at = chest;
            float best = float.MaxValue;
            foreach (Collider col in TrollOrders.AimOverride.GetComponentsInChildren<Collider>())
            {
                if (col == null || col.isTrigger || !col.enabled)
                {
                    continue;
                }

                Vector3 q = ColliderPoints.Closest(col, chest, "TrollOrderTarget.Aim"); // T-217 O3
                float d = (q - chest).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    at = q;
                }
            }

            dir = (at - cam.position).normalized;
            TrollOrders._lastRay = "aimed by a test at " + TrollOrders.AimOverride.name + "; ";
            ModLog.Info("TrollOrders: attack-key ray aimed at " + TrollOrders.AimOverride.name + " by a test (" +
                        Vector3.Distance(cam.position, at).ToString("F1") + " m)");
            TrollOrders.AimOverride = null;
        }

        int n = Physics.RaycastNonAlloc(cam.position, dir, TrollOrders.Hits, TrollOrders.RayMetres, TrollOrders._mask);
        Array.Sort(TrollOrders.Hits, 0, n, TrollOrders.Comparer.Instance);
        for (int i = 0; i < n; i++)
        {
            Collider col = TrollOrders.Hits[i].collider;
            if (col == null)
            {
                continue;
            }

            Character ch = col.GetComponentInParent<Character>();
            if (ch == p)
            {
                continue;
            }

            if (ch != null)
            {
                if (ch.IsDead() || ch.IsPlayer() || ch.IsTamed())
                {
                    string ignoredWhy = ch.IsPlayer() ? "a player" : "tamed";
                    if (ch.IsDead())
                    {
                        ignoredWhy = "dead";
                    }

                    TrollOrders._lastRay += "first hit " + ch.name + " at " +
                                            TrollOrders.Hits[i].distance.ToString("F1") + " m ignored (" +
                                            ignoredWhy + ")";
                    {
                        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Look:179", 2d))
                        {
                            ModLog.Every("KeyRecord.Look:395", 2d,
                                $"KeyRecord.Look: returns null (line 179) - inputs (p={p})");
                        }

                        return null;
                    }
                }

                TrollOrders._lastRay += "hit creature " + ch.name + " (" + col.name + ") at " +
                                        TrollOrders.Hits[i].distance.ToString("F1") + " m";

                ModLog.Info(TrollOrders.KeyLog + ch.name + " at " + TrollOrders.Hits[i].distance.ToString("F1") + " m");
                return ch;
            }

            ZNetView view = col.GetComponentInParent<ZNetView>();
            GameObject g = view != null ? view.gameObject : null;
            if (g != null && (g.GetComponent<TreeBase>() != null || g.GetComponent<TreeLog>() != null ||
                              g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null ||
                              g.GetComponent<Destructible>() != null ||
                              TrollWalls.IsWall(g))) // D-124: fortress walls too
            {
                source = g;
                TrollOrders._lastRay +=
                    "hit source " + g.name + " at " + TrollOrders.Hits[i].distance.ToString("F1") + " m";
                ModLog.Info(TrollOrders.KeyLog + g.name + " (" + TrollFarming.KindOf(g) + ") at " +
                            TrollOrders.Hits[i].distance.ToString("F1") + " m");
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Look:209", 2d))
                    {
                        ModLog.Every("KeyRecord.Look:415", 2d,
                            $"KeyRecord.Look: returns null (line 209) - inputs (p={p})");
                    }

                    return null;
                }
            }

            TrollOrders._lastRay += "hit " + col.name + " of " + col.transform.root.name + " at " +
                                    TrollOrders.Hits[i].distance.ToString("F1") + " m (nothing to attack)";
            ModLog.Info(TrollOrders.KeyLog + col.name + " (nothing to attack) at " +
                        TrollOrders.Hits[i].distance.ToString("F1") + " m");
            return null;
        }

        TrollOrders._lastRay += "nothing hit within " + TrollOrders.RayMetres.ToString("F0") + " m";
        {
            if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Look:227", 2d))
            {
                ModLog.Every("KeyRecord.Look:227", 2d, $"KeyRecord.Look: returns null (line 227) - inputs (p={p})");
            }

            return null;
        }
    }

    internal static string Name(GameObject g)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Name", 2d))
        {
            ModLog.Every("KeyRecord.Name", 2d, $"KeyRecord.Name(g={g})");
        }

        // D-214 (user 2026-11-10): the game's own names first (ore deposits, pieces), else the prefab turned into
        // English words - never the raw prefab
        string name = HoverName(g) ?? GameName(g) ?? ReadableName.FromPrefab(Utils.GetPrefabName(g));
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.Name:246", 2d))
        {
            ModLog.Every("KeyRecord.Name:246", 2d, $"KeyRecord.Name: returns {name} (line 246)");
        }

        return name;
    }

    // The text of the object's hover text; null when it has none.
    private static string HoverName(GameObject g)
    {
        HoverText h = g.GetComponent<HoverText>();
        string name = h != null && !string.IsNullOrEmpty(h.m_text) ? h.m_text : null;
        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.HoverName:259", 2d))
        {
            ModLog.Every("KeyRecord.HoverName:259", 2d, $"KeyRecord.HoverName: returns {name} (line 259) - inputs (g={g})");
        }

        return name;
    }

    // The game's own name of an ore deposit or a piece; null when the object is neither.
    private static string GameName(GameObject g)
    {
        MineRock5 r5 = g.GetComponentInParent<MineRock5>();
        MineRock r = g.GetComponentInParent<MineRock>();
        Piece piece = g.GetComponentInParent<Piece>();
        string name = null;
        if (r5 != null && !string.IsNullOrEmpty(r5.m_name))
        {
            name = r5.m_name;
        }
        else if (r != null && !string.IsNullOrEmpty(r.m_name))
        {
            name = r.m_name;
        }
        else if (piece != null && !string.IsNullOrEmpty(piece.m_name))
        {
            name = piece.m_name;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("KeyRecord.GameName:287", 2d))
        {
            ModLog.Every("KeyRecord.GameName:287", 2d, $"KeyRecord.GameName: returns {name} (line 287) - inputs (g={g})");
        }

        return name;
    }
}
