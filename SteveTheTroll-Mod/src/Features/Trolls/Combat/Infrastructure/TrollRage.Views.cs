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
    /// A small red light at the troll's chest: enough to show the rage, nothing big or shiny.
    private void BuildAura()
    {
        if (ModSettings.RageAuraIntensity.Value <= 0f)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRage.BuildAura:off", 2d))
            {
                ModLog.Every("TrollRage.BuildAura:off", 2d,
                    $"TrollRage.BuildAura: no glow - intensity {ModSettings.RageAuraIntensity.Value}");
            }

            return;
        }

        _aura = new GameObject("StT_RageAura");
        _aura.transform.SetParent(transform, false);
        _aura.transform.localPosition = new Vector3(0f, AuraHeight, 0f);
        _light = _aura.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.range = AuraRange;
        _light.shadows = LightShadows.None;
        _light.color = new Color(ModSettings.RageAuraRed.Value / 255f, ModSettings.RageAuraGreen.Value / 255f,
            ModSettings.RageAuraBlue.Value / 255f);
        _light.intensity = ModSettings.RageAuraIntensity.Value;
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

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRage.StateOf: {troll} is {state} (time {Time.time})");
        }

        return state;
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
            ModLog.Verbose($"TrollRage.TargetOf: {troll} -> {RuleLog.Shown(target)}, swings {swings}, " +
                           $"secondary {secondary}");
        }

        return target;
    }
}
