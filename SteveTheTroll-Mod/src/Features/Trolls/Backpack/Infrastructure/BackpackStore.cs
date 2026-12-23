// BackpackStore.cs - T-008c (D-062): the 4 chest inventories of a tamed troll, one per reinforced chest of ...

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
internal static partial class BackpackStore
{
    private const int MostCached = 200;

    internal const int ChestCount = 4;
    private const string ChestPrefab = "piece_chest";
    private const string StoreName = "STT_BackpackStore";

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
    private static int _w = 6;
    private static int _h = 4;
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

        bool selfCheck = LoadNow != null;
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.SelfCheck:76", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.SelfCheck:76", RuleLog.StatusSeconds,
                $"BackpackStore.SelfCheck: returns {selfCheck}");
        }

        return selfCheck;
    }

    private static void Size()
    {
        if (_source != null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Size:91", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BackpackStore.Size:91", RuleLog.StatusSeconds,
                    $"BackpackStore.Size: returns (tick {Environment.TickCount})");
            }

            return;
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
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Name", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Name", RuleLog.StatusSeconds, $"BackpackStore.Name(i={i})");
        }

        string nameResult = Loc.T("stevethetroll_backpack_chest", (i + 1).ToString());
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Name:123", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Name:123", RuleLog.StatusSeconds, $"BackpackStore.Name: returns {nameResult}");
        }

        return nameResult;
    }

    /// Expected outcome: chest i of the troll as a new Inventory (empty when nothing is saved).
    internal static Inventory Read(ZDO zdo, int i)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Read", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Read", RuleLog.StatusSeconds, $"BackpackStore.Read(zdo={zdo}, i={i})");
        }

        Size();
        var inv = new Inventory(Name(i), _bkg, _w, _h);
        byte[] data = zdo != null ? zdo.GetByteArray(Keys[i]) : null;
        if (data != null && data.Length > 0)
        {
            inv.Load(new ZPackage(data));
        }

        Inventory read = inv;
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Read:150", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Read:150", RuleLog.StatusSeconds, $"BackpackStore.Read: returns {read}");
        }

        return read;
    }

    /// Owner of the troll's ZDO only.
    internal static void Write(ZDO zdo, int i, Inventory inv)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Write", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Write", RuleLog.StatusSeconds, $"BackpackStore.Write(zdo={zdo}, i={i}, inv={inv})");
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
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Fill", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Fill", RuleLog.StatusSeconds, $"BackpackStore.Fill(zdo={zdo})");
        }

        used = 0;
        slots = 0;
        if (zdo == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Fill:188", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BackpackStore.Fill:188", RuleLog.StatusSeconds,
                    $"BackpackStore.Fill: returns - inputs (zdo={zdo})");
            }

            return;
        }

        for (int i = 0; i < ChestCount; i++)
        {
            Inventory inv = Peek(zdo, i);
            used += inv.NrOfItems();
            slots += inv.GetWidth() * inv.GetHeight();
        }
    }

    /// D-144: IsFull reads and deserializes all chests; idle check and pickup ask every second, so the answer is reused
    /// for CacheSeconds. A pickup that fills the last slot (TryAdd) and a depot unload drop the entry, so the answer is
    /// never stale after a change of ours.
    internal static bool IsFullCached(ZDO zdo, float cacheSeconds = 5f)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.IsFullCached", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.IsFullCached", RuleLog.StatusSeconds,
                $"BackpackStore.IsFullCached(zdo={zdo}, cacheSeconds={cacheSeconds})");
        }

        if (zdo == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.IsFullCached:221", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BackpackStore.IsFullCached:221", RuleLog.StatusSeconds,
                    $"BackpackStore.IsFullCached: returns false - inputs (zdo={zdo}, " +
                    $"cacheSeconds={cacheSeconds})");
            }

            return false;
        }

        KeyValuePair<float, bool> e;
        if (FullCache.TryGetValue(zdo.m_uid, out e) && Time.time - e.Key < cacheSeconds)
        {
            bool value = e.Value;
            if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.IsFullCached:236", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BackpackStore.IsFullCached:236", RuleLog.StatusSeconds,
                    $"BackpackStore.IsFullCached: returns {value}");
            }

            return value;
        }

        bool full = IsFull(zdo);
        if (FullCache.Count > MostCached)
        {
            FullCache.Clear();
        }

        FullCache[zdo.m_uid] = new KeyValuePair<float, bool>(Time.time, full);
        bool isFullCached = full;
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.IsFullCached:255", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.IsFullCached:255", RuleLog.StatusSeconds,
                $"BackpackStore.IsFullCached: returns {isFullCached}");
        }

        return isFullCached;
    }

    internal static void ForgetFull(ZDO zdo)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.ForgetFull", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.ForgetFull", RuleLog.StatusSeconds, $"BackpackStore.ForgetFull(zdo={zdo})");
        }

        if (zdo != null)
        {
            FullCache.Remove(zdo.m_uid);
        }
    }

    internal static bool IsFull(ZDO zdo)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.IsFull", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.IsFull", RuleLog.StatusSeconds, $"BackpackStore.IsFull(zdo={zdo})");
        }

        if (zdo == null)
        {
            bool isFull = zdo != null;
            if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.IsFull:289", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BackpackStore.IsFull:289", RuleLog.StatusSeconds,
                    $"BackpackStore.IsFull: returns {isFull}");
            }

            return isFull;
        }

        return BackpackRules.Full(ChestCount, i => Peek(zdo, i).HaveEmptySlot()); // D-171: the rule is game-free
    }

    /// Puts the item (whole stack) into the first chest with room (owner of the troll's ZDO). Expected outcome: the
    /// chest index or -1.
    internal static int TryAdd(ZDO zdo, ItemDrop.ItemData item, Container store)
    {
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.TryAdd", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.TryAdd", RuleLog.StatusSeconds, $"BackpackStore.TryAdd(zdo={zdo}, item={item}, store={store})");
        }

        int added = -1;
        if (item != null && BackpackRules.Accepts(item.m_dropPrefab != null ? item.m_dropPrefab.name : null,
                item.m_shared != null ? item.m_shared.m_name : null))
        {
            added = FirstWithRoom(zdo, item, store);
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.TryAdd:318", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.TryAdd:318", RuleLog.StatusSeconds,
                $"BackpackStore.TryAdd: returns {added} - inputs (zdo={zdo}, item={item}, store={store})");
        }

        return added;
    }

    // Puts the item into the first chest that takes it. Expected outcome: that chest's number, or -1 when none has
    // room.
    private static int FirstWithRoom(ZDO zdo, ItemDrop.ItemData item, Container store)
    {
        int at = -1;
        for (int i = 0; i < ChestCount && at < 0; i++)
        {
            Inventory inv = Peek(zdo, i);
            bool room = inv.CanAddItem(item);
            bool added = room && inv.AddItem(item.Clone());
            if (room && !added)
            {
                ForgetChests(zdo); // the kept chest may hold a part of the item now: read it again
            }

            if (added)
            {
                Write(zdo, i, inv);
                KeepWritten(zdo, i, inv);
                if (store != null)
                {
                    LastRevision(store) = uint.MaxValue; // the shown chest re-reads
                }

                at = i;
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.FirstWithRoom:346", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.FirstWithRoom:346", RuleLog.StatusSeconds,
                $"BackpackStore.FirstWithRoom: returns {at} - inputs (zdo={zdo}, item={item})");
        }

        return at;
    }

    /// The troll's store Container, created once per troll object on every client (the RPCs must exist where the owner
    /// is). Expected outcome: the Container, or null without a valid ZNetView.
    internal static Container Store(Character troll)
    {
        Transform t = troll != null ? troll.transform.Find(StoreName) : null;
        ZNetView view = troll != null && t == null ? troll.GetComponent<ZNetView>() : null;
        Container result = t != null ? t.GetComponent<Container>() : null;
        if (t == null && view != null && view.IsValid())
        {
            result = BuildStore(troll, view);
        }

        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Store:367", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Store:367", RuleLog.StatusSeconds,
                $"BackpackStore.Store: returns {result} - inputs (troll={troll})");
        }

        return result;
    }

    // The troll's store container (one window with all chests), built under the troll the first time.
    private static Container BuildStore(Character troll, ZNetView view)
    {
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
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.BuildStore:404", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.BuildStore:404", RuleLog.StatusSeconds, $"BackpackStore.BuildStore: returns {c}");
        }

        return c;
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

            if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Open:432", RuleLog.StatusSeconds))
            {
                RuleLog.Every("BackpackStore.Open:432", RuleLog.StatusSeconds,
                    $"BackpackStore.Open: returns false - inputs (troll={troll}, user={user})");
            }

            return false;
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
        bool interact = c.Interact(user, false, false);
        if (RuleLog.IsOn() && RuleLog.Due("BackpackStore.Open:454", RuleLog.StatusSeconds))
        {
            RuleLog.Every("BackpackStore.Open:454", RuleLog.StatusSeconds, $"BackpackStore.Open: returns {interact}");
        }

        return interact;
    }
}
