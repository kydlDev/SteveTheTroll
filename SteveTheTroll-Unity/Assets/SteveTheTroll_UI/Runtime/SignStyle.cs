// SignStyle.cs - T-023 (user, 2026-10-20): how the name on a Troll Hub sign looks (copied from the pool ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SteveTheTroll.Ui;

/// <summary>
///     T-023 (user, 2026-10-20): how the name on a Troll Hub sign looks (copied from the pool sign, D-135: without the
///     size - the size is fixed, ModSettings.HubSignFontSize). The same for everyone (stored in the world with the
///     sign, user answer). Pure: no Unity / game types, so it is unit tested and compiled into the tests as well
///     (DrainTarPit.UnitTests). Letters are counted as text elements (an emoji made of two UTF-16 chars is ONE letter),
///     so a per-letter colour never splits one.
/// </summary>
internal sealed class SignStyle
{
    // the keys whose value is taken as it is
    private static readonly Dictionary<string, Action<SignStyle, string>> Setters = new()
    {
        { "font", (s, val) => s.Font = val },
        { "size", (_, _) => { } }, // old pool-sign styles carry a size: ignored
        { "b", (s, val) => s.Bold = val == "1" },
        { "i", (s, val) => s.Italic = val == "1" },
        { "u", (s, val) => s.Underline = val == "1" },
        { "s", (s, val) => s.Strike = val == "1" },
        { "up", (s, val) => s.Upper = val == "1" },
        { "al", (s, val) => s.Align = val == "l" || val == "r" ? val[0] : 'c' }
    };

    private const float WidestSpacing = 50f;
    private const int DigitsPerChannel = 2;
    private const int FirstArrow = 0x2190;
    private const int FirstPictograph = 0x1F000;

    private const float Percent = 100f;
    private const int Channels = 3;
    private const int HexBase = 16;
    private const float TightestSpacing = 20f;
    private const int Third = 2;

    internal const int Version = 1;

    internal readonly SortedDictionary<int, string>
        Letters = new(); // letter index -> #RRGGBB (letters not listed use Color)

    internal char Align = 'c'; // l / c / r
    internal bool Bold, Italic, Underline, Strike, Upper;
    internal string Color = "#FFFFFF"; // base colour, #RRGGBB

    internal string Font = ""; // "" = the sign's default font; else the name of a font loaded in the game
    internal float Spacing; // letter spacing (em / 100), -20 .. 50

    internal SignStyle Clone()
    {
        var copy = new SignStyle
        {
            Font = Font,
            Bold = Bold,
            Italic = Italic,
            Underline = Underline,
            Strike = Strike,
            Upper = Upper,
            Align = Align,
            Color = Color,
            Spacing = Spacing
        };
        foreach (KeyValuePair<int, string> kv in Letters)
        {
            copy.Letters[kv.Key] = kv.Value;
        }

        return copy;
    }

    // --- text form (stored in the sign's ZDO and in the preferred-style file) ---------------------------------------
    /// "v1|font=..|b=0|i=0|u=0|s=0|up=0|al=c|col=#FFFFFF|sp=0|lc=0:#FF0000,3:#00FF00" (values URL-escaped).
    internal string Serialize()
    {
        var sb = new StringBuilder("v" + Version);
        Add(sb, "font", Font);
        Add(sb, "b", Bold ? "1" : "0");
        Add(sb, "i", Italic ? "1" : "0");
        Add(sb, "u", Underline ? "1" : "0");
        Add(sb, "s", Strike ? "1" : "0");
        Add(sb, "up", Upper ? "1" : "0");
        Add(sb, "al", Align.ToString());
        Add(sb, "col", Color);
        Add(sb, "sp", Spacing.ToString("0.###", CultureInfo.InvariantCulture));
        var lc = new StringBuilder();
        foreach (KeyValuePair<int, string> kv in Letters)
        {
            if (lc.Length > 0)
            {
                lc.Append(',');
            }

            lc.Append(kv.Key).Append(':').Append(kv.Value);
        }

        Add(sb, "lc", lc.ToString());
        return sb.ToString();
    }

    private static void Add(StringBuilder sb, string key, string value)
    {
        sb.Append('|').Append(key).Append('=').Append(Uri.EscapeDataString(value ?? ""));
    }

    /// Reads the text form. Unknown keys are skipped, bad values keep the default; `problems` lists what was skipped
    /// (for the debug log).
    internal static SignStyle Parse(string text, List<string> problems = null)
    {
        var s = new SignStyle();
        if (string.IsNullOrEmpty(text))
        {
            return s;
        }

        string[] parts = text.Split('|');
        if (!parts[0].StartsWith("v"))
        {
            problems?.Add("no version tag");
            return s;
        }

        for (int i = 1; i < parts.Length; i++)
        {
            int eq = parts[i].IndexOf('=');
            if (eq <= 0)
            {
                problems?.Add("bad part '" + parts[i] + "'");
                continue;
            }

            string key = parts[i].Substring(0, eq), val;
            if (!TryUnescape(parts[i].Substring(eq + 1), key, problems, out val))
            {
                continue;
            }

            ApplyKey(s, key, val, problems);
        }

        s.Clamp();
        return s;
    }

