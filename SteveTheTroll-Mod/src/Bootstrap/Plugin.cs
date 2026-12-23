// Plugin.cs - SteveTheTroll: Steve the Troll plush slippers (utility item, troll powers) and later a ...

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Riding.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using SteveTheTroll.Presentation.Hub.Commands;
using SteveTheTroll.Presentation.Hub.Registration;
using SteveTheTroll.Presentation.Map;
using SteveTheTroll.Testing;
using SteveTheTroll.Testing.Commands;
using SteveTheTroll.Ui;
using Unity.Profiling;
using UnityEngine;

[assembly: AssemblyVersion(Plugin.ModVersion + ".0")]

namespace SteveTheTroll.Bootstrap;

/// <summary>
///     SteveTheTroll: Steve the Troll plush slippers (utility item, troll powers) and later a fluffy troll costume
///     (_agent/PLAN.md). Entry point. Order in Awake matters: log first, then the config (player settings), then text,
///     then everything that uses them.
/// </summary>
[BepInPlugin(ModGuid, ModName, ModVersion)]
[BepInDependency("com.kydldev.KydlCore", "1.3.0")]
[BepInDependency(KydlToolsGuid,
    BepInDependency.DependencyFlags
        .SoftDependency)] // the stt_ console commands exist only with the developer's KydlTools
// Network check: ModSync.cs (KydlCore 1.2.0 KyNetwork, EveryoneMustHave - MIGRATION_PLAN part 0).
public class Plugin : BaseUnityPlugin
{
    private const double WorthListingMs = 5.0;

    private const float ErrorPauseSeconds = 60f;
    private const double WorthATenth = 0.1;
    private const float StatsSeconds = 5f;
    private const double RepeatSeconds = 2d;

    // ModGuid never changes after the first release. ModVersion = manifest.json version_number = newest CHANGELOG
    // heading (tests check it).
    internal const string ModGuid = "com.kydldev.SteveTheTroll";
    private const string KydlToolsGuid = "com.kydldev.KydlTools";
    internal const string ModName = "SteveTheTroll";
    internal const string ModVersion = "2.0.6";

    internal const string BundleName = "stevethetroll";

    // D-139 (user 23:39: "we need to fix the performance hits"): what each per-frame tick of this mod costs, so a hitch
    // can be pinned on it or cleared of it. Every 5 s (debug log): the total ms the ticks took, the most expensive tick
    // and its worst single call; a single call over SlowTickMs is logged at once.
    private const double SlowTickMs = 15.0;

    // D-085 (TEST-037: one exception in TrollZones.Tick, every second, also stopped every tick after it): each tick
    // runs on its own; a failing tick is logged (once per name, then every 60 s) and the others still run.
    private static readonly Dictionary<string, float> TickErrorAt = new();
    private static readonly Dictionary<string, double> TickTotal = new();
    private static readonly Dictionary<string, double> TickWorst = new();
    private static readonly Stopwatch TickClock = new();
    private static float _nextTickStats;

    private static readonly Dictionary<string, ProfilerMarker> Markers = new();

    private ConfigReloader _cfgWatcher;
    private ModInstaller _installer;

    internal static Plugin Instance { get; set; }

    /// This mod's AssetBundle (null while the mod has none yet: Unity has not built one).
    internal static AssetBundle Bundle { get; set; }

