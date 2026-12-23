// RideInteract.cs - T-213: the alternative interact key (Shift + E) on a tamed troll mounts it when the ...

using SteveTheTroll.Presentation.Notifications;
using System;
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
    /// A troll, while the trolls of the mod are on.
    private static bool IsTroll(Tameable tameable)
    {
        bool troll = ModSettings.TrollsOn && TrollTaming.IsTroll(tameable);
        if (RuleLog.Due("RideInteract.IsTroll", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.IsTroll", RuleLog.StatusSeconds,
                $"RideInteract.IsTroll: returns {troll} for {tameable}");
        }

        return troll;
    }

    /// What the alt key would do on this troll for this player (RideRules.Decide with the game's facts).
    internal static MountVerdict VerdictFor(Tameable t, Player p)
    {
        if (RuleLog.Due("RideInteract.VerdictFor", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.VerdictFor", RuleLog.StatusSeconds, $"RideInteract.VerdictFor(t={t}, p={p})");
        }

        Character c = t.GetComponent<Character>();
        if (c == null)
        {
            const MountVerdict notRideable = MountVerdict.NotRideable;
            if (RuleLog.Due("RideInteract.VerdictFor:37", RuleLog.StatusSeconds))
            {
                RuleLog.Every("RideInteract.VerdictFor:37", RuleLog.StatusSeconds,
                    $"RideInteract.VerdictFor: returns {notRideable}");
            }

            return notRideable;
        }

        long rider = RideSession.RiderOf(c);
        bool other = rider != 0L && rider != p.GetPlayerID();
        MountVerdict decide = RideRules.Decide(true, RideItem.InInventory(p),
            new TrollRideState(t.IsTamed(), true, c.IsDead(), other), RideSession.RidingId(), c.GetInstanceID());
        if (RuleLog.Due("RideInteract.VerdictFor:52", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.VerdictFor:52", RuleLog.StatusSeconds,
                $"RideInteract.VerdictFor: returns {decide}");
        }

        return decide;
    }

    /// Tameable.Interact prefix. Expected outcome: false (the game's own handling skipped) only when the key mounted,
    /// dismounted or is blocked by another ride.
    internal static bool Prefix(Tameable __instance, Humanoid user, bool hold, bool alt, ref bool __result)
    {
        var p = user as Player;
        bool me = p != null && p == Player.m_localPlayer;
        bool ours = alt && !hold && me && IsTroll(__instance);
        bool runOriginal = !ours || Ride(__instance, p, ref __result);
        if (RuleLog.Due("RideInteract.Prefix:71", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.Prefix:71", RuleLog.StatusSeconds,
                $"RideInteract.Prefix: returns {runOriginal} - inputs (__instance={__instance}, " +
                $"user={user}, hold={hold}, alt={alt}, __result={__result})");
        }

        return runOriginal;
    }

    // The alt key on an own troll: mounts, dismounts or does nothing while riding another. Expected outcome: true when
    // the game's own interaction must run.
    private static bool Ride(Tameable __instance, Player p, ref bool __result)
    {
        MountVerdict v = VerdictFor(__instance, p);
        ModLog.Verbose($"RideInteract: alt key on {__instance.name} -> {v}");
        Character c = __instance.GetComponent<Character>();
        bool pass = false;
        switch (v)
        {
            case MountVerdict.Mount:
                __result = RideSession.Mount(p, c);
                break;
            case MountVerdict.Dismount:
                __result = RideSession.End(p, EndReason.PlayerDismounted);
                break;
            case MountVerdict.RidingAnother:
                __result = false;
                break;
            default:
                pass = true;
                break;
        }

        if (RuleLog.Due("RideInteract.Ride:104", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.Ride:104", RuleLog.StatusSeconds,
                $"RideInteract.Ride: returns {pass} - verdict {v} - inputs (__instance={__instance}, " +
                $"p={p})");
        }

        return pass;
    }

    /// Tameable.GetHoverText postfix: the rename line gives way to the ride line when the key would mount / dismount.
    internal static void Hover(Tameable __instance, ref string __result)
    {
        if (RuleLog.Due("RideInteract.Hover", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.Hover", RuleLog.StatusSeconds, $"RideInteract.Hover(__instance={__instance}, __result={__result})");
        }

        Player p = Player.m_localPlayer;
        bool tamed = IsTroll(__instance) && __instance.IsTamed();
        bool applies = tamed && p != null && !string.IsNullOrEmpty(__result);
        MountVerdict v = applies ? VerdictFor(__instance, p) : default;
        bool shown = applies && RideRules.PromptVisible(v);
        if (shown)
        {
            __result = WithRideLine(__result, v);
        }

        if (RuleLog.Due("RideInteract.Hover:156", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.Hover:156", RuleLog.StatusSeconds,
                $"RideInteract.Hover: shown {shown} - inputs (__instance={__instance}, " +
                $"__result={__result})");
        }
    }

    // The hover text with the ride line: it replaces the rename line, or is added at the end.
    private static string WithRideLine(string text, MountVerdict v)
    {
        string key = GameText.Of("[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] ");
        string line = key + (v == MountVerdict.Mount ? "Ride" : "Get off");
        string rename = GameText.Of("$hud_rename");
        string[] lines = text.Split('\n');
        int at = rename.Length > 0 ? Array.FindIndex(lines, l => l.Contains(rename)) : -1;
        string result;
        if (at >= 0)
        {
            lines[at] = line;
            result = string.Join("\n", lines);
        }
        else
        {
            result = text + $"\n{line}";
        }

        if (RuleLog.Due("RideInteract.WithRideLine:156", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideInteract.WithRideLine:156", RuleLog.StatusSeconds,
                $"RideInteract.WithRideLine: returns {result}");
        }

        return result;
    }
}
