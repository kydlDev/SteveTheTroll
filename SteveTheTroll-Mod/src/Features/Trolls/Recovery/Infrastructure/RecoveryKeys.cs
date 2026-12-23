// RecoveryKeys.cs - Keys of the places a troll gave up on (split out of TrollRecovery, release gate G04)

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Recovery.Infrastructure;

/// <summary>Keys of the places a troll gave up on (split out of TrollRecovery, release gate G04).</summary>
internal static class RecoveryKeys
{
    /// The first half of the key of the hub, and of a far place without an object.
    internal const long HubKind = -2L;

    internal const long PlaceKind = -3L;
    private const long CellsPerRow = 100000L;

    private const float CellMetres = 10f;

    /// The resource is blacklisted for this troll (farm search skips it). Expected outcome: false for a resource the
    /// troll never failed on.
    internal static bool IsBlacklisted(Character troll, GameObject resource)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.IsBlacklisted", RuleLog.StatusSeconds))
        {
            ModLog.Every("RecoveryKeys.IsBlacklisted", RuleLog.StatusSeconds,
                $"RecoveryKeys.IsBlacklisted(troll={troll}, resource={resource})");
        }

        if (troll == null || resource == null || TrollRecovery.Book.Count == 0)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.IsBlacklisted:140", RuleLog.StatusSeconds))
            {
                ModLog.Every("RecoveryKeys.IsBlacklisted:140", RuleLog.StatusSeconds,
                    $"RecoveryKeys.IsBlacklisted: returns false - inputs (troll={troll}, " +
                    $"resource={resource})");
            }

            return false;
        }

        long a;
        long b;
        KeyOf(resource, out a, out b);
        bool isBlacklisted = TrollRecovery.Book.IsBlacklisted(TrollRegistry.IdOf(troll), a, b, Time.time);
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.IsBlacklisted:145", RuleLog.StatusSeconds))
        {
            ModLog.Every("RecoveryKeys.IsBlacklisted:145", RuleLog.StatusSeconds,
                $"RecoveryKeys.IsBlacklisted: returns {isBlacklisted}");
        }

        return isBlacklisted;
    }

    /// The network identity of a resource (its ZDO id), never its prefab: failing on one beech tree must not block the
    /// next one. Objects without a ZDO use their instance id.
    internal static void KeyOf(GameObject g, out long a, out long b)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOf", RuleLog.StatusSeconds))
        {
            ModLog.Every("RecoveryKeys.KeyOf", RuleLog.StatusSeconds, $"RecoveryKeys.KeyOf(g={g})");
        }

        ZNetView v = g != null ? g.GetComponentInParent<ZNetView>() : null;
        ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
        if (z != null)
        {
            a = z.m_uid.UserID;
            b = z.m_uid.ID;
            if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOf:158", RuleLog.StatusSeconds))
            {
                ModLog.Every("RecoveryKeys.KeyOf:158", RuleLog.StatusSeconds,
                    $"RecoveryKeys.KeyOf: returns - inputs (g={g})");
            }

            return;
        }

        a = -1L;
        b = g != null ? g.GetInstanceID() : 0L;
    }

    /// A far place (no object yet): kind -3, 10 m cell.
    internal static void KeyOfPlace(Vector3 p, out long a, out long b)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOfPlace", RuleLog.StatusSeconds))
        {
            ModLog.Every("RecoveryKeys.KeyOfPlace", RuleLog.StatusSeconds, $"RecoveryKeys.KeyOfPlace(p={p})");
        }

        a = PlaceKind;
        b = Mathf.RoundToInt(p.x / CellMetres) * CellsPerRow + Mathf.RoundToInt(p.z / CellMetres);
    }

    /// The hub: kind -2, 10 m cell. A hub is never abandoned.
    internal static void KeyOfHub(Vector3 p, out long a, out long b)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RecoveryKeys.KeyOfHub", RuleLog.StatusSeconds))
        {
            ModLog.Every("RecoveryKeys.KeyOfHub", RuleLog.StatusSeconds, $"RecoveryKeys.KeyOfHub(p={p})");
        }

        a = HubKind;
        b = Mathf.RoundToInt(p.x / CellMetres) * CellsPerRow + Mathf.RoundToInt(p.z / CellMetres);
    }
}
