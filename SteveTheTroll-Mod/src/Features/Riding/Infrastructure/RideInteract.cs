using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     T-213: the alternative interact key (Shift + E) on a tamed troll mounts it when the halter is in the inventory,
///     and dismounts when already riding it. In every other case the key does what it did before (rename), except while
///     riding another troll (nothing). Hover prompt: shown only when the key would mount / dismount.
/// </summary>
// Harmony hooks: src/Integrations/Harmony/RidingPatches.cs (MIGRATION_DECISIONS A5)
internal static class RideInteract
{
    /// What the alt key would do on this troll for this player (RideRules.Decide with the game's facts).
    internal static MountVerdict VerdictFor(Tameable t, Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.VerdictFor", 2d))
        {
            ModLog.Every("RideInteract.VerdictFor", 2d, $"RideInteract.VerdictFor(t={t}, p={p})");
        }

        Character c = t.GetComponent<Character>();
        if (c == null)
        {
            {
                MountVerdict notRideable = MountVerdict.NotRideable;
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.VerdictFor:24", 2d))
                {
                    ModLog.Every("RideInteract.VerdictFor:24", 2d,
                        $"RideInteract.VerdictFor: returns {notRideable} (line 24)");
                }

                return notRideable;
            }
        }

        long rider = RideSession.RiderOf(c);
        bool other = rider != 0L && rider != p.GetPlayerID();
        {
            MountVerdict decide = RideRules.Decide(true, RideItem.InInventory(p),
                new TrollRideState(t.IsTamed(), true, c.IsDead(), other), RideSession.RidingId(), c.GetInstanceID());
            if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.VerdictFor:29", 2d))
            {
                ModLog.Every("RideInteract.VerdictFor:29", 2d,
                    $"RideInteract.VerdictFor: returns {decide} (line 29)");
            }

            return decide;
        }
    }

    /// Tameable.Interact prefix. Expected outcome: false (the game's own handling skipped) only when the key mounted,
    /// dismounted or is blocked by another ride.
    internal static bool Prefix(Tameable __instance, Humanoid user, bool hold, bool alt, ref bool __result)
    {
        if (!alt || hold || !ModSettings.TrollsOn || !TrollTaming.IsTroll(__instance))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Prefix:37", 2d))
                {
                    ModLog.Every("RideInteract.Prefix:37", 2d,
                        $"RideInteract.Prefix: returns true (line 37) - inputs (__instance={__instance}, " +
                        $"user={user}, hold={hold}, alt={alt}, __result={__result})");
                }

                return true;
            }
        }

        var p = user as Player;
        if (p == null || p != Player.m_localPlayer)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Prefix:43", 2d))
                {
                    ModLog.Every("RideInteract.Prefix:43", 2d,
                        $"RideInteract.Prefix: returns true (line 43) - inputs (__instance={__instance}, " +
                        $"user={user}, hold={hold}, alt={alt}, __result={__result})");
                }

                return true;
            }
        }

        MountVerdict v = VerdictFor(__instance, p);
        ModLog.Verbose($"RideInteract: alt key on {__instance.name} -> {v}");
        Character c = __instance.GetComponent<Character>();
        switch (v)
        {
            case MountVerdict.Mount:
            {
                __result = RideSession.Mount(p, c);
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Prefix:53", 2d))
                {
                    ModLog.Every("RideInteract.Prefix:53", 2d,
                        $"RideInteract.Prefix: returns false (line 53) - inputs (__instance={__instance}, " +
                        $"user={user}, hold={hold}, alt={alt}, __result={__result})");
                }

                return false;
            }
            case MountVerdict.Dismount:
            {
                __result = RideSession.End(p, EndReason.PlayerDismounted);
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Prefix:56", 2d))
                {
                    ModLog.Every("RideInteract.Prefix:56", 2d,
                        $"RideInteract.Prefix: returns false (line 56) - inputs (__instance={__instance}, " +
                        $"user={user}, hold={hold}, alt={alt}, __result={__result})");
                }

                return false;
            }
            case MountVerdict.RidingAnother:
            {
                __result = false;
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Prefix:59", 2d))
                {
                    ModLog.Every("RideInteract.Prefix:59", 2d,
                        $"RideInteract.Prefix: returns false (line 59) - inputs (__instance={__instance}, " +
                        $"user={user}, hold={hold}, alt={alt}, __result={__result})");
                }

                return false;
            }
            default:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Prefix:61", 2d))
                {
                    ModLog.Every("RideInteract.Prefix:61", 2d,
                        $"RideInteract.Prefix: returns true (line 61) - inputs (__instance={__instance}, " +
                        $"user={user}, hold={hold}, alt={alt}, __result={__result})");
                }

                return true;
            }
        }
    }

    /// Tameable.GetHoverText postfix: the rename line gives way to the ride line when the key would mount / dismount.
    internal static void Hover(Tameable __instance, ref string __result)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Hover", 2d))
        {
            ModLog.Every("RideInteract.Hover", 2d, $"RideInteract.Hover(__instance={__instance}, __result={__result})");
        }

        Player p = Player.m_localPlayer;
        if (p == null || string.IsNullOrEmpty(__result) || !ModSettings.TrollsOn || !TrollTaming.IsTroll(__instance) ||
            !__instance.IsTamed())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Hover:72", 2d))
                {
                    ModLog.Every("RideInteract.Hover:72", 2d,
                        $"RideInteract.Hover: returns (line 72) - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return;
            }
        }

        MountVerdict v = VerdictFor(__instance, p);
        if (!RideRules.PromptVisible(v))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Hover:78", 2d))
                {
                    ModLog.Every("RideInteract.Hover:78", 2d,
                        $"RideInteract.Hover: returns (line 78) - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return;
            }
        }

        string key = Localization.instance.Localize("[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] ");
        string line = key + (v == MountVerdict.Mount ? "Ride" : "Get off");
        string rename = Localization.instance.Localize("$hud_rename");
        string[] lines = __result.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (rename.Length > 0 && lines[i].Contains(rename))
            {
                lines[i] = line;
                __result = string.Join("\n", lines);
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("RideInteract.Hover:91", 2d))
                    {
                        ModLog.Every("RideInteract.Hover:91", 2d,
                            $"RideInteract.Hover: returns (line 91) - inputs (__instance={__instance}, " +
                            $"__result={__result})");
                    }

                    return;
                }
            }
        }

        __result += $"\n{line}";
    }
}
