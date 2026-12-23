// TrollGuard.Diagnose.cs - The diagnosis half of TrollGuard (D-180): why the creatures after the owner are not ...

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     The diagnosis half of TrollGuard (D-180): why the creatures after the owner are not this troll's fight, logged
///     once every 5 s per troll.
/// </summary>
internal static partial class TrollGuard
{
    private const int MostRemembered = 100;

    private static readonly Dictionary<int, float> NotTakenLog = new();

    /// D-180 (fix12 chase-push-through: 2 creatures went for the player, the guard took on none, and nothing said why):
    /// once every 5 s per troll, why the creatures after the owner are not this troll's fight - the troll's distance to
    /// the owner against DefendRange and the nearest creature's distance to the troll and to the owner.
    private static void NotTaken(Character troll, Player owner, bool ownerNear, bool defends, float range,
        Vector3 trollPos, Vector3 ownerPos)
    {
        if (Hunters.Count == 0)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.NotTaken:317", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollGuard.NotTaken:317", RuleLog.StatusSeconds,
                    $"TrollGuard.NotTaken: returns - inputs (troll={troll}, owner={owner}, " +
                    $"ownerNear={ownerNear}, defends={defends}, range={range}, trollPos={trollPos}, " +
                    $"ownerPos={ownerPos})");
            }

            return;
        }

        int id = troll.GetInstanceID();
        float next;
        if (NotTakenLog.TryGetValue(id, out next) && Time.time < next)
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollGuard.NotTaken:324", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollGuard.NotTaken:324", RuleLog.StatusSeconds,
                    $"TrollGuard.NotTaken: returns - inputs (troll={troll}, owner={owner}, " +
                    $"ownerNear={ownerNear}, defends={defends}, range={range}, trollPos={trollPos}, " +
                    $"ownerPos={ownerPos})");
            }

            return;
        }

        NotTakenLog[id] = Time.time + LogPause;
        if (NotTakenLog.Count > MostRemembered)
        {
            NotTakenLog.Clear();
        }

        Character near = null;
        float best = float.MaxValue;
        foreach (Character m in Hunters)
        {
            if (m != null && Vector3.Distance(m.transform.position, trollPos) < best)
            {
                best = Vector3.Distance(m.transform.position, trollPos);
                near = m;
            }
        }

        ModLog.Info("TrollGuard: " + TrollTaming.Tag(troll) + " does not take on " + Hunters.Count +
                    " creature(s) after " + owner.GetPlayerName() + " - troll " +
                    Vector3.Distance(trollPos, ownerPos).ToString("F1", CultureInfo.InvariantCulture) + " m from the owner (defend range " +
                    range.ToString("F0", CultureInfo.InvariantCulture) + ", near " + ownerNear + "), defends " + defends +
                    (near != null
                        ? ", nearest " + near.name + " " + best.ToString("F1", CultureInfo.InvariantCulture) + " m from the troll and " +
                          Vector3.Distance(near.transform.position, ownerPos).ToString("F1", CultureInfo.InvariantCulture) +
                          " m from the owner (guard range " + ModSettings.GuardOwnerRange.Value.ToString("F0", CultureInfo.InvariantCulture) +
                          ", keep range " + KeepRange.ToString("F0", CultureInfo.InvariantCulture) + ")"
                        : ""));
    }
}
