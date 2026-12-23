// TrollGuard.Query.cs - Part 2 of TrollGuard (split out so the class stays under the size limit): reading and ...

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     Part 2 of TrollGuard (split out so the class stays under the size limit): reading and clearing the forced
///     target.
/// </summary>
internal static partial class TrollGuard
{
    internal static bool Forget(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.Forget", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.Forget", RuleLog.StatusSeconds, $"TrollGuard.Forget(troll={troll})");
        }

        bool forget = troll != null && Forced.Remove(troll.GetInstanceID());
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.Forget:14", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.Forget:14", RuleLog.StatusSeconds, $"TrollGuard.Forget: returns {forget}");
        }

        return forget;
    }

    /// D-084: the game AI's target is cleared (the troll keeps farming). Expected outcome: whether it had one.
    internal static bool ClearTarget(MonsterAI ai)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ClearTarget", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.ClearTarget", RuleLog.StatusSeconds, $"TrollGuard.ClearTarget(ai={ai})");
        }

        if (ai == null || Target(ai) == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ClearTarget:23", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollGuard.ClearTarget:23", RuleLog.StatusSeconds,
                    $"TrollGuard.ClearTarget: returns false - inputs (ai={ai})");
            }

            return false;
        }

        Target(ai) = null;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ClearTarget:27", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.ClearTarget:27", RuleLog.StatusSeconds,
                $"TrollGuard.ClearTarget: returns true - inputs (ai={ai})");
        }

        return true;
    }

    /// The name of the forced target ("" = none). Only TrollGuard (a creature that hunts the owner) and an order
    /// (attack key / hit) set one - the game's own AI never does.
    internal static string ForcedName(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ForcedName", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.ForcedName", RuleLog.StatusSeconds, $"TrollGuard.ForcedName(troll={troll})");
        }

        Character f;
        // the prefab name, as stt.targetOf reports it (f.name is "Greydwarf(Clone)")
        string forcedName = troll != null && Forced.TryGetValue(troll.GetInstanceID(), out f) && f != null
            ? Utils.GetPrefabName(f.gameObject)
            : "";
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ForcedName:35", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.ForcedName:35", RuleLog.StatusSeconds,
                $"TrollGuard.ForcedName: returns {forcedName}");
        }

        return forcedName;
    }

    /// D-176 (diagnostics): what the troll holds now - the game AI's target, the forced target and the running chase,
    /// side by side (a lost target shows which part lost it).
    internal static string Describe(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.Describe", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.Describe", RuleLog.StatusSeconds, $"TrollGuard.Describe(troll={troll})");
        }

        MonsterAI ai = troll != null ? troll.GetComponent<MonsterAI>() : null;
        Character ait = ai != null ? Target(ai) : null;
        Character f2 = null;
        if (troll != null)
        {
            Forced.TryGetValue(troll.GetInstanceID(), out f2);
        }

        TrollChase chase = troll != null ? troll.GetComponent<TrollChase>() : null;
        return "AI target " + (ait != null ? ait.name : "none") + ", forced target " + (f2 != null ? f2.name : "none") +
               ", chase " +
               (chase != null && chase.Target != null
                   ? chase.Target.name + " (" + chase.Swings + " swing(s))"
                   : "none") + ", farmer " +
               (troll != null && troll.GetComponent<TrollFarmer>() != null);
    }

    /// D-084: the troll has a forced target from the player's defence (TrollDefend / the attack key). Expected outcome:
    /// true when it has one.
    internal static bool HasForced(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.HasForced", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.HasForced", RuleLog.StatusSeconds, $"TrollGuard.HasForced(troll={troll})");
        }

        Character t;
        bool hasForced = troll != null && Forced.TryGetValue(troll.GetInstanceID(), out t) && t != null &&
                         !t.IsDead();
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.HasForced:61", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollGuard.HasForced:61", RuleLog.StatusSeconds, $"TrollGuard.HasForced: returns {hasForced}");
        }

        return hasForced;
    }
}
