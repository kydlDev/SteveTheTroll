// SignFonts.cs - D-135: the TextMeshPro fonts loaded in the game and putting a style on a sign's text ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Ui;
using TMPro;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135: the TextMeshPro fonts loaded in the game and putting a style on a sign's text (copied from the pool sign;
///     the size is NOT part of the style here: ModSettings.HubSignFontSize, fixed, no auto size, no wrapping - all
///     letters on one horizontal line).
/// </summary>
internal static class SignFonts
{
    private static readonly Dictionary<string, TMP_FontAsset> ByName = new();
    private static readonly List<string> Names = new();

    private static string _emoji;
    private static bool _emojiChecked;

    /// The game's emoji font, registered with TextMeshPro so a font tag around each emoji finds it (null = none
    /// loaded).
    internal static string EmojiFont
    {
        get
        {
            if (_emojiChecked)
            {
                return _emoji;
            }

            _emojiChecked = true;
            if (Names.Count == 0)
            {
                Refresh();
            }

            foreach (string n in new[] { "NotoEmoji-Regular SDF", "NotoEmoji-Light SDF" })
            {
                TMP_FontAsset f;
                if (!ByName.TryGetValue(n, out f) || f == null)
                {
                    continue;
                }

                MaterialReferenceManager.AddFontAsset(f);
                _emoji = n;
                break;
            }

            return _emoji;
        }
    }

    internal static IList<string> All()
    {
        if (RuleLog.IsOn() && RuleLog.Due("SignFonts.All", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SignFonts.All", RuleLog.StatusSeconds, $"SignFonts.All: entered (tick {Environment.TickCount})");
        }

        if (Names.Count == 0)
        {
            Refresh();
        }

        List<string> names = Names;
        if (RuleLog.IsOn() && RuleLog.Due("SignFonts.All:65", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SignFonts.All:65", RuleLog.StatusSeconds, $"SignFonts.All: returns {names}");
        }

        return names;
    }

    internal static int Refresh()
    {
        ByName.Clear();
        Names.Clear();
        foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (f == null || string.IsNullOrEmpty(f.name) || ByName.ContainsKey(f.name))
            {
                continue;
            }

            ByName[f.name] = f;
            Names.Add(f.name);
        }

        Names.Sort(StringComparer.OrdinalIgnoreCase);
        ModLog.Verbose("SignFonts: " + Names.Count + " TextMeshPro font(s) loaded");
        return Names.Count;
    }

    internal static string Apply(TMP_Text text, SignStyle style, TMP_FontAsset defFont, float size)
    {
        if (RuleLog.IsOn() && RuleLog.Due("SignFonts.Apply", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SignFonts.Apply", RuleLog.StatusSeconds,
                $"SignFonts.Apply(text={text}, style={style}, defFont={defFont}, size={size})");
        }

        if (text == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("SignFonts.Apply:93", RuleLog.StatusSeconds))
            {
                RuleLog.Every("SignFonts.Apply:93", RuleLog.StatusSeconds,
                    $"SignFonts.Apply: returns \"no text object\" - inputs (text={text}, " +
                    $"style={style}, defFont={defFont}, size={size})");
            }

            return "no text object";
        }

        TMP_FontAsset f = null;
        if (!string.IsNullOrEmpty(style.Font) && (!ByName.TryGetValue(style.Font, out f) || f == null))
        {
            Refresh();
            ByName.TryGetValue(style.Font, out f);
        }

        text.font = f != null ? f : defFont;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.textWrappingMode = TextWrappingModes.NoWrap; // all letters on one horizontal line
        text.overflowMode = TextOverflowModes.Overflow;
        // the game's sign text material has a dark face colour that darkens every picked colour: a white face per sign
        Material m = text.fontMaterial;
        if (m != null && m.HasProperty(ShaderUtilities.ID_FaceColor))
        {
            m.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
        }

        text.color = Color.white;
        string apply = "font " + (f != null ? f.name : "default") + ", size " + size.ToString("0", CultureInfo.InvariantCulture) +
                       ", one line";
        if (RuleLog.IsOn() && RuleLog.Due("SignFonts.Apply:116", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SignFonts.Apply:116", RuleLog.StatusSeconds, $"SignFonts.Apply: returns {apply}");
        }

        return apply;
    }
}
