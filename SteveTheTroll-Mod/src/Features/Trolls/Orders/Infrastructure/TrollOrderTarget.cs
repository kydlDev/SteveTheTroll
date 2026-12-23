// TrollOrderTarget.cs - Which troll the player is looking at (split out of TrollOrders, release gate G04)

using System.Globalization;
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
        if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.Nearest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Nearest", RuleLog.StatusSeconds, $"KeyRecord.Nearest(p={p})");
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

        Character nearest = best;
        if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.Nearest:49", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Nearest:49", RuleLog.StatusSeconds, $"KeyRecord.Nearest: returns {nearest}");
        }

        return nearest;
    }

    /// Test seam: what the attack key would act on right now (real camera position and forward, same mask and rules).
    /// Expected outcome: the name of the creature or source under the crosshair, "" for nothing.
    internal static string Aimed(Player p)
    {
        if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.Aimed", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Aimed", RuleLog.StatusSeconds, $"KeyRecord.Aimed(p={p})");
        }

        TrollOrders._probing = true;
        try
        {
            GameObject source;
            Character ch = Look(p, out source);
            string aimedResult = source != null ? source.name : "";
            if (ch != null)
            {
                aimedResult = ch.name;
            }

            if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.Aimed:79", RuleLog.StatusSeconds))
            {
                RuleLog.Every("KeyRecord.Aimed:79", RuleLog.StatusSeconds, $"KeyRecord.Aimed: returns {aimedResult}");
            }

            return aimedResult;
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
        Character found = null;
        if (cam == null)
        {
            TrollOrders._lastRay = "no camera";
        }
        else
        {
            found = RayLook(cam, AimDir(cam), p, ref source);
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollOrderTarget.Look:114", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.Look:114", RuleLog.StatusSeconds,
                $"TrollOrderTarget.Look: returns {found} - inputs (p={p}, source={source})");
        }

        return found;
    }

    // The ray direction: the camera's, or (a test) at the nearest part of the aim override.
    private static Vector3 AimDir(Transform cam)
    {
        Vector3 dir = cam.forward;
        if (TrollOrders.AimOverride != null)
        {
            // D-172: the trunk / body, not the bounds centre of the first collider (a tree's is up in the canopy: the
            // ray passed the planted tree and ordered one 67 m away)
            Vector3 chest = TrollOrders.AimOverride.transform.position + Vector3.up * 1.5f;
            Vector3 at = NearestPart(TrollOrders.AimOverride, chest);
            dir = (at - cam.position).normalized;
            TrollOrders._lastRay = "aimed by a test at " + TrollOrders.AimOverride.name + "; ";
            ModLog.Info("TrollOrders: attack-key ray aimed at " + TrollOrders.AimOverride.name + " by a test (" +
                        Vector3.Distance(cam.position, at).ToString("F1", CultureInfo.InvariantCulture) + " m)");
            TrollOrders.AimOverride = null;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollOrderTarget.AimDir:139", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.AimDir:139", RuleLog.StatusSeconds,
                $"TrollOrderTarget.AimDir: returns {dir} - inputs (cam={cam})");
        }

        return dir;
    }

    // The point of the object's solid colliders nearest to `chest` (the chest itself when it has none).
    private static Vector3 NearestPart(GameObject target, Vector3 chest)
    {
        Vector3 at = chest;
        float best = float.MaxValue;
        foreach (Collider col in target.GetComponentsInChildren<Collider>())
        {
            if (col != null && !col.isTrigger && col.enabled)
            {
                Vector3 q = ColliderPoints.Closest(col, chest, "TrollOrderTarget.Aim"); // T-217 O3
                float d = (q - chest).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    at = q;
                }
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollOrderTarget.NearestPart:166", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.NearestPart:166", RuleLog.StatusSeconds,
                $"TrollOrderTarget.NearestPart: returns {at} - inputs (target={target}, chest={chest})");
        }

        return at;
    }

    // Walks the hits along the ray, nearest first, until one decides: a creature to attack, a source (set into
    // `source`), or something in the way.
    private static Character RayLook(Transform cam, Vector3 dir, Player p, ref GameObject source)
    {
        int n = Physics.RaycastNonAlloc(cam.position, dir, TrollOrders.Hits, TrollOrders.RayMetres, TrollOrders._mask);
        Array.Sort(TrollOrders.Hits, 0, n, TrollOrders.Comparer.Instance);
        Character found = null;
        bool done = false;
        for (int i = 0; i < n && !done; i++)
        {
            done = Judge(TrollOrders.Hits[i], p, ref source, out found);
        }

        if (!done)
        {
            TrollOrders._lastRay += "nothing hit within " + TrollOrders.RayMetres.ToString("F0", CultureInfo.InvariantCulture) + " m";
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollOrderTarget.RayLook:192", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.RayLook:192", RuleLog.StatusSeconds,
                $"TrollOrderTarget.RayLook: returns {found} - inputs (dir={dir}, hits={n})");
        }

        return found;
    }

    // One hit: false = look at the next one; true = decided (`found` is the creature to attack, or null).
    private static bool Judge(RaycastHit hit, Player p, ref GameObject source, out Character found)
    {
        found = null;
        Collider col = hit.collider;
        Character ch = col != null ? col.GetComponentInParent<Character>() : null;
        bool done = col != null && ch != p;
        if (done && ch != null)
        {
            found = Creature(ch, col, hit.distance);
        }
        else if (done)
        {
            ZNetView view = col.GetComponentInParent<ZNetView>();
            GameObject g = view != null ? view.gameObject : null;
            if (IsSource(g))
            {
                source = g;
                TrollOrders._lastRay += "hit source " + g.name + " at " + hit.distance.ToString("F1", CultureInfo.InvariantCulture) + " m";
                ModLog.Info(TrollOrders.KeyLog + g.name + " (" + TrollFarming.KindOf(g) + ") at " +
                            hit.distance.ToString("F1", CultureInfo.InvariantCulture) + " m");
            }
            else
            {
                TrollOrders._lastRay += "hit " + col.name + " of " + col.transform.root.name + " at " +
                                        hit.distance.ToString("F1", CultureInfo.InvariantCulture) + " m (nothing to attack)";
                ModLog.Info(TrollOrders.KeyLog + col.name + " (nothing to attack) at " + hit.distance.ToString("F1", CultureInfo.InvariantCulture) +
                            " m");
            }
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollOrderTarget.Judge:231", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.Judge:231", RuleLog.StatusSeconds,
                $"TrollOrderTarget.Judge: returns {done} - inputs (col={col}, ch={ch}, " +
                $"distance={hit.distance})");
        }

        return done;
    }

    // A creature hit: the creature when it is a wild one to attack, else null (dead, a player or tamed: ignored).
    private static Character Creature(Character ch, Collider col, float distance)
    {
        Character target = null;
        if (ch.IsDead() || ch.IsPlayer() || ch.IsTamed())
        {
            string ignoredWhy = ch.IsPlayer() ? "a player" : "tamed";
            if (ch.IsDead())
            {
                ignoredWhy = "dead";
            }

            TrollOrders._lastRay += "first hit " + ch.name + " at " + distance.ToString("F1", CultureInfo.InvariantCulture) + " m ignored (" +
                                    ignoredWhy + ")";
        }
        else
        {
            TrollOrders._lastRay += "hit creature " + ch.name + " (" + col.name + ") at " + distance.ToString("F1", CultureInfo.InvariantCulture) +
                                    " m";
            ModLog.Info(TrollOrders.KeyLog + ch.name + " at " + distance.ToString("F1", CultureInfo.InvariantCulture) + " m");
            target = ch;
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollOrderTarget.Creature:257", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.Creature:257", RuleLog.StatusSeconds,
                $"TrollOrderTarget.Creature: returns {target} - inputs (ch={ch}, distance={distance})");
        }

        return target;
    }

    // A tree, log, rock, destructible or (D-124) fortress wall: something the troll can farm or break.
    private static bool IsSource(GameObject g)
    {
        bool source = g != null && (g.GetComponent<TreeBase>() != null || g.GetComponent<TreeLog>() != null ||
                                    g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null ||
                                    g.GetComponent<Destructible>() != null || TrollWalls.IsWall(g));
        if (RuleLog.IsOn() && RuleLog.Due("TrollOrderTarget.IsSource:271", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.IsSource:271", RuleLog.StatusSeconds,
                $"TrollOrderTarget.IsSource: returns {source} - inputs (g={g})");
        }

        return source;
    }

    internal static string Name(GameObject g)
    {
        if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.Name", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Name", RuleLog.StatusSeconds, $"KeyRecord.Name(g={g})");
        }

        // D-214 (user 2026-11-10): the game's own names first (ore deposits, pieces), else the prefab turned into
        // English words - never the raw prefab
        string name = HoverName(g) ?? GameName(g) ?? ReadableName.FromPrefab(Utils.GetPrefabName(g));
        if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.Name:289", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Name:289", RuleLog.StatusSeconds, $"KeyRecord.Name: returns {name}");
        }

        return name;
    }

    // The text of the object's hover text; null when it has none.
    private static string HoverName(GameObject g)
    {
        HoverText h = g.GetComponent<HoverText>();
        string name = h != null && !string.IsNullOrEmpty(h.m_text) ? h.m_text : null;
        if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.HoverName:302", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.HoverName:302", RuleLog.StatusSeconds,
                $"KeyRecord.HoverName: returns {name} - inputs (g={g})");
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
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn() && RuleLog.Due("KeyRecord.GameName:330", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.GameName:330", RuleLog.StatusSeconds,
                $"KeyRecord.GameName: returns {name} - inputs (g={g})");
        }

        return name;
    }
}
