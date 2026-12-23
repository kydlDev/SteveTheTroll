// RuleLogSink.cs - Where the lines of the pure code go: the mod log, one line for each place every 2 s

using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;

namespace SteveTheTroll.Bootstrap;

/// <summary>Where the lines of the pure code go: the mod log, one line for each place every 2 s.</summary>
internal static class RuleLogSink
{
    private const double RepeatSeconds = 2d;

    /// The debug log setting switches the lines on and off.
    internal static void Connect()
    {
        RuleLog.Sink = Write;
        RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;
        ModLog.Verbose($"RuleLogSink.Connect: the pure code logs here, on now {RuleLog.IsOn()}");
    }

    private static void Write(string message)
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
}