    private void Awake()
    {
        Instance = this;
        ModLog.Init(Logger, ModName, () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value);
        ModLog.Info(ModName + " " + ModVersion + " loaded (architecture V" + Architecture.Version + " " +
                    Architecture.Marker + ", dll built " +
                    File.GetLastWriteTime(typeof(Plugin).Assembly.Location).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                    ")");

        RuleLog.Sink =
            // the pure code logs through ModLog (PROJECT_RULES 8, KydlCore D-103), one line per rule call site every 2
            // s so the debug log stays readable (the lab keeps only the last 1500 lines)
            RuleSink;
        RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;

        // the UI kit, the input lock and the hub come from KydlCore (it logs through its own log)

        ModSettings.Bind(Config);

        int adminShared =
            ModSync.ShareAdminOnly(Config); // network check + server-decided settings (KydlCore KyNetwork)
        _cfgWatcher = new ConfigReloader(Config);
        Loc.Register(UiText.En);
        Loc.Register(HubText.En); // D-135: Troll Hub + its sign menu

        // PROJECT_RULES 11: the prefabs of a part that is off at start are not added at all (switching it ON later
        // needs a restart); the features (Bootstrap.ModInstaller) switch their tabs, KY-Items entries and ticks live
        Bundle = LoadBundle();
        bool slippers =
            ModSettings.SlippersOn &&
            SlipperItem.Install(); // T-007: needs the bundle (icon) and the vanilla prefabs (added later by KydlCore)
        bool costume =
            ModSettings.CostumeOn &&
            CostumeItems
                .Install(); // T-009d: costume helmet / chest / legs + Troll Club (bundle parts, vanilla prefabs)
        bool trolls = false;
        bool hubs = false;
        bool riding = false;
        if (ModSettings.TrollsOn)
        {
            DepotPrefab.Install(); // D-064: troll depot frame prefab (vanilla prefabs)
            DepotGround.Install(); // D-103: own level-ground terrain op for the depot spots
            // T-008a: the game's Troll becomes tameable (vanilla prefabs, added later by KydlCore)
            TrollTaming.Install();
            if (ModSettings.RidingOn)
            {
                riding = RideItem.Install(); // T-213: the Troll Halter and Seat item
            }

            trolls = true;
            if (ModSettings.HubsOn)
            {
                HubPrefab.Install();
                hubs = true;
            } // D-135: the Troll Hub piece (needs the level op above)
        }

        ModLog.Verbose("Plugin: set up slippers " + slippers + ", costume " + costume + ", trolls " + trolls +
                       ", hubs " + hubs);
        new Harmony(ModGuid).PatchAll(typeof(Plugin).Assembly); // the patches are declared in src/Integrations/Harmony (MIGRATION_DECISIONS A5)
        _installer = new ModInstaller(Config);
        bool installed =
            _installer.Install(slippers, costume, trolls, hubs, riding); // the KY hub page (F6) + the five features
        KyConfigText.Register(Config); // after the last Bind: F6 / F1 texts come from English.json (1.3.0)
        Config.SettingChanged += (s, e) =>
        {
            if (_installer != null)
            {
                _installer.Refresh();
            }
        };
        ModLog.Verbose("Plugin: features " + (installed ? "started" : "had failures") + " (layout " +
                       Architecture.Tag + ", architecture marker " + Architecture.Marker + ")");
        // 2026-11-15 (user): the stt_ console commands (test / debug helpers) exist only while the developer's
        // KydlTools is loaded - no unlock word.
        if (Chainloader.PluginInfos.ContainsKey(KydlToolsGuid))
        {
            KyCommands.Add(new BuildDumpCommand()); // T-008b: stt_dumpbuild (backpack model)
            KyCommands.Add(new ClearCommand()); // D-093: stt_clear (clean test area)
            KyCommands.Add(new ClearDepotsCommand()); // D-104: stt_cleardepots (start clean)
            KyCommands.Add(new LevelGroundCommand()); // D-105: stt_levelground (repair)
            KyCommands.Add(new ComingPreviewCommand()); // D-058 preview: stt_coming [name]
            KyCommands.Add(new FillBackpackCommand()); // D-064 test: stt_fillbackpack [item]
            ModLog.Verbose(
                $"Plugin: KydlTools is loaded - console commands stt_dumpbuild, stt_clear, stt_cleardepots, " +
                $"stt_levelground, stt_coming, stt_fillbackpack registered (tick {Environment.TickCount})");
        }
        else
        {
            ModLog.Verbose(
                $"Plugin: KydlTools is not loaded - no stt_ console commands (tick {Environment.TickCount})");
        }

        ModLog.Verbose($"Plugin: Awake finished (Harmony patches applied) (tick {Environment.TickCount})");
    }

