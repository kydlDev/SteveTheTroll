// ApproachEdgeTests.cs - The exact limits of the approach (D-170) and the debug lines of its timer: what the ...

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     The exact limits of the approach (D-170) and the debug lines of its timer: what the mutation test showed nobody
///     checked (per-file limit 85 %, user 2026-12-22).
/// </summary>
[TestFixture]
public class ApproachEdgeTests
{
    private readonly List<string> _lines = new();
    private Func<bool> _oldDebugOn;
    private Action<string> _oldSink;

    [SetUp]
    public void Capture()
    {
        _oldSink = RuleLog.Sink;
        _oldDebugOn = RuleLog.DebugOn;
        _lines.Clear();
        RuleLog.Sink = _lines.Add;
        RuleLog.DebugOn = () => true;
        // the pacing of RuleLog is shared by the whole run: a line another test wrote a moment ago would be left out
        ((IDictionary)typeof(RuleLog).GetField("LastWritten", BindingFlags.NonPublic | BindingFlags.Static)
            .GetValue(null)).Clear();
    }

    [TearDown]
    public void Back()
    {
        RuleLog.Sink = _oldSink;
        RuleLog.DebugOn = _oldDebugOn;
    }

    [Test]
    public void ExactlyTheSlackAway_StillCountsAsRightAtIt()
    {
        Assert.That(ApproachRules.Decide(false, 2f + ApproachRules.AtItSlack, 2f, 99f),
            Is.EqualTo(ApproachAction.AtTarget));
    }

    [Test]
    public void ExactlyTheSmallestGain_DoesNotCountAsCloser()
    {
        var meter = new ApproachMeter();
        meter.Update(1f, 0.1f);

        float stuck = meter.Update(1f - ApproachRules.CloserBy, 0.25f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stuck, Is.EqualTo(0.25f));
            Assert.That(meter.LastDistance, Is.EqualTo(1f));
        }
    }

    [Test]
    public void Meter_LogsWhatItReturns()
    {
        var meter = new ApproachMeter();
        meter.Update(5f, 0.1f);
        meter.Reset();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(_lines, Has.Some.StartsWith("ApproachMeter.Update: returns 0"));
            Assert.That(_lines, Has.Some.StartsWith("ApproachMeter.Reset: returns 0"));
        }
    }
}
