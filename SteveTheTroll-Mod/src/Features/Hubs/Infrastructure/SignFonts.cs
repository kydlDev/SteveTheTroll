// SignFonts.cs - D-135: the TextMeshPro fonts loaded in the game and putting a style on a sign's text ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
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

    internal static string Apply(TMP_Text text, SignStyle style, TMP_FontAsset defFont, float size)
    {
        if (RuleLog.Due("SignFonts.Apply", RuleLog.StatusSeconds))
        {
            RuleLog.Every("SignFonts.Apply", RuleLog.StatusSeconds,
                $"SignFonts.Apply(text={text}, style={style}, defFont={defFont}, size={size})");
        }

        if (text == null)
        {
            return RuleLog.Decision("SignFonts.Apply:93", "no text object");
        }

        TMP_FontAsset f = KyFonts.Find(style.Font);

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
        string apply = "font " + (f != null ? f.name : "default") + ", size "
            + size.ToString("0", CultureInfo.InvariantCulture) +
                       ", one line";
        return RuleLog.Decision("SignFonts.Apply:116", apply);
    }
}
