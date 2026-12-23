// TrollHover.cs - D-060 (TEST-025 screenshot: "Troll ( Tame, Happy ) [E] Pet"): the hover text of a ...

using SteveTheTroll.Presentation.Notifications;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

/// <summary>
///     D-060 (TEST-025 screenshot: "Troll ( Tame, Happy ) [E] Pet"): the hover text of a TAMED troll shows its own name
///     (Steve N / Spencer N, like the name over its head) and what E does now - "Follow" while it stays, "Stay" while
///     it follows (D-038: E = follow / stay). Postfix on Tameable.GetHoverText; other tameable creatures and wild
///     trolls keep the game's text. The rename line stays.
/// </summary>
// Harmony hook: src/Integrations/Harmony/TrollsTamingPatches.cs, TrollHoverHook (MIGRATION_DECISIONS A5)
internal static class TrollHover
{
    private const float LogPause = 10f;

    private static readonly AccessTools.FieldRef<Tameable, MonsterAI> TAI =
        AccessTools.FieldRefAccess<Tameable, MonsterAI>("m_monsterAI");

    private static float _nextLog;

    internal static void Postfix(Tameable __instance, ref string __result)
    {
        if (__instance == null || string.IsNullOrEmpty(__result) || !TrollTaming.IsTroll(__instance) ||
            !__instance.IsTamed())
        {
            RuleLog.Decision("TrollHover.Postfix:29", "nothing to do");
            return;
        }

        string[] lines = __result.Split('\n');
        string name = __instance.GetHoverName();
        string game = __instance.GetName();
        lines[0] = WithPetName(lines[0], game, name);

        MonsterAI ai = TAI(__instance);
        bool following = ai != null && ai.GetFollowTarget() != null;
        if (lines.Length > 1)
        {
            lines[1] = GameText.Of("[<color=yellow><b>$KEY_Use</b></color>] ") +
                       Loc.T(following ? "stevethetroll_hover_stay" : "stevethetroll_hover_follow");
        }

        __result = string.Join("\n", lines);
        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogPause;
            ModLog.Verbose("TrollHover: " + name + " hover text: '" + lines[0] + "', E = " +
                           (following ? "stay" : "follow"));
        }
    }

    /// The hover line begins with the name the player gave, not with the creature's.
    private static string WithPetName(string line, string game, string name)
    {
        bool named = !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(game);
        bool swap = named && line.StartsWith(game, StringComparison.Ordinal);
        return RuleLog.Decision("TrollHover.WithPetName", swap ? name + line.Substring(game.Length) : line);
    }
}
