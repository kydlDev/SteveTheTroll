using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;

namespace SteveTheTroll.Presentation.Notifications;

/// <summary>
///     D-047: the game's own messages about OUR trolls (follow / stay / pet in Tameable.RPC_Command / Interact, "tamed"
///     in Tameable.Tame) go to the left side in green (D-048); the game's "tamed" text is dropped - TrollTamingPatch
///     always shows "Steve / Spencer is coming!". The game builds the follow / stay text from the troll's name
///     (renamed: Steve N / Spencer N), so it never says "Troll" for them.
/// </summary>
internal static class TrollMessages
{
    private static int _scope;
    internal static bool Passing { get; set; } // Notify's own messages: already left + coloured

    private static void Enter(Tameable t)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMessages.Enter", 2d))
        {
            ModLog.Every("TrollMessages.Enter", 2d, $"TrollMessages.Enter(t={t})");
        }

        if (TrollTaming.IsTroll(t))
        {
            _scope++;
        }
    }

    private static void Leave(Tameable t)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMessages.Leave", 2d))
        {
            ModLog.Every("TrollMessages.Leave", 2d, $"TrollMessages.Leave(t={t})");
        }

        if (TrollTaming.IsTroll(t) && _scope > 0)
        {
            _scope--;
        }
    }

    // Harmony hook: src/Integrations/Harmony/PresentationPatches.cs, TrollMessages_Command (MIGRATION_DECISIONS A5)
    internal static class Command
    {
        internal static void Prefix(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Command.Prefix", 2d))
            {
                ModLog.Every("Command.Prefix", 2d, $"Command.Prefix(__instance={__instance})");
            }

            Enter(__instance);
        }

        internal static void Finalizer(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Command.Finalizer", 2d))
            {
                ModLog.Every("Command.Finalizer", 2d, $"Command.Finalizer(__instance={__instance})");
            }

            Leave(__instance);
        }
    }

    // Harmony hook: src/Integrations/Harmony/PresentationPatches.cs, TrollMessages_Interact (MIGRATION_DECISIONS A5)
    internal static class Interact
    {
        internal static void Prefix(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Interact.Prefix", 2d))
            {
                ModLog.Every("Interact.Prefix", 2d, $"Interact.Prefix(__instance={__instance})");
            }

            Enter(__instance);
        }

        internal static void Finalizer(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Interact.Finalizer", 2d))
            {
                ModLog.Every("Interact.Finalizer", 2d, $"Interact.Finalizer(__instance={__instance})");
            }

            Leave(__instance);
        }
    }

    // Harmony hook: src/Integrations/Harmony/PresentationPatches.cs, TrollMessages_Tame (MIGRATION_DECISIONS A5)
    internal static class Tame
    {
        internal static void Prefix(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Tame.Prefix", 2d))
            {
                ModLog.Every("Tame.Prefix", 2d, $"Tame.Prefix(__instance={__instance})");
            }

            Enter(__instance);
        }

        internal static void Finalizer(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Tame.Finalizer", 2d))
            {
                ModLog.Every("Tame.Finalizer", 2d, $"Tame.Finalizer(__instance={__instance})");
            }

            Leave(__instance);
        }
    }

    // Harmony hook: src/Integrations/Harmony/PresentationPatches.cs, TrollMessages_ToLeft (MIGRATION_DECISIONS A5)
    internal static class ToLeft
    {
        internal static bool Prefix(ref MessageHud.MessageType type, ref string msg)
        {
            if (Passing || _scope <= 0)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("ToLeft.Prefix:93", 2d))
                    {
                        ModLog.Every("ToLeft.Prefix:93", 2d,
                            $"ToLeft.Prefix: returns true (line 93) - inputs (type={type}, msg={msg})");
                    }

                    return true;
                }
            }

            string before = msg;
            // TEST-019: the game only tells the CLOSEST player within a few metres when a creature is tamed - mostly
            // nobody. Our "X is coming!" is always shown by TrollTamingPatch (Notify), so the game's own text is
            // dropped here.
            if (msg != null && msg.Contains("$hud_tamedone"))
            {
                ModLog.Verbose("TrollMessages: game message '" + before + "' dropped (ours is shown)");
                return false;
            }

            msg = Notify.Paint(msg, Notify.Kind.Good);
            type = MessageHud.MessageType.TopLeft;
            ModLog.Verbose("TrollMessages: game message '" + before + "' -> left, green");
            return true;
        }
    }
}
