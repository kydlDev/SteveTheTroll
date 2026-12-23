// InGameTests.cs - In-game tests run by the user's Kydl.GameProbe (dev tool, never a dependency: it finds ...

using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Movement.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.Water.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Testing;

/// <summary>
///     In-game tests run by the user's Kydl.GameProbe (dev tool, never a dependency: it finds this class by its NAME
///     `InGameTests`). Startup_* run when the main menu is reached; World_* run 5 s after a world is loaded; both again
///     on GameProbe's RetestKey (PageDown). Each method: static, no parameters, returns a text starting with PASS /
///     FAIL / SKIP and the detail with numbers + units, e.g. "FAIL: coil radius 0.900 m, expected 0.180 m". null or an
///     exception counts as FAIL. Results land in the session report. Keep them cheap and read-only: they also run in
///     players' games when GameProbe is installed there (it never is for players).
/// </summary>
internal static partial class InGameTests
{
    /// The player config is bound and the mod is switched on.
    internal static string Startup_ConfigBound()
    {
        if (ModSettings.EnableMod == null)
        {
            return "FAIL: ModSettings.Bind did not run (EnableMod is null)";
        }

        return ModSettings.On
            ? "PASS: EnableMod on, slippers " + ModSettings.SlippersOn + ", costume " + ModSettings.CostumeOn +
              ", trolls " + ModSettings.TrollsOn
            : "SKIP: EnableMod is off in the config";
    }

    // D-085 (TEST-037: TrollZones passed a HashSet<int> where the game wants HashSet<SectorIndex> - an exception every
    // frame): every method the mod calls through reflection is called once here with the real argument types.
    internal static string World_ReflectionCalls()
    {
        string zones = TrollZones.SelfCheck();
        bool pins = typeof(Minimap).GetMethod("AddPin") != null ||
                    AccessTools.Method(typeof(Minimap), "AddPin") != null;
        bool setCount = AccessTools.Method(typeof(Humanoid), "GetSetCount") != null;
        bool station = AccessTools.Method(typeof(Player), "KnowStationLevel") != null;
        bool areas = AccessTools.Field(typeof(MineRock5), "m_hitAreas") != null;
        string detail = "TrollZones " + zones + "; Minimap.AddPin " + pins + ", Humanoid.GetSetCount " + setCount +
                        ", Player.KnowStationLevel " + station + ", MineRock5.m_hitAreas " + areas;
        ModLog.Verbose("InGameTests: World_ReflectionCalls " + detail);
        bool zonesOk = !zones.StartsWith("FAIL", StringComparison.Ordinal);
        bool ok = Array.TrueForAll(new[] { zonesOk, pins, setCount, station, areas }, part => part);
        string verdict = "FAIL: ";
        if (ok)
        {
            verdict = zones.StartsWith("SKIP", StringComparison.Ordinal) ? "SKIP: " : "PASS: ";
        }

        return verdict + detail;
    }

    // TEST-012 lesson: the patch class's reflection lookups (static m_tameDeltaTime) must load without an exception.
    /// D-169: the game runs the Architecture V2 build (not the pre-refactor DLL), and the V2 movement adapter found the
    /// game's private BaseAI.MoveTo / LookAt.
    internal static string Startup_Architecture()
    {
        bool v2 = Architecture.Version == 2 && Architecture.Marker == "STT-ARCH-V2";
        bool moves = ValheimTrollMovement.SelfCheck();
        ModLog.Verbose("InGameTests: architecture V" + Architecture.Version + " " + Architecture.Marker +
                       ", movement adapter delegates found " + moves);
        if (!v2)
        {
            return "FAIL: architecture marker V" + Architecture.Version + " " + Architecture.Marker +
                   " (expected V2 STT-ARCH-V2)";
        }

        return moves
            ? "PASS: architecture V2 (" + Architecture.Marker + "), movement adapter ok"
            : "FAIL: architecture V2 but ValheimTrollMovement did not find BaseAI.MoveTo / LookAt";
    }

    internal static string Startup_TamingReflection()
    {
        try
        {
            string r = TrollTamingPatch.SelfCheck();
            bool speed = TamedTrollSpeed.SelfCheck(),
                stats = TamedTrollStats.SelfCheck(),
                defend = TrollDefend.SelfCheck(),
                farm = TrollFarming.SelfCheck(),
                store = BackpackStore.SelfCheck();
            bool keep = TrollWaterKeep.SelfCheck(); // D-131
            string more = ", TamedTrollSpeed " + speed + ", TamedTrollStats " + stats + ", TrollDefend " + defend +
                          ", TrollFarming " + farm + ", BackpackStore " + store + ", TrollWaterKeep " + keep;
            bool rest = Array.TrueForAll(new[] { speed, stats, defend, farm, store, keep }, part => part);
            return r.StartsWith("PASS", StringComparison.Ordinal) && rest ? r + more : "FAIL: " + r + more;
        }
        catch (TypeInitializationException e)
        {
            Exception inner = e.InnerException ?? e;
            ModLog.Warn(
                $"InGameTests: a self-check type failed to initialise: {inner.GetType().FullName}: {inner.Message}");
            return $"FAIL: {inner.GetType().FullName}: {inner.Message}";
        }
    }

    // T-008a: the game's Troll prefab carries a Tameable with the taming time and E commands (follow / stay).
    internal static string World_TrollTameable()
    {
        GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(TrollTaming.TrollPrefab) : null;
        Tameable t = prefab != null ? prefab.GetComponent<Tameable>() : null;
        if (t == null)
        {
            return "FAIL: " + TrollTaming.TrollPrefab + " " + (prefab != null ? "has no Tameable" : "not in ZNetScene");
        }

        bool effects = t.m_tamedEffect != null && t.m_petEffect != null && t.m_sootheEffect != null;
        string detail = "taming " + t.m_tamingTime + " s (expected " + ModSettings.TameSeconds.Value +
                        "), commandable " + t.m_commandable + ", effects " + effects
                        + ", range " + ModSettings.TameRange.Value + " m, own troll limit " +
                        ModSettings.OwnTrollRange.Value + " m";
        ModLog.Verbose("InGameTests: World_TrollTameable " + detail);
        bool ok = Mathf.Approximately(t.m_tamingTime, ModSettings.TameSeconds.Value) && t.m_commandable && effects;
        return (ok ? "PASS: " : "FAIL: ") + detail;
    }

}
