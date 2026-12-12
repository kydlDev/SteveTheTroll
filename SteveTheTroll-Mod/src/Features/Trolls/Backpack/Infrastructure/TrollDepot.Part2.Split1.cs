using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

// Size split of TrollDepot (PROJECT_RULES 7): the members of TrollDepot.Part2.cs that did not fit the 500-line limit, unchanged.
internal static partial class TrollDepot
{

    private static void Remove(GameObject go)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Remove", 2d))
        {
            ModLog.Every("TrollDepot.Remove", 2d, $"TrollDepot.Remove(go={go})");
        }

        ZNetView v = go.GetComponent<ZNetView>();
        if (v == null || !v.IsValid())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollDepot.Remove:487", 2d))
                {
                    ModLog.Every("TrollDepot.Remove:309", 2d,
                        $"TrollDepot.Remove: returns (line 487) - inputs (go={go})");
                }

                return;
            }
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
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("CloseCheck.Postfix:527", 2d))
                    {
                        ModLog.Every("CloseCheck.Postfix:340", 2d,
                            $"CloseCheck.Postfix: returns (line 527) - inputs (__instance={__instance}, " +
                            $"inUse={inUse})");
                    }

                    return;
                }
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
            if (RuleLog.IsOn() && ModLog.IsDue("ChestFlags.Postfix", 2d))
            {
                ModLog.Every("ChestFlags.Postfix", 2d, $"ChestFlags.Postfix(__instance={__instance})");
            }

            ZNetView v = __instance.GetComponent<ZNetView>();
            if (v == null || !v.IsValid() || !v.GetZDO().GetBool(FlagKey))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("ChestFlags.Postfix:562", 2d))
                    {
                        ModLog.Every("ChestFlags.Postfix:363", 2d,
                            $"ChestFlags.Postfix: returns (line 562) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            Apply(__instance.gameObject);
        }
    }
}
