using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Application;
using SteveTheTroll.Features.Trolls.Recovery.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Execution;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using UnityEngine;
using SteveTheTroll.Core;
namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

/// <summary>Keys of the places a troll gave up on (split out of TrollRecovery, release gate G04).</summary>
internal static class RecoveryKeys
{
    /// The resource is blacklisted for this troll (farm search skips it). Expected outcome: false for a resource the troll never failed on.
    internal static bool IsBlacklisted(Character troll, GameObject resource)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.IsBlacklisted", 2d)) ModLog.Every("RecoveryKeys.IsBlacklisted", 2d, $"RecoveryKeys.IsBlacklisted(troll={troll}, resource={resource})");
        if (troll == null || resource == null || TrollRecovery.Book.Count == 0)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.IsBlacklisted:140", 2d)) ModLog.Every("RecoveryKeys.IsBlacklisted:140", 2d, $"RecoveryKeys.IsBlacklisted: returns false (line 140) - inputs (troll={troll}, resource={resource})"); return false; }
        }

        long a, b;
        KeyOf(resource, out a, out b);
        { var returnedAt145 = TrollRecovery.Book.IsBlacklisted(TrollRegistry.IdOf(troll), a, b, Time.time); if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.IsBlacklisted:145", 2d)) ModLog.Every("RecoveryKeys.IsBlacklisted:145", 2d, $"RecoveryKeys.IsBlacklisted: returns {returnedAt145} (line 145)"); return returnedAt145; }
    }

    /// The network identity of a resource (its ZDO id), never its prefab: failing on one beech tree must not block the next one. Objects without a ZDO use their instance id.
    internal static void KeyOf(GameObject g, out long a, out long b)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOf", 2d)) ModLog.Every("RecoveryKeys.KeyOf", 2d, $"RecoveryKeys.KeyOf(g={g})");
        ZNetView v = g != null ? g.GetComponentInParent<ZNetView>() : null;
        ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
        if (z != null)
        {
            a = z.m_uid.UserID;
            b = z.m_uid.ID;
            { if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOf:158", 2d)) ModLog.Every("RecoveryKeys.KeyOf:158", 2d, $"RecoveryKeys.KeyOf: returns (line 158) - inputs (g={g})"); return; }
        }

        a = -1L;
        b = g != null ? g.GetInstanceID() : 0L;
    }

    /// A far place (no object yet): kind -3, 10 m cell.
    internal static void KeyOfPlace(Vector3 p, out long a, out long b)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOfPlace", 2d)) ModLog.Every("RecoveryKeys.KeyOfPlace", 2d, $"RecoveryKeys.KeyOfPlace(p={p})");
        a = -3L;
        b = Mathf.RoundToInt(p.x / 10f) * 100000L + Mathf.RoundToInt(p.z / 10f);
    }

    /// The hub: kind -2, 10 m cell. A hub is never abandoned.
    internal static void KeyOfHub(Vector3 p, out long a, out long b)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOfHub", 2d)) ModLog.Every("RecoveryKeys.KeyOfHub", 2d, $"RecoveryKeys.KeyOfHub(p={p})");
        a = -2L;
        b = Mathf.RoundToInt(p.x / 10f) * 100000L + Mathf.RoundToInt(p.z / 10f);
    }
}
