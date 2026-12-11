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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.Forget", 2d))
        {
            ModLog.Every("TrollGuard.Forget", 2d, $"TrollGuard.Forget(troll={troll})");
        }

        {
            bool forget = troll != null && Forced.Remove(troll.GetInstanceID());
            if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.Forget:14", 2d))
            {
                ModLog.Every("TrollGuard.Forget:14", 2d, $"TrollGuard.Forget: returns {forget} (line 14)");
            }

            return forget;
        }
    }

    /// D-084: the game AI's target is cleared (the troll keeps farming). Expected outcome: whether it had one.
    internal static bool ClearTarget(MonsterAI ai)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ClearTarget", 2d))
        {
            ModLog.Every("TrollGuard.ClearTarget", 2d, $"TrollGuard.ClearTarget(ai={ai})");
        }

        if (ai == null || Target(ai) == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ClearTarget:23", 2d))
                {
                    ModLog.Every("TrollGuard.ClearTarget:23", 2d,
                        $"TrollGuard.ClearTarget: returns false (line 23) - inputs (ai={ai})");
                }

                return false;
            }
        }

        Target(ai) = null;
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ClearTarget:27", 2d))
            {
                ModLog.Every("TrollGuard.ClearTarget:27", 2d,
                    $"TrollGuard.ClearTarget: returns true (line 27) - inputs (ai={ai})");
            }

            return true;
        }
    }

    /// The name of the forced target ("" = none). Only TrollGuard (a creature that hunts the owner) and an order
    /// (attack key / hit) set one - the game's own AI never does.
    internal static string ForcedName(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ForcedName", 2d))
        {
            ModLog.Every("TrollGuard.ForcedName", 2d, $"TrollGuard.ForcedName(troll={troll})");
        }

        Character f;
        {
            string forcedName = troll != null && Forced.TryGetValue(troll.GetInstanceID(), out f) && f != null
                ? Utils.GetPrefabName(f.gameObject)
                : "";
            if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.ForcedName:35", 2d))
            {
                ModLog.Every("TrollGuard.ForcedName:35", 2d,
                    $"TrollGuard.ForcedName: returns {forcedName} (line 35)");
            }

            return forcedName;
        } // the prefab name, as stt.targetOf reports it (f.name is "Greydwarf(Clone)")
    }

    /// D-176 (diagnostics): what the troll holds now - the game AI's target, the forced target and the running chase,
    /// side by side (a lost target shows which part lost it).
    internal static string Describe(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.Describe", 2d))
        {
            ModLog.Every("TrollGuard.Describe", 2d, $"TrollGuard.Describe(troll={troll})");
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
        if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.HasForced", 2d))
        {
            ModLog.Every("TrollGuard.HasForced", 2d, $"TrollGuard.HasForced(troll={troll})");
        }

        Character t;
        {
            bool hasForced = troll != null && Forced.TryGetValue(troll.GetInstanceID(), out t) && t != null &&
                             !t.IsDead();
            if (RuleLog.IsOn() && ModLog.IsDue("TrollGuard.HasForced:61", 2d))
            {
                ModLog.Every("TrollGuard.HasForced:61", 2d, $"TrollGuard.HasForced: returns {hasForced} (line 61)");
            }

            return hasForced;
        }
    }
}
