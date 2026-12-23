// Plugin.cs - SteveTheTroll: Steve the Troll plush slippers (utility item, troll powers) and later a ...

using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Infrastructure;
using SteveTheTroll.Ui;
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
public sealed class Plugin : BaseUnityPlugin, IDisposable
{
    // ModGuid never changes after the first release. ModVersion = manifest.json version_number = newest CHANGELOG
    // heading (tests check it).
    internal const string ModGuid = "com.kydldev.SteveTheTroll";
    internal const string KydlToolsGuid = "com.kydldev.KydlTools";
    internal const string ModName = "SteveTheTroll";
    internal const string ModVersion = "2.0.6";

    internal const string BundleName = "stevethetroll";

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
                    File.GetLastWriteTime(typeof(Plugin).Assembly.Location)
                        .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                    ")");

        RuleLogSink.Connect(); // PROJECT_RULES 8

        // the UI kit, the input lock and the hub come from KydlCore (it logs through its own log)

        ModSettings.Bind(Config);

        int adminShared =
            KyNetwork.ShareAdminOnly(ModSync.Sync,
                Config); // network check + server-decided settings (KydlCore KyNetwork)
        _cfgWatcher = new ConfigReloader(Config);
        Loc.Register(UiText.En);
        Loc.Register(HubText.En); // D-135: Troll Hub + its sign menu

        // PROJECT_RULES 11: the prefabs of a part that is off at start are not added at all (switching it ON later
        // needs a restart); the features (Bootstrap.ModInstaller) switch their tabs, KY-Items entries and ticks live
        Bundle = KyBundles.Load(Plugin.BundleName);
        ModContent content = ModContent.Install();

        new Harmony(ModGuid)
            // the patches are declared in src/Integrations/Harmony (MIGRATION_DECISIONS A5)
            .PatchAll(typeof(Plugin).Assembly);
        _installer = new ModInstaller(Config, content);
        bool installed =
            _installer.Install(); // the KY hub page (F6) + the five features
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
        TestCommandList.Add();
        ModLog.Verbose($"Plugin: Awake finished (Harmony patches applied) (tick {Environment.TickCount})");
    }

    private void Update()
    {
        if (RuleLog.Due("Plugin.Update", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Plugin.Update", RuleLog.StatusSeconds,
                $"Plugin.Update: entered (tick {Environment.TickCount})");
        }

        if (_cfgWatcher != null)
        {
            _cfgWatcher.Tick();
        }

        if (!ModSettings.On)
        {
            if (RuleLog.Due("Plugin.Update:198", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Plugin.Update:198", RuleLog.StatusSeconds,
                    $"Plugin.Update: returns (tick {Environment.TickCount})");
            }

            return;
        }

        if (!TrollsFeature.Running)
        {
            // every tick below belongs to the trolls feature (taming, farming, backpack, orders, map pins, hubs)
            if (RuleLog.Due("Plugin.Update:211", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Plugin.Update:211", RuleLog.StatusSeconds,
                    $"Plugin.Update: returns (tick {Environment.TickCount})");
            }

            return;
        }

        ModTicks.World();
        ModTicks.Work();
        ModTicks.Hubs();
        ModTicks.Orders();
    }

    private void OnDestroy()
    {
        Dispose();
        if (_installer != null)
        {
            _installer.Uninstall();
            _installer = null;
        }

        ModLog.Verbose($"Plugin: destroyed (tick {Environment.TickCount})");
    }

    /// <summary>Releases what the plugin owns: the watcher of the config file.</summary>
    public void Dispose()
    {
        bool had = _cfgWatcher != null;
        _cfgWatcher?.Dispose();
        _cfgWatcher = null;
        ModLog.Verbose($"Plugin.Dispose: config watcher {(had ? "disposed" : "was not set")}");
    }
}
