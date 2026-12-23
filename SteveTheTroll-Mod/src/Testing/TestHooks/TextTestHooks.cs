// TextTestHooks.cs - Hooks for the language test (user 2026-12-11: game in French, every text of the mod ...

using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Ui;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     Hooks for the language test (user 2026-12-11: game in French, every text of the mod showed as [key]).
/// </summary>
internal static partial class TestHooks
{
    /// How many of the mod's own texts (UiText + HubText) the game shows as a raw [key] or not at all in the game's
    /// CURRENT language. 0 = every text shows (English where the language has none).
    [TestHook("stt.rawTextCount")]
    private static int RawTextCount()
    {
        Localization l = Localization.instance;
        if (l == null)
        {
            return -1;
        }

        int raw = 0;
        foreach (Dictionary<string, string> table in new[] { UiText.En, HubText.En })
        {
            foreach (KeyValuePair<string, string> kv in table)
            {
                string shown = l.Localize("$" + kv.Key);
                if (string.IsNullOrEmpty(shown) || shown.Contains(kv.Key))
                {
                    raw++;
                }
            }
        }

        return raw;
    }

    /// Switches the game through EVERY language it has (the real Localization.SetLanguage path: the game clears its
    /// table, SetupLanguage runs) and counts the languages in which any text of the mod shows as a raw [key]. 0 = all
    /// fine. The detail (language: how many) goes to the log. The game language is put back at the end.
    [TestHook("stt.languagesWithRawTexts")]
    private static int LanguagesWithRawTexts()
    {
        Localization l = Localization.instance;
        if (l == null)
        {
            return -1;
        }

        string original = l.GetSelectedLanguage();
        var failing = new List<string>();
        List<string> languages = l.GetLanguages();
        foreach (string language in languages)
        {
            l.SetLanguage(language);
            int raw = RawTextCount();
            if (raw != 0)
            {
                failing.Add(language + ": " + raw);
            }
        }

        l.SetLanguage(original);
        ModLog.Info("TestHooks: " + languages.Count + " game language(s) checked, " + failing.Count +
                    " with raw texts" + (failing.Count > 0 ? " - " + string.Join("; ", failing.ToArray()) : ""));
        return failing.Count;
    }

    /// The text the game shows for one of the mod's keys in its current language.
    [TestHook("stt.shownText")]
    private static string ShownText(string key)
    {
        return Localization.instance == null ? "" : Localization.instance.Localize("$" + key);
    }
}
