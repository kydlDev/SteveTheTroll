// TrollRage.Views.cs - The rage's glow and the read-outs the lab tests ask for (kept out of TrollRage for the ...

using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>
///     The rage's glow and the read-outs the lab tests ask for (kept out of TrollRage for the class size).
/// </summary>
internal sealed partial class TrollRage
{
    private const float ColorChannel = 255f;

    private bool _forced;
    private const float OutlineSeconds = 0.05f; // the pulse needs no more than 20 steps a second

    private KyOutline _outline;
    private float _nextOutline;

    /// D-238 tests (stt.rageAura): how many body renderers carry the outline now. Expected outcome: 0 when the troll
    /// does not rage.
    internal int OutlineRenderers => _outline == null ? 0 : _outline.RendererCount;

    /// The rage aura: a red outline around the troll like the one FocusFollowedPlayer draws (KydlCore's KyOutline,
    /// RageAuraWidth), and a red light at its chest that is off unless asked for (RageAuraIntensity, RageAuraSize,
    /// RageAuraHeight). Every value is read again each frame, so the F7 menu changes it while the troll rages.
    private void BuildAura()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.BuildAura", RuleLog.StatusSeconds,
                $"TrollRage.BuildAura: aura for {gameObject.name}");
        }

        _aura = new GameObject("StT_RageAura");
        _aura.transform.SetParent(transform, false);
        _light = _aura.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.shadows = LightShadows.None;
        UpdateAura();
    }

    /// The F7 preview (RagePreview): the troll rages and keeps raging, no enemy needed.
    internal static void Force(Character troll, Player owner)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.Force", RuleLog.StatusSeconds, $"TrollRage.Force(troll={troll}, owner={owner})");
        }

        if (troll == null || owner == null || troll.GetComponent<TrollRage>() != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollRage.Force:41", RuleLog.StatusSeconds,
                    $"TrollRage.Force: returns - inputs (troll={troll}, owner={owner})");
            }

            return;
        }

        int id = troll.gameObject.GetInstanceID();
        States.TryGetValue(id, out RageState before);
        States[id] = RageRules.Begin(before, Time.time, ModSettings.RageSeconds.Value);
        TrollRage rage = troll.gameObject.AddComponent<TrollRage>();
        rage._owner = owner.GetPlayerID();
        rage._forced = true;
        rage.NoteBefore(troll);
    }

    /// The red the settings describe, as a colour.
    private static Color AuraColor()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.AuraColor", RuleLog.StatusSeconds,
                $"TrollRage.AuraColor: red={ModSettings.RageAuraRed.Value}");
        }

        return new Color(ModSettings.RageAuraRed.Value / ColorChannel, ModSettings.RageAuraGreen.Value / ColorChannel,
            ModSettings.RageAuraBlue.Value / ColorChannel);
    }

    /// Every frame of a rage: outline and light follow the settings, with the pulse.
    private void UpdateAura()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TrollRage.UpdateAura", RuleLog.StatusSeconds,
                $"TrollRage.UpdateAura: aura of {gameObject.name}");
        }

        float depth = ModSettings.RageAuraPulse.Value;
        float pulse = 1f - depth + depth * Mathf.Sin(Time.time * ModSettings.RageAuraPulseSpeed.Value);
        Color color = AuraColor();
        if (_light != null)
        {
            float intensity = ModSettings.RageAuraIntensity.Value;
            _light.enabled = intensity > 0f;
            _light.color = color;
            _light.range = ModSettings.RageAuraSize.Value;
            _light.intensity = intensity * pulse;
            _aura.transform.localPosition = new Vector3(0f, ModSettings.RageAuraHeight.Value, 0f);
        }

        if (Time.time >= _nextOutline)
        {
            _nextOutline = Time.time + OutlineSeconds;
            Color shown = color * pulse;
            shown.a = 1f;
            _outline = KyOutline.Show(gameObject, shown, ModSettings.RageOutlineWidth,
                ModSettings.RageAuraThroughWalls.Value);
        }
    }

    /// D-238 tests (stt.rageState): "raging" while a TrollRage is on the troll, "locked" while it is calm and the lock
    /// after the hard limit still runs, else "calm". Expected outcome: "calm" for a troll that never raged.
    internal static string StateOf(Character troll)
    {
        string state = "calm";
        if (IsRaging(troll))
        {
            state = "raging";
        }
        else if (troll != null && States.TryGetValue(troll.gameObject.GetInstanceID(), out RageState clock) &&
                 Time.time < clock.LockedUntil)
        {
            state = "locked";
        }
        else
        {
            // nothing else to do for this case
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.StateOf: {troll} is {state} (time {Time.time})");
        }

        string stateOf = state;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.StateOf: returns {stateOf}");
        }

        return stateOf;
    }

    /// D-238 tests (stt.rageTarget / stt.rageSwings): the creature the rage goes for and its swings so far (primary and
    /// secondary together, secondary on its own). Expected outcome: null target and 0 swings when not raging.
    internal static Character TargetOf(Character troll, out int swings, out int secondary)
    {
        TrollRage rage = troll != null ? troll.GetComponent<TrollRage>() : null;
        swings = rage != null ? rage._swings : 0;
        secondary = rage != null ? rage._secondarySwings : 0;
        Character target = rage != null ? rage._target : null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.TargetOf: {troll} -> {RuleLog.Shown(target)}, swings {swings}, secondary " +
                           $"{secondary}");
        }

        Character targetOf = target;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.TargetOf: returns {targetOf}");
        }

        return targetOf;
    }
}
