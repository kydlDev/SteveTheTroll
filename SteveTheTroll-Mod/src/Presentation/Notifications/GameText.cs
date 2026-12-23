// GameText.cs - The game's own words and key names ("$KEY_Use", "$hud_rename") in the player's language

using SteveTheTroll.Core;

namespace SteveTheTroll.Presentation.Notifications;

/// <summary>The game's own words and key names in the player's language.</summary>
internal static class GameText
{
    /// Expected outcome: the words with every "$..." replaced; unchanged while the game has no language yet.
    internal static string Of(string words)
    {
        string shown = Localization.instance != null ? Localization.instance.Localize(words) : words;
        return RuleLog.Decision("GameText.Of", shown);
    }
}
