// RuleLogOnSetup.cs - 2026-12-12 (test quality, G14): every method of the pure code writes a debug log line ...

using System;
using System.Reflection;
using System.Threading;
using SteveTheTroll.Core;
using SteveTheTroll.Tests;

/// <summary>
///     2026-12-12 (test quality, G14): every method of the pure code writes a debug log line behind RuleLog.IsOn()
///     (PROJECT_RULES 8). With the log off in the unit tests, those blocks (three lines per method) never ran, so
///     coverage stood at 61% although the logic itself was tested. This switches the log on for the whole unit test
///     run: the log blocks run, every log text is built (a bad format or a null in a log line fails the test that calls
///     the method), and the lines go to a counter instead of the game's log. It stands OUTSIDE any namespace on
///     purpose: NUnit then applies it to every test of the assembly (inside a namespace it only covers the tests of
///     that namespace). It sets RuleLog twice: the copy the tests compile against and the copy ModAssembly loads from
///     the built mod DLL (the tests that reach the mod by reflection use the second one, which can be another copy of
///     the type).
/// </summary>
[SetUpFixture]
public class RuleLogOnSetup
{
    private static long _lines;

    /// <summary>How many log lines the pure code wrote during the run (so the sink is not optimised away).</summary>
    public static long Lines => Interlocked.Read(ref _lines);

    [OneTimeSetUp]
    public void LogOn()
    {
        Action<string> sink = _ => Interlocked.Increment(ref _lines);
        Func<bool> on = () => true;
        RuleLog.Sink = sink;
        RuleLog.DebugOn = on;
        SetOnLoadedCopy(sink, on);
    }

    [OneTimeTearDown]
    public void LogOff()
    {
        RuleLog.DebugOn = null;
        RuleLog.Sink = null;
        SetOnLoadedCopy(null, null);
    }

    private static void SetOnLoadedCopy(Action<string> sink, Func<bool> on)
    {
        Type type = ModAssembly.Load().GetType("SteveTheTroll.Core.RuleLog");
        if (type == null || type == typeof(RuleLog))
        {
            return;
        }

        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        type.GetProperty("Sink", all)?.SetValue(null, sink);
        type.GetProperty("DebugOn", all)?.SetValue(null, on);
    }
}
