// OrderTargetKind.cs - What the thing the player points at is and what it is called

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

/// <summary>What the thing the player points at is and what it is called.</summary>
internal static class OrderTargetKind
{
    // A creature hit: the creature when it is a wild one to attack, else null (dead, a player or tamed: ignored).
    internal static Character Creature(Character ch, Collider col, float distance)
    {
        Character target = null;
        if (ch.IsDead() || ch.IsPlayer() || ch.IsTamed())
        {
            string ignoredWhy = ch.IsPlayer() ? "a player" : "tamed";
            if (ch.IsDead())
            {
                ignoredWhy = "dead";
            }

            TrollOrders._lastRay += "first hit " + ch.name + " at "
                + distance.ToString("F1", CultureInfo.InvariantCulture) + " m ignored (" +
                                    ignoredWhy + ")";
        }
        else
        {
            TrollOrders._lastRay += "hit creature " + ch.name + " (" + col.name + ") at "
                + distance.ToString("F1", CultureInfo.InvariantCulture) +
                                    " m";
            ModLog.Info(TrollOrders.KeyLog + ch.name + " at " + distance.ToString("F1", CultureInfo.InvariantCulture)
                + " m");
            target = ch;
        }

        if (RuleLog.Due("OrderTargetKind.Creature:257", RuleLog.StatusSeconds))
        {
            RuleLog.Every("OrderTargetKind.Creature:257", RuleLog.StatusSeconds,
                $"OrderTargetKind.Creature: returns {target} - inputs (ch={ch}, distance={distance})");
        }

        return target;
    }

    // A tree, log, rock, destructible or (D-124) fortress wall: something the troll can farm or break.
    internal static bool IsSource(GameObject g)
    {
        bool tree = g != null && (g.GetComponent<TreeBase>() != null || g.GetComponent<TreeLog>() != null);
        bool rock = g != null && (g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null);
        bool breakable = g != null && (g.GetComponent<Destructible>() != null || TrollWalls.IsWall(g));
        bool source = tree || rock || breakable;
        if (RuleLog.Due("OrderTargetKind.IsSource:271", RuleLog.StatusSeconds))
        {
            RuleLog.Every("OrderTargetKind.IsSource:271", RuleLog.StatusSeconds,
                $"OrderTargetKind.IsSource: returns {source} - inputs (g={g})");
        }

        return source;
    }

    internal static string Name(GameObject g)
    {
        if (RuleLog.Due("KeyRecord.Name", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Name", RuleLog.StatusSeconds, $"KeyRecord.Name(g={g})");
        }

        // D-214 (user 2026-11-10): the game's own names first (ore deposits, pieces), else the prefab turned into
        // English words - never the raw prefab
        string name = HoverName(g) ?? GameName(g) ?? ReadableName.FromPrefab(Utils.GetPrefabName(g));
        if (RuleLog.Due("KeyRecord.Name:289", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.Name:289", RuleLog.StatusSeconds, $"KeyRecord.Name: returns {name}");
        }

        return name;
    }

    // The text of the object's hover text; null when it has none.
    internal static string HoverName(GameObject g)
    {
        HoverText h = g.GetComponent<HoverText>();
        string name = h != null && !string.IsNullOrEmpty(h.m_text) ? h.m_text : null;
        if (RuleLog.Due("KeyRecord.HoverName:302", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.HoverName:302", RuleLog.StatusSeconds,
                $"KeyRecord.HoverName: returns {name} - inputs (g={g})");
        }

        return name;
    }

    // The game's own name of an ore deposit or a piece; null when the object is neither.
    internal static string GameName(GameObject g)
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

        if (RuleLog.Due("KeyRecord.GameName:330", RuleLog.StatusSeconds))
        {
            RuleLog.Every("KeyRecord.GameName:330", RuleLog.StatusSeconds,
                $"KeyRecord.GameName: returns {name} - inputs (g={g})");
        }

        return name;
    }
}
