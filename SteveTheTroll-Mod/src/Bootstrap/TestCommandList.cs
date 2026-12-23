// TestCommandList.cs - The stt_ console commands, only for the developer

using System;
using BepInEx.Bootstrap;
using KydlCore.Common;
using SteveTheTroll.Testing.Commands;

namespace SteveTheTroll.Bootstrap;

/// <summary>The stt_ console commands, only for the developer.</summary>
internal static class TestCommandList
{
    /// Adds them while the developer's KydlTools is loaded.
    internal static void Add()
    {
        if (Chainloader.PluginInfos.ContainsKey(Plugin.KydlToolsGuid))
        {
            KyCommands.Add(new BuildDumpCommand()); // T-008b: stt_dumpbuild (backpack model)
            KyCommands.Add(new ClearCommand()); // D-093: stt_clear (clean test area)
            KyCommands.Add(new ClearDepotsCommand()); // D-104: stt_cleardepots (start clean)
            KyCommands.Add(new LevelGroundCommand()); // D-105: stt_levelground (repair)
            KyCommands.Add(new ComingPreviewCommand()); // D-058 preview: stt_coming [name]
            KyCommands.Add(new FillBackpackCommand()); // D-064 test: stt_fillbackpack [item]
            ModLog.Verbose(
                $"TestCommandList: KydlTools is loaded - console commands stt_dumpbuild, stt_clear, stt_cleardepots, " +
                $"stt_levelground, stt_coming, stt_fillbackpack registered (tick {Environment.TickCount})");
        }
        else
        {
            ModLog.Verbose(
                $"TestCommandList: KydlTools is not loaded - no stt_ console commands (tick {Environment.TickCount})");
        }
    }
}
