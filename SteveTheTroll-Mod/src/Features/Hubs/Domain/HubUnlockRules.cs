// HubUnlockRules.cs - The pure rules of when the Troll Hub shows in the build menu (user, 2026-11-04: only ...

using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Domain;

/// <summary>
///     The pure rules of when the Troll Hub shows in the build menu (user, 2026-11-04: only after the costume set bonus
///     has been active). No game types, so unit tests prove them (HubUnlockRulesTests); HubPlacement feeds them with
///     the game's state.
/// </summary>
internal static class HubUnlockRules
{
    /// Is this piece (prefab name, with or without "(Clone)") the Troll Hub? Expected outcome: true for "STT_TrollHub"
    /// and "STT_TrollHub(Clone)".
    internal static bool IsHub(string prefabName, string hubPrefab)
    {
        if (RuleLog.Due("HubUnlockRules.IsHub", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubUnlockRules.IsHub", RuleLog.StatusSeconds,
                $"HubUnlockRules.IsHub(prefabName={prefabName}, hubPrefab={hubPrefab})");
        }

        bool isHubResult = prefabName != null && prefabName.StartsWith(hubPrefab, StringComparison.Ordinal);
        if (RuleLog.Due("HubUnlockRules.IsHub:16", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubUnlockRules.IsHub:16", RuleLog.StatusSeconds,
                $"HubUnlockRules.IsHub: returns {isHubResult}");
        }

        return isHubResult;
    }

    /// The game asks "does the character know this piece?" (Player.HaveRequirements, IsKnown): the answer for one
    /// piece. Expected outcome: the game's own answer for other pieces / other modes; for the hub exactly "the set
    /// bonus has been active once".
    internal static bool KnownAnswer(bool gameAnswer, bool isHub, bool isKnownMode, bool unlocked)
    {
        if (RuleLog.Due("HubUnlockRules.KnownAnswer", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubUnlockRules.KnownAnswer", RuleLog.StatusSeconds,
                $"HubUnlockRules.KnownAnswer(gameAnswer={gameAnswer}, isHub={isHub}, isKnownMode={isKnownMode}, " +
                $"unlocked={unlocked})");
        }

        if (!isHub || !isKnownMode)
        {
            bool knownAnswer = gameAnswer;
            if (RuleLog.Due("HubUnlockRules.KnownAnswer:26", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubUnlockRules.KnownAnswer:26", RuleLog.StatusSeconds,
                    $"HubUnlockRules.KnownAnswer: returns {knownAnswer}");
            }

            return knownAnswer;
        }

        bool knownAnswerResult = unlocked;
        if (RuleLog.Due("HubUnlockRules.KnownAnswer:29", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubUnlockRules.KnownAnswer:29", RuleLog.StatusSeconds,
                $"HubUnlockRules.KnownAnswer: returns {knownAnswerResult}");
        }

        return knownAnswerResult;
    }

    /// Should the hub be unlocked now? Expected outcome: true only the first time the set bonus is active.
    internal static bool ShouldUnlock(bool alreadyUnlocked, bool setBonusActive)
    {
        if (RuleLog.Due("HubUnlockRules.ShouldUnlock", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubUnlockRules.ShouldUnlock", RuleLog.StatusSeconds,
                $"HubUnlockRules.ShouldUnlock(alreadyUnlocked={alreadyUnlocked}, setBonusActive={setBonusActive})");
        }

        bool shouldUnlock = !alreadyUnlocked && setBonusActive;
        if (RuleLog.Due("HubUnlockRules.ShouldUnlock:36", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubUnlockRules.ShouldUnlock:36", RuleLog.StatusSeconds,
                $"HubUnlockRules.ShouldUnlock: returns {shouldUnlock}");
        }

        return shouldUnlock;
    }
}