    private static bool TryUnescape(string raw, string key, List<string> problems, out string val)
    {
        bool ok = true;
        val = "";
        try
        {
            val = Uri.UnescapeDataString(raw);
        }
        catch (UriFormatException e)
        {
            problems?.Add("bad escape in '" + key + "': " + e.GetType().FullName + ": " + e.Message);
            ok = false;
        }

        return ok;
    }

    private static void ApplyKey(SignStyle s, string key, string val, List<string> problems)
    {
        if (Setters.TryGetValue(key, out Action<SignStyle, string> set))
        {
            set(s, val);
        }
        else if (key == "sp")
        {
            s.Spacing = Num(val, 0f, problems, key);
        }
        else if (key == "lc")
        {
            ReadLetters(s, val, problems);
        }
        else if (key == "col")
        {
            ApplyColour(s, val, problems);
        }
        else
        {
            problems?.Add("unknown key '" + key + "'");
        }
    }

    private static void ApplyColour(SignStyle s, string val, List<string> problems)
    {
        string hex = Hex(val);
        if (hex != null)
        {
            s.Color = hex;
        }
        else
        {
            problems?.Add("bad colour '" + val + "'");
        }
    }

    private static void ReadLetters(SignStyle s, string val, List<string> problems)
    {
        if (val.Length == 0)
        {
            return;
        }

        foreach (string item in val.Split(','))
        {
            int c = item.IndexOf(':');
            int idx;
            string hex = c > 0 ? Hex(item.Substring(c + 1)) : null;
            if (c <= 0 || !int.TryParse(item.Substring(0, c), NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out idx) || idx < 0 || hex == null)
            {
                problems?.Add("bad letter colour '" + item + "'");
                continue;
            }

            s.Letters[idx] = hex;
        }
    }

    private static float Num(string v, float fallback, List<string> problems, string key)
    {
        float f;
        if (float.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f))
        {
            return f;
        }

