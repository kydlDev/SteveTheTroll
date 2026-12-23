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
        if (RuleLog.Due("KeyRecord.Nearest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Nearest", RuleLog.StatusSeconds, $"KeyRecord.Nearest(p={p})");
        }

        Character best = null;
        float bestD = TrollOrders.OrderRange;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (!TrollIs.TamedBy(c, p.GetPlayerID()) || TrollRiding.Is(c))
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
        if (RuleLog.Due("KeyRecord.Nearest:49", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Nearest:49", RuleLog.StatusSeconds, $"KeyRecord.Nearest: returns {nearest}");
        }

        return nearest;
    }

    /// Test seam: what the attack key would act on right now (real camera position and forward, same mask and rules).
    /// Expected outcome: the name of the creature or source under the crosshair, "" for nothing.
    internal static string Aimed(Player p)
    {
        if (RuleLog.Due("KeyRecord.Aimed", RuleLog.StatusSeconds))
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

            if (RuleLog.Due("KeyRecord.Aimed:79", RuleLog.StatusSeconds))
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

        if (RuleLog.Due("TrollOrderTarget.Look:114", RuleLog.StatusSeconds))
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

        if (RuleLog.Due("TrollOrderTarget.AimDir:139", RuleLog.StatusSeconds))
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

        if (RuleLog.Due("TrollOrderTarget.NearestPart:166", RuleLog.StatusSeconds))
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
            TrollOrders._lastRay += "nothing hit within " + TrollOrders.RayMetres.ToString("F0",
                CultureInfo.InvariantCulture) + " m";
        }

        if (RuleLog.Due("TrollOrderTarget.RayLook:192", RuleLog.StatusSeconds))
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
            found = OrderTargetKind.Creature(ch, col, hit.distance);
        }
        else if (done)
        {
            ZNetView view = col.GetComponentInParent<ZNetView>();
            GameObject g = view != null ? view.gameObject : null;
            if (OrderTargetKind.IsSource(g))
            {
                source = g;
                TrollOrders._lastRay += "hit source " + g.name + " at "
                    + hit.distance.ToString("F1", CultureInfo.InvariantCulture) + " m";
                ModLog.Info(TrollOrders.KeyLog + g.name + " (" + FarmTiers.KindOf(g) + ") at " +
                            hit.distance.ToString("F1", CultureInfo.InvariantCulture) + " m");
            }
            else
            {
                TrollOrders._lastRay += "hit " + col.name + " of " + col.transform.root.name + " at " +
                                        hit.distance.ToString("F1", CultureInfo.InvariantCulture)
                                            + " m (nothing to attack)";
                ModLog.Info(TrollOrders.KeyLog + col.name + " (nothing to attack) at "
                    + hit.distance.ToString("F1", CultureInfo.InvariantCulture) +
                            " m");
            }
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.Due("TrollOrderTarget.Judge:231", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollOrderTarget.Judge:231", RuleLog.StatusSeconds,
                $"TrollOrderTarget.Judge: returns {done} - inputs (col={col}, ch={ch}, distance={hit.distance})");
        }

        return done;
    }

}
