// TrollSaddle.Diagnostics.cs - The test sampling of the saddle (a part of TrollSaddle, split out of it, release gate G04)

using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>The test sampling of the saddle (a part of TrollSaddle, split out of it, release gate G04).</summary>
internal sealed partial class TrollSaddle
{
    private const float WorthJudging = 0.004f;
    private const float StallFactor = 0.25f;

    private const float JumpFactor = 2.5f;

    /// Lab only: start / stop collecting (LateUpdate, after the rider was pinned to the seat).
    internal void Sample(bool on)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.Sample", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.Sample", RuleLog.StatusSeconds, $"TrollSaddle.Sample(on={on})");
        }

        _sampling = on;
        _samples = 0;
        _camFrames = 0;
        _camSteps.Clear();
        _camStutter = 0;
        _camSum = _camSumSq = _camMax = 0f;
        if (on && _probe == null)
        {
            _probe = gameObject.AddComponent<CameraProbe>();
            _probe.Owner = this;
        }
        else if (!on && _probe != null)
        {
            Destroy(_probe);
            _probe = null;
        }
        else
        {
            // nothing else to do for this case
        }

        _gapMax = 0f;
        _stepMax = 0f;
        _anchorGapMax = 0f;
        _anchorGapAttackMax = 0f;
        AttackFrames = 0;
        _speedMax = 0f;
        Tilt.Reset();
        Still.Reset();
        _big.Length = 0;
        _bigCount = 0;
        _sampleStart = Time.time;
    }

    internal string SampleReport()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollSaddle.SampleReport: entered (tick {Environment.TickCount})");
        }

        _camFrames = _camSteps.Count;
        var sorted = new List<float>(_camSteps);
        sorted.Sort();
        float median =
            sorted.Count > 0
                ? sorted[sorted.Count / 2]
                : 0f; // the MEDIAN step (one camera jump at the start must not spoil it)
        float sd = Deviation(out int counted);
        _camStutter = CountStutter(median);
        _camMax = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;
        string cam = CameraText(median, sd, counted);
        string report =
            $"rider off the seat by at most {GapCm:F1} cm, seat off the bone by at most {AnchorGapCm:F1} cm (while " +
            $"attacking {AnchorGapAttackCm:F1} cm in {AttackFrames} frames), rider lean off the seat's lean by " +
            $"at most {Tilt.GapDegAllMax:F1} deg in any frame and {Tilt.GapDegMax:F1} deg while attacking " +
            $"(seat leaned up to {Tilt.AnchorTiltDegMax:F1} deg, rider up to {Tilt.RiderTiltDegMax:F1} " +
            $"deg), root drift with no input {Still.DriftCm:F0} cm ({Still.Last}), biggest jump " +
            $"between two frames {StepCm:F1} cm (in the troll frame), {_samples} frames; jumps " +
            $"over 4 cm: {_bigCount}{_big}{cam}";
        if (ModLog.DebugOn)
        {
            ModLog.Every("TrollSaddle.SampleReport:160", RuleLog.StatusSeconds,
                $"TrollSaddle.SampleReport: returns report of {report.Length} characters over {_samples} frame(s)");
        }

        return report;
    }

    // T-217 R8: the spread is the standard deviation of the camera steps after the first 30 frames (the mount's camera
    // swing). Expected outcome: the deviation, and how many frames were counted.
    private float Deviation(out int counted)
    {
        float sum = 0f;
        float sumSq = 0f;
        counted = 0;
        for (int i = 30; i < _camSteps.Count; i++)
        {
            sum += _camSteps[i];
            sumSq += _camSteps[i] * _camSteps[i];
            counted++;
        }

        float average = counted > 0 ? sum / counted : 0f;
        float sd = counted > 1 ? Mathf.Sqrt(Mathf.Max(0f, sumSq / counted - average * average)) : 0f;
        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.Deviation:105", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.Deviation:105", RuleLog.StatusSeconds,
                $"TrollSaddle.Deviation: returns {sd} - counted {counted}");
        }

        return sd;
    }

    // Camera steps (after the first 30 frames) under a quarter or over 2.5x the median.
    private int CountStutter(float median)
    {
        int stutter = 0;
        for (int i = 30; i < _camSteps.Count; i++)
        {
            float d = _camSteps[i];
            if (median > WorthJudging && (d < median * StallFactor || d > median * JumpFactor))
            {
                stutter++;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.CountStutter:127", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.CountStutter:127", RuleLog.StatusSeconds,
                $"TrollSaddle.CountStutter: returns {stutter} - inputs (median={median})");
        }

        return stutter;
    }

    // The camera part of the report.
    private string CameraText(float median, float sd, int counted)
    {
        Rigidbody rb = _troll != null ? _troll.GetComponent<Rigidbody>() : null;
        Rigidbody pb = Player.m_localPlayer != null ? Player.m_localPlayer.GetComponent<Rigidbody>() : null;
        string cam =
            $" | camera moved {median * 100f:F2} cm per frame (median; standard deviation {sd * 100f:F2} cm " +
            $"over {counted} frames, biggest {_camMax * 100f:F2} cm), stutter frames (under a quarter or over " +
            $"2.5x the median) {_camStutter} of {_camFrames}; troll body " +
            $"interpolation {(rb != null ? rb.interpolation.ToString() : "none")}, player body " +
            $"interpolation {(pb != null ? pb.interpolation.ToString() : "none")}, fixed " +
            $"step {Time.fixedDeltaTime * 1000f:F0} ms, vsync {QualitySettings.vSyncCount}";
        if (RuleLog.IsOn() && RuleLog.Due("TrollSaddle.CameraText:148", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollSaddle.CameraText:148", RuleLog.StatusSeconds,
                $"TrollSaddle.CameraText: returns {cam} - inputs (median={median}, sd={sd}, " +
                $"counted={counted})");
        }

        return cam;
    }
}
