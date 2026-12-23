// RageTestHooks.cs - D-238 (user 2026-12-11): hooks of the rage tests (rage-near-troll, rage-near-owner,

using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     D-238 (user 2026-12-11): hooks of the rage tests (rage-near-troll, rage-near-owner,
///     meta-rage-out-of-range-fails). They only READ the real rage (TrollRage) and the speed the game applied
///     (TamedTrollSpeed): nothing here starts or ends a rage.
/// </summary>
internal static class RageTestHooks
{
    private const float AuraMinIntensity = 0.1f;
    private const int SpeedTolerancePermille = 5;

    /// "raging", "locked" (calm, the lock after the hard limit still runs) or "calm".
    [TestHook("stt.rageState")]
    private static string RageState(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        string state = c != null ? TrollRage.StateOf(c) : "no troll";
        ModLog.Info($"RageTestHooks: rage state of {RuleLog.Shown(c)} - {state}");
        return state;
    }

    /// The prefab name of the creature the rage goes for ("" = none or not raging).
    [TestHook("stt.rageTarget")]
    private static string RageTarget(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        Character target = TrollRage.TargetOf(c, out int swings, out int secondary);
        string name = target != null ? Utils.GetPrefabName(target.gameObject) : "";
        ModLog.Info($"RageTestHooks: rage target of {RuleLog.Shown(c)} - '{name}', swings {swings}, " +
                    $"secondary {secondary}");
        return name;
    }

    /// "ok" once the raging troll has swung at least once, else "no swing yet" with the counts.
    [TestHook("stt.rageSwung")]
    private static string RageSwung(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        Character target = TrollRage.TargetOf(c, out int swings, out int secondary);
        string verdict = swings > 0
            ? "ok"
            : $"no swing yet - target {RuleLog.Shown(target)}, swings {swings}, secondary {secondary}";
        if (RuleLog.Due("RageTestHooks.RageSwung", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RageTestHooks.RageSwung", RuleLog.StatusSeconds, $"RageTestHooks: rage swings of {RuleLog.Shown(c)} - " +
                                                        $"{swings} ({secondary} secondary) -> {verdict}");
        }

        return verdict;
    }

    /// "ok" when the red rage light is on the troll (RageAuraWidth above 0: outline clones on the troll) and the red
    /// light (RageAuraIntensity above 0: a lit point light named StT_RageAura), else "no aura" and why.
    [TestHook("stt.rageAura")]
    private static string RageAura(GameObject troll)
    {
        Transform aura = troll != null ? troll.transform.Find("StT_RageAura") : null;
        Light light = aura != null ? aura.GetComponent<Light>() : null;
        
        TrollRage rageView = troll != null ? troll.GetComponent<TrollRage>() : null;
        int glowing = rageView != null ? rageView.OutlineRenderers : 0;
                float width = ModSettings.RageOutlineWidth;
        bool bodyOk = AuraShown(width, glowing, IsRed(light));

        float shownIntensity = light != null ? light.intensity : 0f;
        string verdict = bodyOk
            ? "ok"
            : $"no aura - object {RuleLog.Shown(aura)}, light {RuleLog.Shown(light)}, " +
              $"intensity {shownIntensity:F2}, outline renderers {glowing}, outline width {width:F1}";
        ModLog.Info($"RageTestHooks: rage aura of {RuleLog.Shown(troll)} - {verdict}");
        return verdict;
    }

    // What is switched on in the config is there, and at least one of the two is on.
    private static bool AuraShown(float width, int glowing, bool lit)
    {
        float wantLight = ModSettings.RageAuraIntensity.Value;
        bool outline = width <= 0f || glowing > 0;
        bool light = wantLight <= 0f || lit;
        return RuleLog.Decision("RageTestHooks.AuraShown", outline && light && (width > 0f || wantLight > 0f));
    }

    /// Shines, bright enough, and more red than green.
    private static bool IsRed(Light light)
    {
        bool shines = light != null && light.enabled && light.intensity >= AuraMinIntensity;
        return RuleLog.Decision("RageTestHooks.IsRed", shines && light.color.r > light.color.g);
    }

    /// "ok" when the run speed the game applied matches the rage rule: the calm tamed factor (HubSpeed) times
    /// RageSpeedFactor while raging, the calm factor alone otherwise (per mille, +-5). Else "bad: ..." with the
    /// numbers.
    [TestHook("stt.rageSpeed")]
    private static string RageSpeed(GameObject troll)
    {
        Character c = troll != null ? troll.GetComponent<Character>() : null;
        GameObject prefabObject =
            ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(TrollTaming.TrollPrefab) : null;
        Character prefab = prefabObject != null ? prefabObject.GetComponent<Character>() : null;
        if (c == null || prefab == null || prefab.m_runSpeed <= 0f)
        {
            string missing = $"bad: troll {RuleLog.Shown(c)}, prefab {RuleLog.Shown(prefab)}";
            ModLog.Info($"RageTestHooks: rage speed - {missing}");
            return missing;
        }

        bool raging = TrollRage.IsRaging(c);
        float calm = HubSpeed.Factor(c, ModSettings.TamedSpeedFactor.Value);
        int expected = Mathf.RoundToInt(calm * (raging ? ModSettings.RageSpeedFactor.Value : 1f) * 1000f);
        int actual = Mathf.RoundToInt(c.m_runSpeed / prefab.m_runSpeed * 1000f);
        string verdict = Mathf.Abs(actual - expected) <= SpeedTolerancePermille
            ? "ok"
            : $"bad: run speed {actual} per mille, expected {expected} (raging {raging}, calm factor {calm:F3}, " +
              $"rage factor {ModSettings.RageSpeedFactor.Value:F2})";
        ModLog.Info($"RageTestHooks: rage speed of {RuleLog.Shown(c)} - raging {raging}, run {c.m_runSpeed:F2} m/s " +
                    $"(prefab {prefab.m_runSpeed:F2}), {actual} per mille, expected {expected} -> {verdict}");
        return verdict;
    }
}
