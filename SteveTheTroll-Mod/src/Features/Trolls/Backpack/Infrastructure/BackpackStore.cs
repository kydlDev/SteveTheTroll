using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     T-008c (D-062): the 4 chest inventories of a tamed troll, one per reinforced chest of the backpack, normal
///     stacks (D-058). Saved in the troll's ZDO as byte arrays under stt_bp0 .. stt_bp3; size = the game's reinforced
///     chest (piece_chest Container, 6 x 4 in 1.0.20). The game allows ONE Container per networked object (it registers
///     its RPCs there), so each troll gets one Container ("STT_BackpackStore", child of the troll, ZNetView = the
///     troll's) that shows the chest the player opened: its Load / Save are redirected to that chest's key. Opening,
///     "take all", in-use and ownership hand-over stay the game's own code.
/// </summary>
internal static class BackpackStore
{
    internal const int ChestCount = 4;
    private const string ChestPrefab = "piece_chest", StoreName = "STT_BackpackStore";

    private static readonly int[] Keys =
    {
        "stt_bp0".GetStableHashCode(), "stt_bp1".GetStableHashCode(), "stt_bp2".GetStableHashCode(),
        "stt_bp3".GetStableHashCode()
    };

    private static readonly AccessTools.FieldRef<Container, uint> LastRevision =
        AccessTools.FieldRefAccess<Container, uint>("m_lastRevision");

    private static readonly AccessTools.FieldRef<Container, bool> Loading =
        AccessTools.FieldRefAccess<Container, bool>("m_loading");

    private static readonly AccessTools.FieldRef<Container, bool> InUse =
        AccessTools.FieldRefAccess<Container, bool>("m_inUse");

    private static readonly AccessTools.FieldRef<Inventory, string> InvName =
        AccessTools.FieldRefAccess<Inventory, string>("m_name");

    private static readonly AccessTools.FieldRef<Container, Inventory> Inv =
        AccessTools.FieldRefAccess<Container, Inventory>("m_inventory");

    private static readonly Func<Container, bool> LoadNow =
        AccessTools.MethodDelegate<Func<Container, bool>>(AccessTools.Method(typeof(Container), "Load"));

    private static readonly Dictionary<Container, int> Active = new();
    private static int _w = 6, _h = 4;
    private static Sprite _bkg;
    private static Container _source;

    /// No chest has an empty slot. Expected outcome: true = full.
    private static readonly Dictionary<ZDOID, KeyValuePair<float, bool>> FullCache = new();

    private static readonly Action<Inventory, bool, bool> InvChanged =
        AccessTools.MethodDelegate<Action<Inventory, bool, bool>>(AccessTools.Method(typeof(Inventory), "Changed"));