        problems?.Add("bad number for '" + key + "': '" + v + "'");
        return fallback;
    }

    /// "#RRGGBB" (upper case) from "#rgb", "rgb", "#rrggbb" or "rrggbb"; null when it is not a colour.
    internal static string Hex(string v)
    {
        if (v == null)
        {
            return null;
        }

        v = v.Trim().TrimStart('#');
        if (v.Length == 3)
        {
            v = new string(new[] { v[0], v[0], v[1], v[1], v[Third], v[Third] });
        }

        if (v.Length != 6)
        {
            return null;
        }

        foreach (char ch in v)
        {
            if (!Uri.IsHexDigit(ch))
            {
                return null;
            }
        }

        return "#" + v.ToUpperInvariant();
    }

    /// Keeps the numbers in range (a hand-edited or old value must not make the sign unreadable).
    internal void Clamp()
    {
        Spacing = Math.Max(-TightestSpacing, Math.Min(WidestSpacing, Spacing));
        if (Align != 'l' && Align != 'r')
        {
            Align = 'c';
        }

        Color = Hex(Color) ?? "#FFFFFF";
        if (Font == null)
        {
            Font = "";
        }
    }

    // --- letters
    // ------------------------------------------------------------------------------------------------------
    /// The letters of a name as text elements (an emoji or a letter with an accent mark stays one letter).
    internal static List<string> SplitLetters(string name)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(name))
        {
            return list;
        }

        TextElementEnumerator e = StringInfo.GetTextElementEnumerator(name);
        while (e.MoveNext())
        {
            list.Add((string)e.Current);
        }

        return list;
    }

    /// Colours from `from` to `to` over the letters first..last (inclusive). Returns the number of letters coloured.
    internal int Gradient(int first, int last, string from, string to)
    {
        string a = Hex(from), b = Hex(to);
        if (a == null || b == null || first < 0 || last < first)
        {
            return 0;
        }

        for (int i = first; i <= last; i++)
        {
            float t = last == first ? 0f : (i - first) / (float)(last - first);
            Letters[i] = Mix(a, b, t);
        }

        return last - first + 1;
    }

    private static int Channel(string hex, int k)
    {
        return Convert.ToInt32(hex.Substring(1 + k * DigitsPerChannel, DigitsPerChannel), HexBase);
    }

    private static string Mix(string a, string b, float t)
    {
        var sb = new StringBuilder("#");
        for (int k = 0; k < Channels; k++)
        {
            sb.Append(((int)Math.Round(Channel(a, k) + (Channel(b, k) - Channel(a, k)) * t)).ToString("X2"));
        }

        return sb.ToString();
    }

    // --- rich text for the sign's TextMeshPro text (font and size are set on the text object itself)
    // --------------------
    /// Emoji (user: "force emoji display font to be their normal font"): pictographs above the basic plane, a letter
    /// with the emoji selector U+FE0F, or a symbol from the arrows / dingbats blocks on.
    internal static bool IsEmoji(string letter)
    {
        int cp = 0;
        if (!string.IsNullOrEmpty(letter))
        {
            cp = char.IsSurrogatePair(letter, 0) ? char.ConvertToUtf32(letter, 0) : letter[0];
        }

        bool symbol = cp >= FirstArrow && CharUnicodeInfo.GetUnicodeCategory(letter, 0) == UnicodeCategory.OtherSymbol;
        return cp >= FirstPictograph || symbol || (cp > 0 && letter.IndexOf('\uFE0F') >= 0);
    }

    /// The name with this style as TextMeshPro rich text. ' < ' and ' > ' typed by a player are shown as letters, never
    /// read as tags. `emojiFont` (a TextMeshPro font name the text can reach) is put around every emoji, so emoji keep
    /// the emoji font whatever Font is.
    internal string Render(string name)
    {
        return Render(name, null);
    }

    internal string Render(string name, string emojiFont)
    {
        var sb = new StringBuilder();
        sb.Append("<align=").Append(AlignName()).Append('>');
        if (Spacing != 0f)
        {
            sb.Append("<cspace=").Append((Spacing / Percent).ToString("0.###", CultureInfo.InvariantCulture))
                .Append("em>");
        }

        AppendOpenTags(sb, true);
        sb.Append("<color=").Append(Color).Append('>');
        List<string> letters = SplitLetters(name);
        for (int i = 0; i < letters.Count; i++)
        {
            string letter = Safe(letters[i]);
            if (!string.IsNullOrEmpty(emojiFont) && IsEmoji(letters[i]))
            {
                letter = "<font=\"" + emojiFont + "\">" + letter + "</font>";
            }

            AppendLetter(sb, i, letter);
        }

        sb.Append("</color>");
        return sb.ToString();
    }

    /// The name for a UI Toolkit label (the pool menu): the same colours, bold, italic, underline, strike and upper
    /// case;
    /// alignment, letter spacing and fonts are left out (UI Toolkit's rich text does not have them). ' < ' / ' > '
    /// typed by a player become look-alike brackets.
    internal string RenderForUi(string name)
    {
        var sb = new StringBuilder();
        AppendOpenTags(sb, false);
        sb.Append("<color=").Append(Color).Append('>');
        List<string> letters = SplitLetters(Upper ? (name ?? "").ToUpperInvariant() : name);
        for (int i = 0; i < letters.Count; i++)
        {
            string letter = letters[i];
            if (letter == "<")
            {
                letter = "‹";
            }
            else if (letter == ">")
            {
                letter = "›";
            }
            else
            {
                // nothing else to do for this case
            }

            AppendLetter(sb, i, letter);
        }

        sb.Append("</color>");
        AppendCloseTags(sb);
        return sb.ToString();
    }

    private string AlignName()
    {
        string name = "center";

        if (Align == 'l')

        {
            name = "left";
        }

        else if (Align == 'r')

        {
            name = "right";
        }
        else
        {
            // nothing else to do for this case
        }


        return name;
    }

    /// The bold, italic, underline and strike tags (and uppercase for the sign text), in this order, for the styles
    /// that are on.
    private void AppendOpenTags(StringBuilder sb, bool withUpper)
    {
        if (Bold)
        {
            sb.Append("<b>");
        }

        if (Italic)
        {
            sb.Append("<i>");
        }

        if (Underline)
        {
            sb.Append("<u>");
        }

        if (Strike)
        {
            sb.Append("<s>");
        }

        if (withUpper && Upper)
        {
            sb.Append("<uppercase>");
        }
    }

    private void AppendCloseTags(StringBuilder sb)
    {
        if (Strike)
        {
            sb.Append("</s>");
        }

        if (Underline)
        {
            sb.Append("</u>");
        }

        if (Italic)
        {
            sb.Append("</i>");
        }

        if (Bold)
        {
            sb.Append("</b>");
        }
    }

    /// One letter, in its own colour when the style has one for this index.
    private void AppendLetter(StringBuilder sb, int index, string letter)
    {
        string hex;
        if (Letters.TryGetValue(index, out hex) && hex != Color)
        {
            sb.Append("<color=").Append(hex).Append('>').Append(letter).Append("</color>");
        }
        else
        {
            sb.Append(letter);
        }
    }

    private static string Safe(string letter)
    {
        if (letter == "<")
        {
            return "<noparse><</noparse>";
        }

        if (letter == ">")
        {
            return "<noparse>></noparse>";
        }

        return letter;
    }

    /// Short form for the debug log.
    public override string ToString()
    {
        return Serialize();
    }
}