    private void Update()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Plugin.Update", RuleLog.StatusSeconds))
        {
            ModLog.Every("Plugin.Update", RuleLog.StatusSeconds, $"Plugin.Update: entered (tick {Environment.TickCount})");
        }

        if (_cfgWatcher != null)
        {
            _cfgWatcher.Tick();
        }

        if (!ModSettings.On)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Plugin.Update:198", RuleLog.StatusSeconds))
            {
                ModLog.Every("Plugin.Update:168", RuleLog.StatusSeconds,
                    $"Plugin.Update: returns (tick {Environment.TickCount})");
            }

            return;
        }

        if (!TrollsFeature.Running)
        {
            // every tick below belongs to the trolls feature (taming, farming, backpack, orders, map pins, hubs)
            if (RuleLog.IsOn() && ModLog.IsDue("Plugin.Update:211", RuleLog.StatusSeconds))
            {
                ModLog.Every("Plugin.Update:173", RuleLog.StatusSeconds,
                    $"Plugin.Update: returns (tick {Environment.TickCount})");
            }

            return;
        }

        Run("TrollRegistry", () => TrollRegistry.Tick());
        Run("RagePreview", () => RagePreview.Tick());
        Run("FirstTroll",
            () => FirstTroll.Tick()); // D-237: no tamed troll + 200 m from the bed -> one wild troll 50 m ahead
        Run("TrollZones",
            () => TrollZones.Tick()); // D-084: zones around far own trolls stay loaded (they keep farming)
        Run("TrollCensus", () => TrollCensus.Tick()); // D-085: trolls within 500 m of the bed (spawn cap)
        Run("TrollMapPins", () => TrollMapPins.Tick()); // D-081: a map pin (costume head icon) per own tamed troll
        Run("HubMapPins",
            () => HubMapPins
                .Tick()); // 2026-11-06: a map pin (HUB plaque icon + name) per Troll Hub, not removable by players
        Run("TrollBedHeal", () => TrollBedHeal.Tick()); // D-085: +50 HP/s within 50 m of the bed
        Run("TrollDepot", () => TrollDepot.Tick()); // D-159: retry removing empty depots
        Run("RuntimeHealth",
            () => RuntimeHealth
                .Tick()); // D-160: read-only health report (full backpacks, hub leash, stale hubs, stuck depots)
        Run("BackpackVisual", () => BackpackVisual.Tick());
        Run("BackpackPickup", () => BackpackPickup.Tick()); // T-008c: wood / ores / scrap within 50 m into the backpack
        Run("TrollOrders", () => TrollOrders.Tick()); // D-065: attack key (Mouse 4)
        Run("TrollCommands", () => TrollCommands.Tick()); // D-119: far trolls sent to die from the My trolls tab
        Run("TrollGuard", () => TrollGuard.Tick()); // D-065 / D-084: creatures going for the player near a troll
        Run("TrollHome", () => TrollHome.Tick()); // T-008e: slippers off -> own trolls wait at the bed
        Run("HubPlacement", () => HubPlacement.Tick()); // D-135: set bonus active once -> Troll Hub unlocked
        Run("HubTabs",
            () => HubTabs
                .Tick()); // 2026-11-04: Costume / Troll Hub / troll tabs open when their first-time gate is met
        Run("HubKeepOut", () => HubKeepOut.Tick()); // 2026-12-11: a troll inside the hubs stone is put on its platform
        Run("HubSpeed", () => HubSpeed.Tick()); // D-135: half-speed notice
        Run("HubSignMenu", () => HubSignMenu.Tick()); // D-135: Escape closes the sign editor
        Run("TrollFollowTimeout", () => TrollFollowTimeout.Tick()); // D-239: follow ends after 30 s without a command
        Run("TrollIdle", () => TrollIdle.Tick()); // D-062: no job for 2 min -> farms on its own
        Run("RideRecovery",
            () => RideRecovery.Tick()); // T-213: after a relog during a ride the troll is freed and sent back to work
    }

    private void OnDestroy()
    {
        if (_cfgWatcher != null)
        {
            _cfgWatcher.Dispose();
            _cfgWatcher = null;
        }

        if (_installer != null)
        {
            _installer.Uninstall();
            _installer = null;
        }

        ModLog.Verbose($"Plugin: destroyed (tick {Environment.TickCount})");
    }

    private static void RuleSink(string message)
    {
        int ret = message.IndexOf(": returns", StringComparison.Ordinal);
        int open = message.IndexOf('(');
        string keyText = message;
        if (ret > 0)
        {
            keyText = message.Substring(0, ret) + ":returns";
        }
        else if (open > 0)
        {
            keyText = message.Substring(0, open);
        }
        else
        {
            // nothing else to do for this case
        }

        string key = "rule:" + keyText;

        if (RuleLog.IsOn())
        {
            ModLog.Every(key, RepeatSeconds, message);
        }
    }

    // 1) embedded in the DLL (Kydl.Mod.targets embeds Assets\<bundle>; read fully into memory: LoadFromStream breaks
    // once the stream
    //    is disposed), 2) the file next to the DLL (the Gale test profile gets both). No bundle at all is normal for a
    //    new mod.
    private static AssetBundle LoadBundle()
    {
        var asm = typeof(Plugin).Assembly;
        AssetBundle bundle = FromResources(asm) ?? FromFile(asm);
        if (RuleLog.IsOn() && ModLog.IsDue("Plugin.LoadBundle:297", RuleLog.StatusSeconds))
        {
            ModLog.Every("Plugin.LoadBundle:297", RuleLog.StatusSeconds, $"Plugin.LoadBundle: returns {bundle}");
        }

        return bundle;
    }

    // The bundle embedded in the DLL; null when there is none or it could not be loaded.
    private static AssetBundle FromResources(Assembly asm)
    {
        AssetBundle loaded = null;
        foreach (string res in asm.GetManifestResourceNames())
        {
            if (loaded != null || (res != BundleName && !res.EndsWith("." + BundleName, StringComparison.Ordinal)))
            {
                continue;
            }

            using (Stream stream = asm.GetManifestResourceStream(res))
            {
                using (var ms = new MemoryStream())
                {
                    if (stream != null)
                    {
                        stream.CopyTo(ms);
                    }

                    loaded = AssetBundle.LoadFromMemory(ms.ToArray());
                    if (loaded != null)
                    {
                        ModLog.Verbose("Plugin: bundle '" + BundleName + "' loaded from the DLL (" +
                                       loaded.GetAllAssetNames().Length + " asset(s))");
                    }
                    else
                    {
                        ModLog.Warn("Plugin: the embedded bundle '" + res + "' could not be loaded");
                    }
                }
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Plugin.FromResources:339", RuleLog.StatusSeconds))
        {
            ModLog.Every("Plugin.FromResources:339", RuleLog.StatusSeconds, $"Plugin.FromResources: returns {loaded}");
        }

        return loaded;
    }

    // The bundle file next to the DLL; null when there is none.
    private static AssetBundle FromFile(Assembly asm)
    {
        string path = Path.Combine(Path.GetDirectoryName(asm.Location) ?? "", BundleName);
        AssetBundle fromFile = null;
        if (!File.Exists(path))
        {
            ModLog.Verbose("Plugin: no bundle '" + BundleName + "' (not embedded, not at " + path +
                           ") - fine until the mod has assets");
        }
        else
        {
            fromFile = AssetBundle.LoadFromFile(path);
            if (fromFile == null)
            {
                ModLog.Warn("Plugin: bundle file " + path + " could not be loaded");
            }
            else
            {
                ModLog.Verbose("Plugin: bundle loaded from " + path);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("Plugin.FromFile:370", RuleLog.StatusSeconds))
        {
            ModLog.Every("Plugin.FromFile:370", RuleLog.StatusSeconds, $"Plugin.FromFile: returns {fromFile}");
        }

        return fromFile;
    }

    private static void Meter(string name, double ms)
    {
        double t;
        double w;
        TickTotal.TryGetValue(name, out t);
        TickWorst.TryGetValue(name, out w);
        TickTotal[name] = t + ms;
        if (ms > w)
        {
            TickWorst[name] = ms;
        }

        if (ms > SlowTickMs)
        {
            ModLog.Warn("Plugin: tick " + name + " took " + ms.ToString("F1", CultureInfo.InvariantCulture) + " ms in one frame");
        }

        if (Time.time < _nextTickStats || !ModLog.DebugOn)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Plugin.Meter:398", RuleLog.StatusSeconds))
            {
                ModLog.Every("Plugin.Meter:289", RuleLog.StatusSeconds,
                    $"Plugin.Meter: returns - inputs (name={name}, ms={ms})");
            }

            return;
        }

        _nextTickStats = Time.time + StatsSeconds;
        var sb = new StringBuilder();
        double all = 0;
        foreach (KeyValuePair<string, double> kv in TickTotal)
        {
            all += kv.Value;
        }

        foreach (KeyValuePair<string, double> kv in TickTotal)
        {
            if (kv.Value >= all * WorthATenth || TickWorst[kv.Key] > WorthListingMs)
            {
                sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value.ToString("F1", CultureInfo.InvariantCulture)).Append(" ms (worst ")
                    .Append(TickWorst[kv.Key].ToString("F1", CultureInfo.InvariantCulture)).Append(')');
            }
        }

        ModLog.Verbose("Plugin: ticks of the last 5 s took " + all.ToString("F1", CultureInfo.InvariantCulture) + " ms in total;" + sb);
        TickTotal.Clear();
        TickWorst.Clear();
    }

    private static ProfilerMarker MarkerFor(string name)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Plugin.MarkerFor", RuleLog.StatusSeconds))
        {
            ModLog.Every("Plugin.MarkerFor", RuleLog.StatusSeconds, $"Plugin.MarkerFor(name={name}, {Markers.Count} marker(s) made)");
        }

        ProfilerMarker m;
        if (!Markers.TryGetValue(name, out m))
        {
            m = new ProfilerMarker("SteveTheTroll." + name);
            Markers[name] = m;
        }

        ProfilerMarker returnedAtMarker = m;
        if (RuleLog.IsOn() && ModLog.IsDue("Plugin.MarkerFor:ret", RuleLog.StatusSeconds))
        {
            ModLog.Every("Plugin.MarkerFor:ret", RuleLog.StatusSeconds, $"Plugin.MarkerFor: returns {returnedAtMarker} (name={name})");
        }

        return returnedAtMarker;
    }

    private static void Run(string name, Action tick)
    {
        // 2026-11-27: the tick is a ProfilerMarker (visible when a Unity profiler is attached to a development player;
        // a no-op in the release game) and, while the lab asked for it (TickStatsBook.Enabled, stt.tickStatsStart), one
        // sample of TickStats (time, allocated bytes, whether a GC ran). Off: one bool test.
        ProfilerMarker marker = MarkerFor(name);
        bool record = TickStatsBook.Enabled;
        long heapBefore = record ? GC.GetTotalMemory(false) : 0L;
        int collectionsBefore = record ? GC.CollectionCount(0) : 0;
        TickClock.Reset();
        TickClock.Start();
        marker.Begin();
        try
        {
            tick();
            TickClock.Stop();
            marker.End();
            double ms = TickClock.Elapsed.TotalMilliseconds;
            if (record)
            {
                TickStatsBook.Record(name, ms, GC.GetTotalMemory(false) - heapBefore,
                    GC.CollectionCount(0) != collectionsBefore);
            }

            Meter(name, ms);
        }
        catch (Exception e)
        {
            TickClock.Stop();
            marker.End();
            float last;
            if (TickErrorAt.TryGetValue(name, out last) && Time.time - last < ErrorPauseSeconds)
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Plugin.Run:489", RuleLog.StatusSeconds))
                {
                    ModLog.Every("Plugin.Run:330", RuleLog.StatusSeconds,
                        $"Plugin.Run: returns - inputs (name={name}, tick={tick})");
                }

                return;
            }

            TickErrorAt[name] = Time.time;
            ModLog.Error("Plugin: " + name + " failed: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
        }
    }
}
