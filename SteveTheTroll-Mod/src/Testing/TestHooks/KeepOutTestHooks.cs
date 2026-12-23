// KeepOutTestHooks.cs - 2026-12-12: samples how close a troll comes to the local player, every frame, from the ...

using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     2026-12-12: samples how close a troll comes to the local player, every frame, from the first call of
///     stt.trackGap (test keepout-walks-around-player: the 5 m circle around the player is never entered).
/// </summary>
internal sealed class GapTracker : MonoBehaviour
{
    private const float LogPause = 2f;

    internal float MinMetres = float.MaxValue;
    private float _nextLog;

    private void Update()
    {
        Player p = Player.m_localPlayer;
        if (p != null)
        {
            Vector3 d = transform.position - p.transform.position;
            d.y = 0f;
            MinMetres = Mathf.Min(MinMetres, d.magnitude);
        }

        if (Time.time >= _nextLog)
        {
            _nextLog = Time.time + LogPause;
            ModLog.Info($"GapTracker.Update: {name} closest to the player so far {MinMetres:F2} m");
        }
    }
}

/// <summary>Hooks of the keep-out tests (2026-12-12).</summary>
internal static class KeepOutTestHooks
{
    /// Starts the sampler on the troll. Expected outcome: 1 (running).
    [TestHook("stt.trackGap")]
    private static int TrackGap(GameObject troll)
    {
        GapTracker t = troll != null ? troll.GetComponent<GapTracker>() : null;
        if (t == null && troll != null)
        {
            t = troll.AddComponent<GapTracker>();
        }

        ModLog.Info($"KeepOutTestHooks.trackGap: sampler on {troll} running {t != null}");
        return t != null ? 1 : 0;
    }

    /// The closest the troll came to the player since stt.trackGap, in centimetres. Expected outcome: 0 without a
    /// sampler or before the first sample.
    [TestHook("stt.minGapCm")]
    private static int MinGapCm(GameObject troll)
    {
        GapTracker t = troll != null ? troll.GetComponent<GapTracker>() : null;
        int cm = t != null && t.MinMetres < float.MaxValue ? Mathf.RoundToInt(t.MinMetres * 100f) : 0;
        ModLog.Info($"KeepOutTestHooks.minGapCm: {troll} came {cm} cm close to the player");
        return cm;
    }

    /// <summary>
    ///     2026-12-12: the slippers start the farm-at-once window of idle trolls (TrollIdle.ResumeNow, 60 s), so a test
    ///     troll walks off to a tree. This ends the window. Expected outcome: the seconds that were left.
    /// </summary>
    [TestHook("stt.noResume")]
    private static float NoResume()
    {
        return TrollIdle.CancelResume();
    }
}
