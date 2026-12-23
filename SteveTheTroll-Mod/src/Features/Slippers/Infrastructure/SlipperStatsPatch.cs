// SlipperStatsPatch.cs - TEST-007: the game only counts armor and damage resistances of the helmet, chest, legs ...

using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Slippers.Infrastructure;

/// <summary>
///     TEST-007: the game only counts armor and damage resistances of the helmet, chest, legs and shoulder slots
///     (Player.GetBodyArmor, Player.ApplyArmorDamageMods in 1.0.20) and its tooltip shows armor only for those item
///     types. The slippers sit in the UTILITY slot (D-009), so these three patches add their armor (5 +1/quality) and
///     frost resistance and show both in the tooltip - for the slippers only, every other utility item stays vanilla.
/// </summary>
internal static class SlipperStatsPatch
{
    private static readonly AccessTools.FieldRef<Humanoid, ItemDrop.ItemData> UtilityItem =
        AccessTools.FieldRefAccess<Humanoid, ItemDrop.ItemData>("m_utilityItem");

    private static int _armorLogs;

    /// The slippers when the player wears them in the utility slot, else null.
    internal static ItemDrop.ItemData Worn(Humanoid h)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperStatsPatch.Worn", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperStatsPatch.Worn", RuleLog.StatusSeconds, $"SlipperStatsPatch.Worn(h={h})");
        }

        ItemDrop.ItemData item = h != null ? UtilityItem(h) : null;
        ItemDrop.ItemData worn = IsSlippers(item) ? item : null;
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperStatsPatch.Worn:29", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperStatsPatch.Worn:29", RuleLog.StatusSeconds,
                $"SlipperStatsPatch.Worn: returns {worn}");
        }

        return worn;
    }

    /// The item's damage modifiers make it frost resistant.
    internal static bool FrostResistant(ItemDrop.ItemData.SharedData s)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperStatsPatch.FrostResistant", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperStatsPatch.FrostResistant", RuleLog.StatusSeconds, $"SlipperStatsPatch.FrostResistant(s={s})");
        }

        return s != null && s.m_damageModifiers != null && s.m_damageModifiers.Exists(m =>
            m.m_type == HitData.DamageType.Frost && m.m_modifier == HitData.DamageModifier.Resistant);
    }

    internal static bool IsSlippers(ItemDrop.ItemData item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperStatsPatch.IsSlippers", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperStatsPatch.IsSlippers", RuleLog.StatusSeconds, $"SlipperStatsPatch.IsSlippers(item={item})");
        }

        bool isSlippers = item != null && item.m_shared != null && item.m_shared.m_name == SlipperItem.TokenName;
        if (RuleLog.IsOn() && ModLog.IsDue("SlipperStatsPatch.IsSlippers:43", RuleLog.StatusSeconds))
        {
            ModLog.Every("SlipperStatsPatch.IsSlippers:43", RuleLog.StatusSeconds,
                $"SlipperStatsPatch.IsSlippers: returns {isSlippers}");
        }

        return isSlippers;
    }

    // Harmony hook: src/Integrations/Harmony/SlippersPatches.cs, SlipperStatsPatch_BodyArmor (MIGRATION_DECISIONS A5)
    internal static class BodyArmor
    {
        private const int MostLogs = 3;

        internal static void Postfix(Player __instance, ref float __result)
        {
            ItemDrop.ItemData s = Worn(__instance);
            if (s == null || !ModSettings.On)
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BodyArmor.Postfix:54", RuleLog.StatusSeconds))
                {
                    ModLog.Every("BodyArmor.Postfix:54", RuleLog.StatusSeconds,
                        $"BodyArmor.Postfix: returns - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return;
            }

            float add = s.GetArmor();
            __result += add;
            if (_armorLogs < MostLogs)
            {
                _armorLogs++;
                ModLog.Verbose("SlipperStatsPatch: body armor +" + add + " from the slippers (quality " + s.m_quality +
                               ") = " + __result);
            }
        }
    }

    // Harmony hook: src/Integrations/Harmony/SlippersPatches.cs, SlipperStatsPatch_ArmorDamageMods (MIGRATION_DECISIONS
    // A5)
    internal static class ArmorDamageMods
    {
        internal static void Postfix(Player __instance, ref HitData.DamageModifiers mods)
        {
            ItemDrop.ItemData s = Worn(__instance);
            if (s == null || !ModSettings.On)
            {
                if (RuleLog.IsOn() && ModLog.IsDue("ArmorDamageMods.Postfix:76", RuleLog.StatusSeconds))
                {
                    ModLog.Every("ArmorDamageMods.Postfix:76", RuleLog.StatusSeconds,
                        $"ArmorDamageMods.Postfix: returns - inputs (__instance={__instance}, " +
                        $"mods={mods})");
                }

                return;
            }

            mods.Apply(s.m_shared.m_damageModifiers);
            ModLog.Verbose("SlipperStatsPatch: damage mods + slippers -> frost " + mods.m_frost);
        }
    }

    // Harmony hook: src/Integrations/Harmony/SlippersPatches.cs, SlipperStatsPatch_Tooltip (MIGRATION_DECISIONS A5)
    internal static class Tooltip
    {
        internal static void Postfix(ItemDrop.ItemData item, int qualityLevel, float worldLevel, ref string __result)
        {
            if (!IsSlippers(item) || !ModSettings.On)
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Tooltip.Postfix:91", RuleLog.StatusSeconds))
                {
                    ModLog.Every("Tooltip.Postfix:91", RuleLog.StatusSeconds,
                        $"Tooltip.Postfix: returns - inputs (item={item}, qualityLevel={qualityLevel}, " +
                        $"worldLevel={worldLevel}, __result={__result})");
                }

                return;
            }

            float armor = item.GetArmor(qualityLevel, worldLevel);
            string mods = SE_Stats.GetDamageModifiersTooltipString(item.m_shared.m_damageModifiers);
            __result += "\n$item_armor: <color=orange>" + armor + "</color>" + mods;
            ModLog.Verbose("SlipperStatsPatch: tooltip quality " + qualityLevel + ", armor " + armor +
                           ", resistances " + item.m_shared.m_damageModifiers.Count);
        }
    }
}
