// BackpackStore.Kept.cs - the unpacked chests of a troll, kept until their saved data changes

using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Backpack.Infrastructure;

/// <summary>
///     Unpacking a saved chest builds every item in it again (about 6 ms for a pickup into a nearly full backpack,
///     measured in game 2026-12-22). The unpacked chests are kept, and read again only when the troll's ZDO holds
///     another byte array than the one they came from: a write of ours, the store window or another player's game
///     always sets a new array.
/// </summary>
internal static partial class BackpackStore
{
    private const int MaxKeptTrolls = 200;
    private static readonly Dictionary<ZDOID, KeptChests> Kept = new();

    /// Chest i of the troll to look at (never hand it out: a caller that changes it uses Read). Expected outcome: the
    /// same content as Read.
    private static Inventory Peek(ZDO zdo, int i)
    {
        if (zdo == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("BackpackStore.Peek:none", RuleLog.StatusSeconds,
                    $"BackpackStore.Peek(i={i}): no ZDO, an empty chest");
            }

            return Read(zdo, i);
        }

        KeptChests kept = ChestsOf(zdo);
        byte[] data = zdo.GetByteArray(Keys[i]);
        bool known = kept.Chests[i] != null && ReferenceEquals(kept.Data[i], data);
        if (!known)
        {
            kept.Chests[i] = Read(zdo, i);
            kept.Data[i] = data;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("BackpackStore.Peek", RuleLog.StatusSeconds,
                $"BackpackStore.Peek(zdo={zdo}, i={i}): known={known}, {kept.Chests[i].NrOfItems()} stack(s)");
        }

        return kept.Chests[i];
    }

    private static KeptChests ChestsOf(ZDO zdo)
    {
        KeptChests kept;
        if (!Kept.TryGetValue(zdo.m_uid, out kept))
        {
            if (Kept.Count >= MaxKeptTrolls)
            {
                Kept.Clear();
            }

            kept = new KeptChests();
            Kept[zdo.m_uid] = kept;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("BackpackStore.ChestsOf", RuleLog.StatusSeconds,
                $"BackpackStore.ChestsOf(zdo={zdo}): {Kept.Count} troll(s) kept");
        }

        return kept;
    }

    /// The chest that was just written is the content of the ZDO's new array.
    private static void KeepWritten(ZDO zdo, int i, Inventory inv)
    {
        KeptChests kept = ChestsOf(zdo);
        kept.Chests[i] = inv;
        kept.Data[i] = zdo.GetByteArray(Keys[i]);
        if (RuleLog.IsOn())
        {
            ModLog.Every("BackpackStore.KeepWritten", RuleLog.StatusSeconds,
                $"BackpackStore.KeepWritten(zdo={zdo}, i={i})");
        }
    }

    private static void ForgetChests(ZDO zdo)
    {
        bool had = Kept.Remove(zdo.m_uid);
        if (RuleLog.IsOn())
        {
            ModLog.Every("BackpackStore.ForgetChests", RuleLog.StatusSeconds,
                $"BackpackStore.ForgetChests(zdo={zdo}): had={had}");
        }
    }

    private sealed class KeptChests
    {
        internal readonly Inventory[] Chests = new Inventory[ChestCount];
        internal readonly byte[][] Data = new byte[ChestCount][];
    }
}
