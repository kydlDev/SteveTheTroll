// TrollChecks.cs - In-game checks of the tamed trolls: home spots, no-hit zone and immunities

using SteveTheTroll.Core;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Testing;

/// <summary>In-game checks of the tamed trolls: home spots, no-hit zone and immunities.</summary>
internal static class TrollChecks
{
    private const int ImmuneTypes = 5;
    private const int ToughTypes = 6;

    /// D-097: where trolls wait / are put on logout: at least HomeRadius from the bed, apart from each other, not under
    /// a roof.
    internal static string World_HomeSpots()
    {
        Vector3 bed;
        if (!TrollNoHit.Bed(out bed))
        {
            return "SKIP: no bed set";
        }

        float r = ModSettings.HomeRadius.Value;
        var spots = new List<Vector3>();
        var sb = new StringBuilder("home radius " + r.ToString("0", CultureInfo.InvariantCulture) + " m; ");
        bool ok = true;
        int roofMask = LayerMask.GetMask("piece");
        bool loaded = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(bed);
        for (int i = 0; i < ToughTypes; i++)
        {
            Vector3 s = TrollHomeSpot.Spot(bed, i);
            float d = new Vector2(s.x - bed.x, s.z - bed.z).magnitude;
            bool apart = spots.TrueForAll(o => Vector3.Distance(o, s) >= 2f);
            bool roof = loaded && Physics.Raycast(s + Vector3.up, Vector3.up, 40f, roofMask);
            bool good = d >= r - 0.01f && apart && !roof;
            ok &= good;
            sb.Append(SpotText(i, d, roof, apart));
            spots.Add(s);
        }

        if (!loaded)
        {
            sb.Append("(bed area not loaded: roofs not checked)");
        }

        ModLog.Verbose("TrollChecks: World_HomeSpots " + sb);
        return (ok ? "PASS: " : "FAIL: ") + sb;
    }

    internal static string SpotText(int index, float metres, bool roof, bool apart)
    {
        string text = $"#{index + 1} {metres:0.0} " +
                      $"m{(roof ? " UNDER A ROOF" : "")}{(apart ? "" : " TOO CLOSE TO ANOTHER")}; ";
        return RuleLog.Decision("TrollChecks.SpotText", text);
    }

    /// D-097: the no-hit circle around the bed (inside at 5 m, outside past the radius) and the swing patch being in
    /// place.
    internal static string World_NoHitZone()
    {
        Vector3 bed;
        if (!TrollNoHit.Bed(out bed))
        {
            return "SKIP: no bed set";
        }

        float r = ModSettings.NoHitRadius.Value;
        if (r <= 0f)
        {
            return "SKIP: NoHitRadius is 0 (off)";
        }

        bool inside = TrollNoHit.InZone(bed + new Vector3(Mathf.Min(5f, r * 0.5f), 0f, 0f));
        bool outside = !TrollNoHit.InZone(bed + new Vector3(0f, 0f, r + 5f));
        Patches info = Harmony.GetPatchInfo(AccessTools.Method(typeof(Humanoid), nameof(Humanoid.StartAttack)));
        bool patched = info != null && info.Owners.Contains(Plugin.ModGuid);
        Player p = Player.m_localPlayer;
        List<Character> mine = p != null
            ? Character.GetAllCharacters().FindAll(c => TrollIs.TamedBy(c, p.GetPlayerID()))
            : new List<Character>();
        int own = mine.Count;
        int ownInside = mine.FindAll(c => TrollNoHit.InZone(c.transform.position)).Count;
        string detail = "radius " + r.ToString("0", CultureInfo.InvariantCulture) + " m: inside " + inside
            + ", outside " + outside +
                        ", swing patch " + patched + "; own trolls loaded " + own + ", in the zone now " + ownInside;
        ModLog.Verbose("TrollChecks: World_NoHitZone " + detail);
        return (inside && outside && patched ? "PASS: " : "FAIL: ") + detail;
    }

    // D-118 (D-160: EVERY loaded tamed troll, not the first): no elemental damage (fire, frost, lightning, poison,
    // spirit Immune), pierce / slash at least Resistant.
    internal static string World_TrollElementalImmune()
    {
        int n = 0;
        int bad = 0;
        var sb = new StringBuilder();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (!TamedTrollStats.IsTamedTroll(c))
            {
                continue;
            }

            HitData.DamageModifiers m = c.GetDamageModifiers();
            int immune = TamedTrollStats.Immune(m);
            bool tough = m.m_pierce != HitData.DamageModifier.Normal && m.m_slash != HitData.DamageModifier.Normal;
            n++;
            if (immune != ImmuneTypes || !tough)
            {
                bad++;
                sb.Append(c.name + ": immune " + immune + "/5, pierce " + m.m_pierce + ", slash " + m.m_slash + "; ");
            }
        }

        if (n == 0)
        {
            return "SKIP: no tamed troll loaded";
        }

        string detail = n + " tamed troll(s) checked, " + bad + " wrong " + sb;
        ModLog.Verbose("TrollChecks: World_TrollElementalImmune " + detail);
        return (bad == 0 ? "PASS: " : "FAIL: ") + detail;
    }
}
