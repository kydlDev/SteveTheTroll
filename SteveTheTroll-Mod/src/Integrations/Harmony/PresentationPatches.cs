// PresentationPatches.cs - MIGRATION_DECISIONS A5: every Harmony patch of the Presentation feature, declared ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Presentation.Notifications;

namespace SteveTheTroll.Integrations.Harmony;
// MIGRATION_DECISIONS A5: every Harmony patch of the Presentation feature, declared here; each one only forwards to the
// feature's own method (the logic stays in the feature). PatchAll in Plugin.Awake applies them; PatchTargetsTests
// checks the targets still exist in the game.

// TrollMessages.Command (Presentation/Notifications/TrollMessages.cs)
[HarmonyPatch(typeof(Tameable), "RPC_Command")]
internal static class TrollMessages_Command
{
    internal static void Prefix(Tameable __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_Command.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_Command.Prefix", RuleLog.StatusSeconds, $"TrollMessages_Command.Prefix(__instance={__instance})");
        }

        TrollMessages.Command.Prefix(__instance);
    }

    internal static void Finalizer(Tameable __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_Command.Finalizer", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_Command.Finalizer", RuleLog.StatusSeconds,
                $"TrollMessages_Command.Finalizer(__instance={__instance})");
        }

        TrollMessages.Command.Finalizer(__instance);
    }
}

// TrollMessages.Interact (Presentation/Notifications/TrollMessages.cs)
[HarmonyPatch(typeof(Tameable), nameof(Tameable.Interact))]
internal static class TrollMessages_Interact
{
    internal static void Prefix(Tameable __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_Interact.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_Interact.Prefix", RuleLog.StatusSeconds,
                $"TrollMessages_Interact.Prefix(__instance={__instance})");
        }

        TrollMessages.Interact.Prefix(__instance);
    }

    internal static void Finalizer(Tameable __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_Interact.Finalizer", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_Interact.Finalizer", RuleLog.StatusSeconds,
                $"TrollMessages_Interact.Finalizer(__instance={__instance})");
        }

        TrollMessages.Interact.Finalizer(__instance);
    }
}

// TrollMessages.Tame (Presentation/Notifications/TrollMessages.cs)
[HarmonyPatch(typeof(Tameable), "Tame")]
internal static class TrollMessages_Tame
{
    internal static void Prefix(Tameable __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_Tame.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_Tame.Prefix", RuleLog.StatusSeconds, $"TrollMessages_Tame.Prefix(__instance={__instance})");
        }

        TrollMessages.Tame.Prefix(__instance);
    }

    internal static void Finalizer(Tameable __instance)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_Tame.Finalizer", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_Tame.Finalizer", RuleLog.StatusSeconds, $"TrollMessages_Tame.Finalizer(__instance={__instance})");
        }

        TrollMessages.Tame.Finalizer(__instance);
    }
}

// TrollMessages.ToLeft (Presentation/Notifications/TrollMessages.cs)
[HarmonyPatch(typeof(Player), nameof(Player.Message))]
internal static class TrollMessages_ToLeft
{
    internal static bool Prefix(ref MessageHud.MessageType type, ref string msg)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_ToLeft.Prefix", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_ToLeft.Prefix", RuleLog.StatusSeconds, $"TrollMessages_ToLeft.Prefix(type={type}, msg={msg})");
        }

        bool prefix = TrollMessages.ToLeft.Prefix(ref type, ref msg);
        if (RuleLog.IsOn() && RuleLog.Due("TrollMessages_ToLeft.Prefix:68", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollMessages_ToLeft.Prefix:68", RuleLog.StatusSeconds,
                $"TrollMessages_ToLeft.Prefix: returns {prefix}");
        }

        return prefix;
    }
}
