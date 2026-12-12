using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

// Size split of BackpackStore (PROJECT_RULES 7): the members of BackpackStore.cs that did not fit the 500-line limit, unchanged.
internal static partial class BackpackStore
{

    /// The window's inventory = the 4 saved chests below each other: chest k's row y is row k * height + y. Expected
    /// outcome: the stacks now in the window.
    internal static int Combine(ZDO zdo, Inventory window)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Combine", 2d))
        {
            ModLog.Every("BackpackStore.Combine", 2d, $"BackpackStore.Combine(zdo={zdo}, window={window})");
        }

        Size();
        window.RemoveAll();
        List<ItemDrop.ItemData> into = window.GetAllItems();
        for (int k = 0; k < ChestCount; k++)
        {
            foreach (ItemDrop.ItemData item in Read(zdo, k).GetAllItems())
            {
                ItemDrop.ItemData copy = item.Clone();
                copy.m_gridPos = new Vector2i(item.m_gridPos.x, item.m_gridPos.y + k * _h);
                into.Add(copy);
            }
        }

        InvChanged(window, false, false);
        {
            int count = into.Count;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Combine:ret", 2d))
            {
                ModLog.Every("BackpackStore.Combine:ret", 2d,
                    $"BackpackStore.Combine: returns {count} ({ChestCount} chests of {_w} x {_h})");
            }

            return count;
        }
    }


    /// The reverse: the window's rows go back to the 4 saved chests (rows k * height .. k * height + height - 1 to
    /// chest k). Expected outcome: the stacks written.
    internal static int Split(ZDO zdo, Inventory window)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Split", 2d))
        {
            ModLog.Every("BackpackStore.Split", 2d, $"BackpackStore.Split(zdo={zdo}, window={window})");
        }

        Size();
        int written = 0;
        for (int k = 0; k < ChestCount; k++)
        {
            var chest = new Inventory(Name(k), _bkg, _w, _h);
            List<ItemDrop.ItemData> into = chest.GetAllItems();
            foreach (ItemDrop.ItemData item in window.GetAllItems())
            {
                if (item.m_gridPos.y >= k * _h && item.m_gridPos.y < (k + 1) * _h)
                {
                    ItemDrop.ItemData copy = item.Clone();
                    copy.m_gridPos = new Vector2i(item.m_gridPos.x, item.m_gridPos.y - k * _h);
                    into.Add(copy);
                }
            }

            Write(zdo, k, chest);
            written += into.Count;
        }

        {
            int split = written;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Split:ret", 2d))
            {
                ModLog.Every("BackpackStore.Split:ret", 2d,
                    $"BackpackStore.Split: returns {split} (window has {window.GetAllItems().Count} stacks)");
            }

            return split;
        }
    }


    /// Someone has one of the troll's chests open (no pick-up into it meanwhile).
    internal static bool Busy(Container store)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Busy", 2d))
        {
            ModLog.Every("BackpackStore.Busy", 2d, $"BackpackStore.Busy(store={store})");
        }

        {
            bool busy = store != null && InUse(store);
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Busy:549", 2d))
            {
                ModLog.Every("BackpackStore.Busy:549", 2d, $"BackpackStore.Busy: returns {busy} (line 549)");
            }

            return busy;
        }
    }


    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, BackpackStore_LoadPatch (MIGRATION_DECISIONS A5)
    internal static class LoadPatch
    {
        internal static bool Prefix(Container __instance, ref bool __result)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("LoadPatch.Prefix", 2d))
            {
                ModLog.Every("LoadPatch.Prefix", 2d, $"LoadPatch.Prefix(__instance={__instance}, __result={__result})");
            }

            int i;
            if (!Active.TryGetValue(__instance, out i))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("LoadPatch.Prefix:574", 2d))
                    {
                        ModLog.Every("LoadPatch.Prefix:315", 2d,
                            $"LoadPatch.Prefix: returns true (line 574) - inputs (__instance={__instance}, " +
                            $"__result={__result})");
                    }

                    return true;
                }
            }

            ZDO zdo = __instance.m_rootObjectOverride != null ? __instance.m_rootObjectOverride.GetZDO() : null;
            __result = false;
            if (zdo == null || zdo.DataRevision == LastRevision(__instance) || InUse(__instance))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("LoadPatch.Prefix:590", 2d))
                    {
                        ModLog.Every("LoadPatch.Prefix:322", 2d,
                            $"LoadPatch.Prefix: returns false (line 590) - inputs (__instance={__instance}, " +
                            $"__result={__result})");
                    }

                    return false;
                }
            }

            LastRevision(__instance) = zdo.DataRevision;
            Inventory inv = Inv(__instance);
            Loading(__instance) = true;
            try
            {
                Combine(zdo, inv);
            }
            finally
            {
                Loading(__instance) = false;
            }

            __result = true;
            {
                if (RuleLog.IsOn() && ModLog.IsDue("LoadPatch.Prefix:615", 2d))
                {
                    ModLog.Every("LoadPatch.Prefix:343", 2d,
                        $"LoadPatch.Prefix: returns false (line 615) - inputs (__instance={__instance}, " +
                        $"__result={__result})");
                }

                return false;
            }
        }
    }


    // Harmony hook: src/Integrations/Harmony/TrollsBackpackPatches.cs, BackpackStore_SavePatch (MIGRATION_DECISIONS A5)
    internal static class SavePatch
    {
        internal static bool Prefix(Container __instance)
        {
            int i;
            if (!Active.TryGetValue(__instance, out i))
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("SavePatch.Prefix:635", 2d))
                    {
                        ModLog.Every("SavePatch.Prefix:355", 2d,
                            $"SavePatch.Prefix: returns true (line 635) - inputs (__instance={__instance})");
                    }

                    return true;
                }
            }

            ZDO zdo = __instance.m_rootObjectOverride != null ? __instance.m_rootObjectOverride.GetZDO() : null;
            if (zdo == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("SavePatch.Prefix:649", 2d))
                    {
                        ModLog.Every("SavePatch.Prefix:361", 2d,
                            $"SavePatch.Prefix: returns false (line 649) - inputs (__instance={__instance})");
                    }

                    return false;
                }
            }

            Split(zdo, Inv(__instance));
            LastRevision(__instance) = zdo.DataRevision;
            ModLog.Verbose("BackpackStore: backpack saved (" + Inv(__instance).NrOfItems() + " stack(s) in " +
                           ChestCount + " chests)");
            return false;
        }
    }
}
