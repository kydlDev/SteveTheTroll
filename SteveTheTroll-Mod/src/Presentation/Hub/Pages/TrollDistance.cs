// TrollDistance.cs - The distance column of the "My trolls" tab

using System;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Core;

namespace SteveTheTroll.Presentation.Hub.Pages;

/// <summary>The distance column of the "My trolls" tab.</summary>
internal static class TrollDistance
{
    private const float MetresPerKilometre = 1000f;

    /// "-" when unknown (negative or no number), whole metres ("0 m", "153 m"), from 1000 m on kilometres with one
    /// decimal. Expected outcome: the text.
    internal static string Text(float metres)
    {
        string text = "-";
        if (metres >= MetresPerKilometre)
        {
            text = (metres / MetresPerKilometre).ToString("0.0", CultureInfo.InvariantCulture) + " km";
        }
        else if (metres >= 0f)
        {
            text = Math.Round(metres).ToString("0", CultureInfo.InvariantCulture) + " m";
        }
        else
        {
            // unknown
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollDistance.Text", RuleLog.StatusSeconds,
                $"TrollDistance.Text: returns {text} for {metres}");
        }

        return text;
    }
}
