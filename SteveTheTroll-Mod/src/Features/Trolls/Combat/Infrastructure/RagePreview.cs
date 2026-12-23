// RagePreview.cs - 2026-12-12 (user): "a way to spawn a troll in rage mode so I can adjust its aura range ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     2026-12-12 (user): "a way to spawn a troll in rage mode so I can adjust its aura range and everything". The F7
///     switch RageAuraPreview: on = a tame troll of the player stands 8 m in front and stays enraged (no enemy needed),
///     so every RageAura value shows at once; off = the troll is removed again. The troll is not saved with the world.
/// </summary>
internal static class RagePreview
{
    private const float AboveGround = 0.5f;

    private const float Ahead = 8f;
    private const float RetrySeconds = 2f;

    private static Character _troll;
    private static float _nextTry;

    /// Once per frame from the plugin: makes or removes the preview troll to match the switch.
    internal static void Tick()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("RagePreview.Tick", RuleLog.StatusSeconds,
                $"RagePreview.Tick: preview switch is {ModSettings.RageAuraPreview.Value}");
        }

        bool want = ModSettings.RageAuraPreview.Value;
        bool have = _troll != null && !_troll.IsDead();
        Player player = Player.m_localPlayer;
        bool missing = want && !have;
        bool inWorld = player != null && ZNetScene.instance != null;
        if (missing && inWorld && Time.time >= _nextTry)
        {
            _nextTry = Time.time + RetrySeconds;
            _troll = Spawn(player);
        }
        else if (!want && _troll != null)
        {
            ZNetScene.instance.Destroy(_troll.gameObject);
            _troll = null;
        }
        else
        {
            // nothing else to do for this case
        }
    }

    private static Character Spawn(Player player)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RagePreview.Spawn(player={player})");
        }

        GameObject prefab = ZNetScene.instance.GetPrefab(TrollTaming.TrollPrefab);
        if (prefab == null)
        {
            ModLog.Info($"RagePreview: the troll prefab {TrollTaming.TrollPrefab} is missing, no preview troll");
            return null;
        }

        Vector3 at = player.transform.position + player.transform.forward * Ahead;
        at.y = ZoneSystem.instance.GetGroundHeight(at) + AboveGround;
        GameObject go = Object.Instantiate(prefab, at, Quaternion.identity);
        Tameable tame = go.GetComponent<Tameable>();
        if (tame != null)
        {
            AccessTools.Method(typeof(Tameable), "Tame").Invoke(tame, null);
        }

        Character troll = go.GetComponent<Character>();
        if (troll == null || !TrollTaming.SetOwner(troll, player))
        {
            Object.Destroy(go);
            ModLog.Info($"RagePreview: the preview troll could not be tamed for {player.GetPlayerName()}, removed");
            return null;
        }

        ZNetView view = go.GetComponent<ZNetView>();
        if (view != null && view.IsValid())
        {
            view.GetZDO().Persistent = false;
        }

        TrollRage.Force(troll, player);
        ModLog.Info(
            "RagePreview: an enraged preview troll stands " + Ahead + " m in front of " + player.GetPlayerName());
        Character spawnResult = troll;
        if (RuleLog.IsOn())
        {
            ModLog.Every("RagePreview.Spawn:76", RuleLog.StatusSeconds, $"RagePreview.Spawn: returns {spawnResult}");
        }

        return spawnResult;
    }
}
