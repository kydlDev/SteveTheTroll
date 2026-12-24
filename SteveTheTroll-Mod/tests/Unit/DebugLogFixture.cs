// DebugLogFixture.cs - runs every unit test with the pure code's debug log switched on.

using System;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     Switches RuleLog on (into a sink that drops the text) for the whole unit test run, so every test also runs the
///     debug log lines of the code it calls: a log line that throws, or that changes a result, fails the test that
///     reaches it. Players run with the debug log off, the user's bug reports with it on - both must decide the same.
/// </summary>
[SetUpFixture]
public sealed class DebugLogFixture
{
    private Func<bool> _oldDebugOn;
    private Action<string> _oldSink;

    [OneTimeSetUp]
    public void SwitchOn()
    {
        _oldSink = RuleLog.Sink;
        _oldDebugOn = RuleLog.DebugOn;
        RuleLog.Sink = _ => { };
        RuleLog.DebugOn = () => true;
    }

    [OneTimeTearDown]
    public void SwitchBack()
    {
        RuleLog.Sink = _oldSink;
        RuleLog.DebugOn = _oldDebugOn;
    }
}
