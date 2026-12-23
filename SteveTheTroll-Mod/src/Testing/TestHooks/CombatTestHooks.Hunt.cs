// CombatTestHooks.Hunt.cs - 2026-12-12: TestLab hooks for the rage rules of the user (tests rage-protects-owner*, ...

using System;
using KydlCore.Common;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     2026-12-12: TestLab hooks for the rage rules of the user (tests rage-protects-owner*, rage-kills-then-follows).
/// </summary>
internal static partial class CombatTestHooks
{
    /// How many creatures of this prefab are alive now (a killed creature is destroyed, so a test cannot keep its
    /// handle). Expected outcome: 0 for an unknown prefab.
    [TestHook("stt.liveCount")]
    private static int LiveCount(string prefab)
    {
        int alive = 0;
        foreach (Character ch in Character.GetAllCharacters())
        {
            if (ch != null && !ch.IsDead() && ch.name.StartsWith(prefab, StringComparison.Ordinal))
            {
                alive++;
            }
        }

        if (Time.time >= _nextNearLog)
        {
            _nextNearLog = Time.time + 1f;
            ModLog.Info($"CombatTestHooks.liveCount: {alive} alive of {prefab}");
        }

        return alive;
    }

    /// True when the troll is within `metres` (flat) of the local player. Expected outcome: false for a missing troll
    /// or player.
    [TestHook("stt.trollWithinOfPlayer")]
    private static bool TrollWithinOfPlayer(GameObject troll, float metres)
    {
        Player player = Player.m_localPlayer;
        float flat = -1f;
        bool within = false;
        if (troll != null && player != null)
        {
            Vector3 d = troll.transform.position - player.transform.position;
            d.y = 0f;
            flat = d.magnitude;
            within = flat <= metres;
        }

        if (Time.time >= _nextNearLog)
        {
            _nextNearLog = Time.time + 1f;
            ModLog.Info(
                $"CombatTestHooks.trollWithinOfPlayer: {troll} is {flat:F1} m from the player (limit {metres})");
        }

        return within;
    }
}
