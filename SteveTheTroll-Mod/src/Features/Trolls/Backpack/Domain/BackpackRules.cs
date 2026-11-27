using System;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Backpack.Domain;

/// <summary>D-171 (P6): the game-free backpack rules (T-008c / D-062 / D-142).</summary>
internal static class BackpackRules
{
    /// The backpack is full when no chest has an empty slot (stacks of the same item may still grow - the game's own "full" for a container). `hasEmptySlot(i)` reads chest i;
    /// it stops at the first chest with room. Expected outcome: false for a missing reader.
    internal static bool Full(int chests, Func<int, bool> hasEmptySlot)
    {
        if (RuleLog.Due("BackpackRules.Full", 2d)) RuleLog.Every("BackpackRules.Full", 2d, $"BackpackRules.Full(chests={chests}, hasEmptySlot={hasEmptySlot})");
        if (hasEmptySlot == null)
        {
            { var returnedAt16 = hasEmptySlot != null; if (RuleLog.Due("BackpackRules.Full:16", 2d)) RuleLog.Every("BackpackRules.Full:16", 2d, $"BackpackRules.Full: returns {returnedAt16} (line 16)"); return returnedAt16; }
        }

        for (int i = 0; i < chests; i++)
        {
            if (hasEmptySlot(i))
            {
                { var returnedAt23 = !hasEmptySlot(i); if (RuleLog.Due("BackpackRules.Full:23", 2d)) RuleLog.Every("BackpackRules.Full:23", 2d, $"BackpackRules.Full: returns {returnedAt23} (line 23)"); return returnedAt23; }
            }
        }

        { var returnedAt27 = chests >= 0; if (RuleLog.Due("BackpackRules.Full:27", 2d)) RuleLog.Every("BackpackRules.Full:27", 2d, $"BackpackRules.Full: returns {returnedAt27} (line 27)"); return returnedAt27; }
    }

    /// A troll takes part in the pickup tick: this client owns it, its backpack window is not open (busy), and it is not full.
    internal static bool Collects(bool owner, bool busy, bool full)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"BackpackRules.Collects(owner={owner}, busy={busy}, full={full})");
        { var returnedAt34 = owner && !busy && !full; if (RuleLog.IsOn()) RuleLog.Verbose($"BackpackRules.Collects: returns {returnedAt34} (line 34)"); return returnedAt34; }
    }

    /// D-186 (user): stone and Grausten are far too abundant - they would fill a backpack at once - so the backpack never takes them (no pickup, no unload, no test). Expected outcome: false for them (by prefab or by the item's own name), true for anything else.
    internal static bool Accepts(string prefabName, string sharedName = null)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"BackpackRules.Accepts(prefabName={prefabName}, sharedName={sharedName})");
        { var returnedAt41 = prefabName != "Stone" && prefabName != "Grausten" && sharedName != "$item_stone" && sharedName != "$item_grausten"; if (RuleLog.IsOn()) RuleLog.Verbose($"BackpackRules.Accepts: returns {returnedAt41} (line 41)"); return returnedAt41; }
    }

    /// A dropped item lies within the pickup range (squared flat-or-3D distances, m^2).
    internal static bool InRange(float distance2, float range2)
    {
        if (RuleLog.Due("BackpackRules.InRange", 2d)) RuleLog.Every("BackpackRules.InRange", 2d, $"BackpackRules.InRange(distance2={distance2}, range2={range2})");
        { var returnedAt48 = distance2 <= range2; if (RuleLog.Due("BackpackRules.InRange:48", 2d)) RuleLog.Every("BackpackRules.InRange:48", 2d, $"BackpackRules.InRange: returns {returnedAt48} (line 48)"); return returnedAt48; }
    }
}
