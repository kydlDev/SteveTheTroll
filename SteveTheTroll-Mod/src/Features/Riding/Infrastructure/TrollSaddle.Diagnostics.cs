using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>The test sampling of the saddle (a part of TrollSaddle, split out of it, release gate G04).</summary>
internal sealed partial class TrollSaddle
{
    /// Lab only: start / stop collecting (LateUpdate, after the rider was pinned to the seat).
    internal void Sample(bool on)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollSaddle.Sample", 2d))
        {
            ModLog.Every("TrollSaddle.Sample", 2d, $"TrollSaddle.Sample(on={on})");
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
        // T-217 R8: the spread was printed but never computed (always 0.00). It is the standard deviation of the camera
        // steps after the first 30 frames (the mount's camera swing)
        float sum = 0f, sumSq = 0f;
        int counted = 0;
        for (int i = 30; i < _camSteps.Count; i++)
        {
            sum += _camSteps[i];
            sumSq += _camSteps[i] * _camSteps[i];
            counted++;
        }

        float average = counted > 0 ? sum / counted : 0f;
        float sd = counted > 1 ? Mathf.Sqrt(Mathf.Max(0f, sumSq / counted - average * average)) : 0f;
        _camStutter = 0;
        _camMax = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;
        for (int i = 30; i < _camSteps.Count; i++)
        {
            float d = _camSteps[i];
            if (median > 0.004f && (d < median * 0.25f || d > median * 2.5f))
            {
                _camStutter++;
            }
        }

        Rigidbody rb = _troll != null ? _troll.GetComponent<Rigidbody>() : null;
        Rigidbody pb = Player.m_localPlayer != null ? Player.m_localPlayer.GetComponent<Rigidbody>() : null;
        string cam =
            $" | camera moved {median * 100f:F2} cm per frame (median; standard deviation {sd * 100f:F2} cm " +
            $"over {counted} frames, biggest {_camMax * 100f:F2} cm), stutter frames (under a quarter or over " +
            $"2.5x the median) {_camStutter} of {_camFrames}; troll body " +
            $"interpolation {(rb != null ? rb.interpolation.ToString() : "none")}, player body " +
            $"interpolation {(pb != null ? pb.interpolation.ToString() : "none")}, fixed " +
            $"step {Time.fixedDeltaTime * 1000f:F0} ms, vsync {QualitySettings.vSyncCount}";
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
            ModLog.Every("TrollSaddle.SampleReport:160", 2d,
                $"TrollSaddle.SampleReport: returns report of {report.Length} characters over {_samples} frame(s)");
        }

        return report;
    }
}