    /// In-game test Startup_TamingReflection. Expected outcome: whether every private member was found.
    internal static bool SelfCheck()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"BackpackStore.SelfCheck: entered (tick {Environment.TickCount})");
        }

        {
            bool selfCheck = LoadNow != null;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.SelfCheck:63", 2d))
            {
                ModLog.Every("BackpackStore.SelfCheck:63", 2d,
                    $"BackpackStore.SelfCheck: returns {selfCheck} (line 63)");
            }

            return selfCheck;
        }
    }

    private static void Size()
    {
        if (_source != null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Size:70", 2d))
                {
                    ModLog.Every("BackpackStore.Size:70", 2d,
                        $"BackpackStore.Size: returns (line 70) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        GameObject p = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(ChestPrefab) : null;
        _source = p != null ? p.GetComponent<Container>() : null;
        if (_source == null)
        {
            ModLog.Warn("BackpackStore: '" + ChestPrefab + "' has no Container - chests are " + _w + " x " + _h);
            return;
        }

        _w = _source.m_width;
        _h = _source.m_height;
        _bkg = _source.m_bkg;
        ModLog.Info("BackpackStore: chest size from " + ChestPrefab + ": " + _w + " x " + _h);
    }

    internal static string Name(int i)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Name", 2d))
        {
            ModLog.Every("BackpackStore.Name", 2d, $"BackpackStore.Name(i={i})");
        }

        {
            string nameResult = Loc.T("stevethetroll_backpack_chest", (i + 1).ToString());
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Name:90", 2d))
            {
                ModLog.Every("BackpackStore.Name:90", 2d, $"BackpackStore.Name: returns {nameResult} (line 90)");
            }

            return nameResult;
        }
    }

    /// Expected outcome: chest i of the troll as a new Inventory (empty when nothing is saved).
    internal static Inventory Read(ZDO zdo, int i)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Read", 2d))
        {
            ModLog.Every("BackpackStore.Read", 2d, $"BackpackStore.Read(zdo={zdo}, i={i})");
        }

        Size();
        var inv = new Inventory(Name(i), _bkg, _w, _h);
        byte[] data = zdo != null ? zdo.GetByteArray(Keys[i]) : null;
        if (data != null && data.Length > 0)
        {
            inv.Load(new ZPackage(data));
        }

        {
            Inventory read = inv;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Read:105", 2d))
            {
                ModLog.Every("BackpackStore.Read:105", 2d, $"BackpackStore.Read: returns {read} (line 105)");
            }

            return read;
        }
    }

    /// Owner of the troll's ZDO only.
    internal static void Write(ZDO zdo, int i, Inventory inv)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Write", 2d))
        {
            ModLog.Every("BackpackStore.Write", 2d, $"BackpackStore.Write(zdo={zdo}, i={i}, inv={inv})");
        }

        var pkg = new ZPackage();
        inv.Save(pkg);
        zdo.Set(Keys[i], pkg.GetArray());
        ForgetFull(zdo);
    }

    /// D-096 (user: "show how full is their backpack x stacks / y total stacks"): used slots (stacks) and all slots of
    /// the 4 chests. Expected outcome: used 0 .. slots; slots = 4 x the reinforced chest's size (0 / 0 without a ZDO).
    internal static void Fill(ZDO zdo, out int used, out int slots)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Fill", 2d))
        {
            ModLog.Every("BackpackStore.Fill", 2d, $"BackpackStore.Fill(zdo={zdo})");
        }

        used = 0;
        slots = 0;
        if (zdo == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Fill:127", 2d))
                {
                    ModLog.Every("BackpackStore.Fill:127", 2d,
                        $"BackpackStore.Fill: returns (line 127) - inputs (zdo={zdo})");
                }

                return;
            }
        }

        for (int i = 0; i < ChestCount; i++)
        {
            Inventory inv = Read(zdo, i);
            used += inv.NrOfItems();
            slots += inv.GetWidth() * inv.GetHeight();
        }
    }

    /// D-144: IsFull reads and deserializes all chests; idle check and pickup ask every second, so the answer is reused
    /// for CacheSeconds. A pickup that fills the last slot (TryAdd) and a depot unload drop the entry, so the answer is
    /// never stale after a change of ours.
    internal static bool IsFullCached(ZDO zdo, float cacheSeconds = 5f)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.IsFullCached", 2d))
        {
            ModLog.Every("BackpackStore.IsFullCached", 2d,
                $"BackpackStore.IsFullCached(zdo={zdo}, cacheSeconds={cacheSeconds})");
        }

        if (zdo == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.IsFullCached:145", 2d))
                {
                    ModLog.Every("BackpackStore.IsFullCached:145", 2d,
                        $"BackpackStore.IsFullCached: returns false (line 145) - inputs (zdo={zdo}, " +
                        $"cacheSeconds={cacheSeconds})");
                }

                return false;
            }
        }

        KeyValuePair<float, bool> e;
        if (FullCache.TryGetValue(zdo.m_uid, out e) && Time.time - e.Key < cacheSeconds)
        {
            {
                bool value = e.Value;
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.IsFullCached:151", 2d))
                {
                    ModLog.Every("BackpackStore.IsFullCached:151", 2d,
                        $"BackpackStore.IsFullCached: returns {value} (line 151)");
                }

                return value;
            }
        }

        bool full = IsFull(zdo);
        if (FullCache.Count > 200)
        {
            FullCache.Clear();
        }

        FullCache[zdo.m_uid] = new KeyValuePair<float, bool>(Time.time, full);
        {
            bool isFullCached = full;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.IsFullCached:161", 2d))
            {
                ModLog.Every("BackpackStore.IsFullCached:161", 2d,
                    $"BackpackStore.IsFullCached: returns {isFullCached} (line 161)");
            }

            return isFullCached;
        }
    }

    internal static void ForgetFull(ZDO zdo)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.ForgetFull", 2d))
        {
            ModLog.Every("BackpackStore.ForgetFull", 2d, $"BackpackStore.ForgetFull(zdo={zdo})");
        }

        if (zdo != null)
        {
            FullCache.Remove(zdo.m_uid);
        }
    }

    internal static bool IsFull(ZDO zdo)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.IsFull", 2d))
        {
            ModLog.Every("BackpackStore.IsFull", 2d, $"BackpackStore.IsFull(zdo={zdo})");
        }

        if (zdo == null)
        {
            {
                bool isFull = zdo != null;
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.IsFull:178", 2d))
                {
                    ModLog.Every("BackpackStore.IsFull:178", 2d,
                        $"BackpackStore.IsFull: returns {isFull} (line 178)");
                }

                return isFull;
            }
        }

        return BackpackRules.Full(ChestCount, i => Read(zdo, i).HaveEmptySlot()); // D-171: the rule is game-free
    }

    /// Puts the item (whole stack) into the first chest with room (owner of the troll's ZDO). Expected outcome: the
    /// chest index or -1.
    internal static int TryAdd(ZDO zdo, ItemDrop.ItemData item, Container store)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.TryAdd", 2d))
        {
            ModLog.Every("BackpackStore.TryAdd", 2d, $"BackpackStore.TryAdd(zdo={zdo}, item={item}, store={store})");
        }

        if (item == null || !BackpackRules.Accepts(item.m_dropPrefab != null ? item.m_dropPrefab.name : null,
                item.m_shared != null ? item.m_shared.m_name : null))
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.TryAdd:190", 2d))
                {
                    ModLog.Every("BackpackStore.TryAdd:190", 2d,
                        $"BackpackStore.TryAdd: returns -1 (line 190) - inputs (zdo={zdo}, item={item}, " +
                        $"store={store})");
                }

                return -1;
            }
        }

        for (int i = 0; i < ChestCount; i++)
        {
            Inventory inv = Read(zdo, i);
            if (!inv.CanAddItem(item))
            {
                continue;
            }

            if (!inv.AddItem(item.Clone()))
            {
                continue;
            }

            Write(zdo, i, inv);
            if (store != null)
            {
                LastRevision(store) = uint.MaxValue; // the shown chest re-reads
            }

            {
                int tryAdd = i;
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.TryAdd:212", 2d))
                {
                    ModLog.Every("BackpackStore.TryAdd:212", 2d,
                        $"BackpackStore.TryAdd: returns {tryAdd} (line 212)");
                }

                return tryAdd;
            }
        }

        {
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.TryAdd:215", 2d))
            {
                ModLog.Every("BackpackStore.TryAdd:215", 2d,
                    $"BackpackStore.TryAdd: returns -1 (line 215) - inputs (zdo={zdo}, item={item}, store={store})");
            }

            return -1;
        }
    }

    /// The troll's store Container, created once per troll object on every client (the RPCs must exist where the owner
    /// is). Expected outcome: the Container, or null without a valid ZNetView.
    internal static Container Store(Character troll)
    {
        if (troll == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Store:224", 2d))
                {
                    ModLog.Every("BackpackStore.Store:224", 2d,
                        $"BackpackStore.Store: returns null (line 224) - inputs (troll={troll})");
                }

                return null;
            }
        }

        Transform t = troll.transform.Find(StoreName);
        if (t != null)
        {
            {
                Container storeResult = t.GetComponent<Container>();
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Store:230", 2d))
                {
                    ModLog.Every("BackpackStore.Store:230", 2d,
                        $"BackpackStore.Store: returns {storeResult} (line 230)");
                }

                return storeResult;
            }
        }

        ZNetView view = troll.GetComponent<ZNetView>();
        if (view == null || !view.IsValid())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Store:236", 2d))
                {
                    ModLog.Every("BackpackStore.Store:236", 2d,
                        $"BackpackStore.Store: returns null (line 236) - inputs (troll={troll})");
                }

                return null;
            }
        }

        Size();
        var go = new GameObject(StoreName);
        go.SetActive(false); // Container.Awake runs on activation, after the fields are set
        go.transform.SetParent(troll.transform, false);
        Container c = go.AddComponent<Container>();
        c.m_name = Name(0);
        c.m_bkg = _bkg;
        c.m_width = _w;
        c.m_height =
            // one window: the 4 chests below each other (rows 0-3 chest 1, 4-7 chest 2, ...), the game's scrollbar
            // scrolls them
            _h * ChestCount;
        c.m_rootObjectOverride = view;
        c.m_privacy = Container.PrivacySetting.Public;
        c.m_checkGuardStone = false;
        c.m_autoDestroyEmpty = false;
        if (_source != null)
        {
            c.m_openEffects = _source.m_openEffects;
            c.m_closeEffects = _source.m_closeEffects;
        }

        Active[c] = 0;
        go.SetActive(true);
        ModLog.Info("BackpackStore: " + TrollTaming.Tag(troll) + " store ready (" + ChestCount + " chests of " + _w +
                    " x " + _h + ")");
        {
            Container cResult = c;
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Store:262", 2d))
            {
                ModLog.Every("BackpackStore.Store:262", 2d, $"BackpackStore.Store: returns {cResult} (line 262)");
            }

            return cResult;
        }
    }

    /// E on the troll's backpack (any of its chests): ONE window with all 4 chests. Expected outcome: whether the
    /// game's open request was sent.
    internal static bool Open(Character troll, Humanoid user)
    {
        Container c = Store(troll);
        if (c == null)
        {
            ModLog.Warn("BackpackStore: no store on " + (troll != null ? TrollTaming.Tag(troll) : "?"));
            return false;
        }

        if (InUse(c))
        {
            if (user != null)
            {
                user.Message(MessageHud.MessageType.Center, "$msg_inuse");
            }

            {
                if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Open:282", 2d))
                {
                    ModLog.Every("BackpackStore.Open:282", 2d,
                        $"BackpackStore.Open: returns false (line 282) - inputs (troll={troll}, user={user})");
                }

                return false;
            }
        }

        Active[c] = 0;
        // D-063 (TEST-027: the window said "Backpack chest 1" for every chest - the game shows the INVENTORY's name,
        // set once in Awake)
        Tameable tame = troll.GetComponent<Tameable>();
        string title = Loc.T("stevethetroll_backpack_hover", tame != null ? tame.GetHoverName() : troll.name);
        c.m_name = title;
        InvName(Inv(c)) = title;
        LastRevision(c) = uint.MaxValue;
        LoadNow(c);
        ModLog.Info("BackpackStore: " + TrollTaming.Tag(troll) + " backpack (" + ChestCount + " chests) opened by " +
                    (user != null ? user.GetHoverName() : "?") + " (" + Inv(c).NrOfItems() + " stack(s))");
        {
            bool interact = c.Interact(user, false, false);
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Open:296", 2d))
            {
                ModLog.Every("BackpackStore.Open:296", 2d, $"BackpackStore.Open: returns {interact} (line 296)");
            }

            return interact;
        }
    }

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
            if (RuleLog.IsOn() && ModLog.IsDue("BackpackStore.Busy:303", 2d))
            {
                ModLog.Every("BackpackStore.Busy:303", 2d, $"BackpackStore.Busy: returns {busy} (line 303)");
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
                    if (RuleLog.IsOn() && ModLog.IsDue("LoadPatch.Prefix:315", 2d))
                    {
                        ModLog.Every("LoadPatch.Prefix:315", 2d,
                            $"LoadPatch.Prefix: returns true (line 315) - inputs (__instance={__instance}, " +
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
                    if (RuleLog.IsOn() && ModLog.IsDue("LoadPatch.Prefix:322", 2d))
                    {
                        ModLog.Every("LoadPatch.Prefix:322", 2d,
                            $"LoadPatch.Prefix: returns false (line 322) - inputs (__instance={__instance}, " +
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
                if (RuleLog.IsOn() && ModLog.IsDue("LoadPatch.Prefix:343", 2d))
                {
                    ModLog.Every("LoadPatch.Prefix:343", 2d,
                        $"LoadPatch.Prefix: returns false (line 343) - inputs (__instance={__instance}, " +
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
                    if (RuleLog.IsOn() && ModLog.IsDue("SavePatch.Prefix:355", 2d))
                    {
                        ModLog.Every("SavePatch.Prefix:355", 2d,
                            $"SavePatch.Prefix: returns true (line 355) - inputs (__instance={__instance})");
                    }

                    return true;
                }
            }

            ZDO zdo = __instance.m_rootObjectOverride != null ? __instance.m_rootObjectOverride.GetZDO() : null;
            if (zdo == null)
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("SavePatch.Prefix:361", 2d))
                    {
                        ModLog.Every("SavePatch.Prefix:361", 2d,
                            $"SavePatch.Prefix: returns false (line 361) - inputs (__instance={__instance})");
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
