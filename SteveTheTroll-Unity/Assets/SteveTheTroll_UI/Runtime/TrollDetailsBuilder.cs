// TrollDetailsBuilder.cs - Trolls tab (D-043 / D-044): detail blocks of one tamed troll - General (status, stars, ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SteveTheTroll.Ui;

/// <summary>
///     Trolls tab (D-043 / D-044): detail blocks of one tamed troll - General (status, stars, health, damage, focus,
///     farming), Attacks (each attack's damage types, already x the tamed factor, and its interval), Resistances,
///     Position (x / y / z, distance from the bed). Pure logic (unit-tested: TrollDetailsBuilderTests). `nowTicks` =
///     UTC now.
/// </summary>
internal static class TrollDetailsBuilder
{
    private const int SecondsPerHour = 3600;
    private const int SecondsPerMinute = 60;
    private const int EveryField = 2;

    internal static List<DetailGroup> Build(TrollInfo t, Func<string, string> text, long nowTicks)
    {
        var groups = new List<DetailGroup>();
        if (t == null || text == null)
        {
            return groups;
        }

        CultureInfo c = CultureInfo.InvariantCulture;
        var g = new DetailGroup(text("stevethetroll_troll_general"));
        g.Add(text("stevethetroll_troll_status"),
            text(t.Status) + (t.Loaded
                ? ""
                : " (" + text("stevethetroll_troll_lastseen") + " " + Ago(nowTicks - t.LastSeenTicks, text) + ")"));
        g.Add(text("stevethetroll_troll_stars"), t.Stars > 0 ? new string('*', t.Stars) : "-");
        g.Add(text("stevethetroll_troll_health"), t.Health.ToString("0", c) + " / " + t.MaxHealth.ToString("0", c));
        g.Add(text("stevethetroll_troll_damage"), "x" + t.DamageFactor.ToString("0.##", c));
        g.Add(text("stevethetroll_focus_label"), text(TrollFocus.KeyOf(t.Focus)));
        g.Add(text("stevethetroll_troll_farming"), TrollFocus.Shown(t.Farming, text));
        g.Add(text("stevethetroll_troll_backpack"), Backpack(t, text));
        groups.Add(g);
        DetailGroup dmg = Damage(t, text);
        groups.Add(dmg);
        DetailGroup res = Resists(t, text);
        groups.Add(res);
        var p = new DetailGroup(text("stevethetroll_troll_position"));
        p.Add("X / Y / Z", t.X.ToString("0", c) + " / " + t.Y.ToString("0", c) + " / " + t.Z.ToString("0", c));
        p.Add(
            t.Dest.Length > 0
                ? string.Format(text("stevethetroll_troll_hubdist"), t.Dest)
                : text("stevethetroll_troll_bed"),
            t.BedDistance >= 0f ? t.BedDistance.ToString("0", c) + " m" : text("stevethetroll_troll_nobed"));
        groups.Add(p);
        return groups;
    }

    private static DetailGroup Damage(TrollInfo t, Func<string, string> text)
    {
        var group = new DetailGroup(text("stevethetroll_troll_attacks"));
        foreach (KeyValuePair<string, string> row in Attacks(t.Attacks, text))
        {
            group.Add(row.Key, row.Value);
        }

        return WithNone(group, text);
    }

    private static DetailGroup Resists(TrollInfo t, Func<string, string> text)
    {
        var group = new DetailGroup(text("stevethetroll_troll_resists"));
        foreach (string part in (t.Resists ?? "").Split(','))
        {
            int eq = part.IndexOf('=');
            if (eq > 0)
            {
                group.Add(part.Substring(0, eq), part.Substring(eq + 1));
            }
        }

        return WithNone(group, text);
    }

    private static DetailGroup WithNone(DetailGroup group, Func<string, string> text)
    {
        if (group.Rows.Count == 0)
        {
            group.Add("-", text("stevethetroll_troll_noattacks"));
        }

        return group;
    }

    /// D-044: "name~Blunt=60,Chop=100~4;..." -> (name, "60 Blunt, 100 Chop (every 4 s)"). Broken parts are skipped.
    internal static List<KeyValuePair<string, string>> Attacks(string encoded, Func<string, string> text)
    {
        var rows = new List<KeyValuePair<string, string>>();
        if (!string.IsNullOrEmpty(encoded))
        {
            foreach (string a in encoded.Split(';'))
            {
                string[] f = a.Split('~');
                if (f.Length == 3 && f[0].Length > 0)
                {
                    rows.Add(new KeyValuePair<string, string>(f[0], AttackText(f, text)));
                }
            }
        }

        return rows;
    }

    /// "60 Blunt, 100 Chop (every 4 s)" from the damage part f[1] and the interval f[2]; "-" when there is none.
    private static string AttackText(string[] f, Func<string, string> text)
    {
        var sb = new StringBuilder();
        foreach (string d in f[1].Split(','))
        {
            AppendDamage(sb, d);
        }

        if (f[EveryField].Length > 0 && f[EveryField] != "0")
        {
            sb.Append(" (").Append(text("stevethetroll_troll_every")).Append(' ').Append(f[EveryField]).Append(" s)");
        }

        return sb.Length > 0 ? sb.ToString() : "-";
    }

    /// "Blunt=60" -> "60 Blunt" (parts without a name are skipped).
    private static void AppendDamage(StringBuilder sb, string d)
    {
        int eq = d.IndexOf('=');
        if (eq > 0)
        {
            if (sb.Length > 0)
            {
                sb.Append(", ");
            }

            sb.Append(d.Substring(eq + 1)).Append(' ').Append(d.Substring(0, eq));
        }
    }

    /// D-096: "12 / 96 stacks" (stacks used / all slots of the 4 backpack chests), "-" while not known. Expected
    /// outcome: never null.
    internal static string Backpack(TrollInfo t, Func<string, string> text)
    {
        if (t == null || t.BackpackSlots <= 0)
        {
            return "-";
        }

        string f = text != null ? text("stevethetroll_troll_stacks") : "{0} / {1} stacks";
        // plain placeholder replacement: a translator's text with a broken format never throws
        string used = t.BackpackUsed.ToString(CultureInfo.InvariantCulture);
        string slots = t.BackpackSlots.ToString(CultureInfo.InvariantCulture);
        string line = f.Replace("{0}", used).Replace("{1}", slots);
        return line.Contains("{") ? used + " / " + slots : line;
    }

    /// "N s / min / h" for a tick span (negative = 0 s).
    internal static string Ago(long ticks, Func<string, string> text)
    {
        double s = Math.Max(0, ticks) / (double)TimeSpan.TicksPerSecond;
        CultureInfo c = CultureInfo.InvariantCulture;
        if (s < SecondsPerMinute)
        {
            return s.ToString("0", c) + " s";
        }

        if (s < SecondsPerHour)
        {
            return (s / SecondsPerMinute).ToString("0", c) + " min";
        }

        return (s / SecondsPerHour).ToString("0.#", c) + " h";
    }
}
