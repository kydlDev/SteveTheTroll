// TrollDepot.Part2.Split1.cs - Size split of TrollDepot (PROJECT_RULES 7): the members of TrollDepot.Part2.cs that ...

using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

// Size split of TrollDepot (PROJECT_RULES 7): the members of TrollDepot.Part2.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollDepot
{
    private static void Remove(GameObject go)
    {
        if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Remove", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollDepot.Remove", RuleLog.StatusSeconds, $"TrollDepot.Remove(go={go})");
        }

        ZNetView v = go.GetComponent<ZNetView>();
        if (v == null || !v.IsValid())
        {
            if (RuleLog.IsOn() && RuleLog.Due("TrollDepot.Remove:487", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollDepot.Remove:487", RuleLog.StatusSeconds,
                    $"TrollDepot.Remove: returns - inputs (go={go})");
            }

            return;
        }

        v.ClaimOwnership();
        ZNetScene.instance.Destroy(go);
    }


    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, TrollDepot_EmptyCheck (MIGRATION_DECISIONS A5)
    internal static class EmptyCheck
    {
        internal static void Postfix(Container __instance)
        {
            try
            {
                RemoveIfEmpty(__instance);
            }
            catch (Exception e)
            {
                ModLog.Warn("TrollDepot: empty check failed: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }


    // D-159: Save runs while the chest window is still open (IsInUse), so the check is repeated when the window closes
    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, TrollDepot_CloseCheck (MIGRATION_DECISIONS A5)
    internal static class CloseCheck
    {
        internal static void Postfix(Container __instance, bool inUse)
        {
            if (inUse)
            {
                if (RuleLog.IsOn() && RuleLog.Due("CloseCheck.Postfix:527", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("CloseCheck.Postfix:527", RuleLog.StatusSeconds,
                        $"CloseCheck.Postfix: returns - inputs (__instance={__instance}, " +
                        $"inUse={inUse})");
                }

                return;
            }

            try
            {
                RemoveIfEmpty(__instance);
            }
            catch (Exception e)
            {
                ModLog.Warn("TrollDepot: close check failed: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }


    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, TrollDepot_ChestFlags (MIGRATION_DECISIONS A5)
    internal static class ChestFlags
    {
        internal static void Postfix(WearNTear __instance)
        {
            if (RuleLog.IsOn() && RuleLog.Due("ChestFlags.Postfix", RuleLog.StatusSeconds))
            {
                RuleLog.Every("ChestFlags.Postfix", RuleLog.StatusSeconds, $"ChestFlags.Postfix(__instance={__instance})");
            }

            ZNetView v = __instance.GetComponent<ZNetView>();
            if (v == null || !v.IsValid() || !v.GetZDO().GetBool(FlagKey))
            {
                if (RuleLog.IsOn() && RuleLog.Due("ChestFlags.Postfix:562", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("ChestFlags.Postfix:562", RuleLog.StatusSeconds,
                        $"ChestFlags.Postfix: returns - inputs (__instance={__instance})");
                }

                return;
            }

            Apply(__instance.gameObject);
        }
    }
}
