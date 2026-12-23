// TrollTaming.Split1.cs - Size split of TrollTaming (PROJECT_RULES 7): the members of TrollTaming.cs that did ...

using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

// Size split of TrollTaming (PROJECT_RULES 7): the members of TrollTaming.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollTaming
{
    /// Nearest slipper wearer to pos (any distance; null if none) and its distance in metres (-1 if none).
    internal static Player NearestWearer(Vector3 pos, out float distance)
    {
        if (RuleLog.Due("TrollTaming.NearestWearer", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.NearestWearer", RuleLog.StatusSeconds, $"TrollTaming.NearestWearer(pos={pos})");
        }

        Player best = null;
        distance = -1f;
        foreach (Player p in Player.GetAllPlayers())
        {
            if (p == null || p.IsDead() || !Wears(p))
            {
                continue;
            }

            float d = Vector3.Distance(pos, p.transform.position);
            if (best == null || d < distance)
            {
                best = p;
                distance = d;
            }
        }

        Player nearestWearer = best;
        if (RuleLog.Due("TrollTaming.NearestWearer:504", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.NearestWearer:504", RuleLog.StatusSeconds,
                $"TrollTaming.NearestWearer: returns {nearestWearer}");
        }

        return nearestWearer;
    }


    /// D-076: how many of the player's own tamed trolls are loaded within range metres of the player.
    internal static int OwnTrollCount(Player p, float range)
    {
        if (RuleLog.Due("TrollTaming.OwnTrollCount", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.OwnTrollCount", RuleLog.StatusSeconds,
                $"TrollTaming.OwnTrollCount(p={p}, range={range})");
        }

        if (p == null)
        {
            if (RuleLog.Due("TrollTaming.OwnTrollCount:525", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TrollTaming.OwnTrollCount:525", RuleLog.StatusSeconds,
                    $"TrollTaming.OwnTrollCount: returns 0 - inputs (p={p}, range={range})");
            }

            return 0;
        }

        long id = p.GetPlayerID();
        int n = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (TrollIs.TamedBy(c, id) &&
                Vector3.Distance(p.transform.position, c.transform.position) <= range)
            {
                n++;
            }
        }

        int ownTrollCount = n;
        if (RuleLog.Due("TrollTaming.OwnTrollCount:548", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.OwnTrollCount:548", RuleLog.StatusSeconds,
                $"TrollTaming.OwnTrollCount: returns {ownTrollCount}");
        }

        return ownTrollCount;
    }


    /// D-076: own tamed trolls a wearer may have: 1, or CostumeItems.SetTrollLimit (5) while the set effect "Steve The
    /// Troll" is on.
    internal static int TrollLimit(Player p)
    {
        if (RuleLog.Due("TrollTaming.TrollLimit", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.TrollLimit", RuleLog.StatusSeconds, $"TrollTaming.TrollLimit(p={p})");
        }

        int h = CostumeItems.SetEffectHash;
        bool wears = p != null && h != 0 && p.GetSEMan() != null && p.GetSEMan().HaveStatusEffect(h);
        int limit = wears ? CostumeItems.SetTrollLimit : 1;
        if (RuleLog.Due("TrollTaming.TrollLimit:end", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.TrollLimit:end", RuleLog.StatusSeconds,
                $"TrollTaming.TrollLimit: returns {limit}");
        }

        return limit;
    }


    /// The player's own tamed troll among the loaded characters, nearest to the player (null if none loaded); distance
    /// in metres (-1).
    internal static Character OwnTroll(Player p, out float distance)
    {
        if (RuleLog.Due("TrollTaming.OwnTroll", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.OwnTroll", RuleLog.StatusSeconds, $"TrollTaming.OwnTroll(p={p})");
        }

        Character best = null;
        distance = -1f;
        if (p != null)
        {
            CollectOwn(p.GetPlayerID());
            best = NearestOwn(p, out distance);
        }

        if (RuleLog.Due("TrollTaming.OwnTroll:590", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.OwnTroll:590", RuleLog.StatusSeconds,
                $"TrollTaming.OwnTroll: returns {best} - distance {distance}");
        }

        return best;
    }


    // Fills Trolls with the living tamed trolls of this player id.
    private static void CollectOwn(long id)
    {
        Trolls.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (TrollIs.TamedBy(c, id))
            {
                Trolls.Add(c);
            }
        }

        if (RuleLog.Due("TrollTaming.CollectOwn:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.CollectOwn:0", RuleLog.StatusSeconds,
                $"TrollTaming.CollectOwn: {Trolls.Count} troll(s) for id {id}");
        }
    }


    // The nearest of Trolls to the player. Expected outcome: null with -1 when Trolls is empty.
    private static Character NearestOwn(Player p, out float distance)
    {
        Character best = null;
        distance = -1f;
        foreach (Character c in Trolls)
        {
            float d = Vector3.Distance(p.transform.position, c.transform.position);
            if (best == null || d < distance)
            {
                best = c;
                distance = d;
            }
        }

        if (RuleLog.Due("TrollTaming.NearestOwn:631", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollTaming.NearestOwn:631", RuleLog.StatusSeconds,
                $"TrollTaming.NearestOwn: returns {best} - distance {distance}");
        }

        return best;
    }
}
