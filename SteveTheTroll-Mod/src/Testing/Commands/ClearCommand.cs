// ClearCommand.cs - D-093 (user: "a command that kills all (players not included) in a 500m circular area ...

using SteveTheTroll.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace SteveTheTroll.Testing.Commands;

/// <summary>
///     D-093 (user: "a command that kills all (players not included) in a 500m circular area ... a clean test"):
///     console command stt_clear [radius m, default 500] [drops]. Every creature (anything with a Character that is not
///     a Player - wild, tamed, our own trolls too) within the radius of the local player, measured flat (x / z), is
///     removed: loaded ones through the game, unloaded ones by deleting their saved world objects (ZDOs), so the far
///     parts of the circle are clean too. Default: removed without
///     drops;
///     "drops" = loaded creatures are killed (they drop their loot), unloaded ones are still removed. Needs devcommands
///     like the game's own.
/// </summary>
internal sealed class ClearCommand : SttCommand
{
    private const int ByRemoving = 2;
    private const float DeadlyDamage = 1e10f;

    internal const float DefaultRadius = 500f;
    internal const float MaxRadius = 5000f;

    private static readonly AccessTools.FieldRef<ZDOMan, Dictionary<ZDOID, ZDO>> Objects =
        AccessTools.FieldRefAccess<ZDOMan, Dictionary<ZDOID, ZDO>>("m_objectsByID");

    public override string Name => "stt_clear";

    public override string Help =>
        "SteveTheTroll test: remove every creature (no players) within [radius=500] m; add 'drops' to kill the " +
        "loaded ones instead";

    protected override void Execute(string[] args)
    {
        float radius = DefaultRadius;
        bool drops = false;
        if (args != null)
        {
            foreach (string a in args)
            {
                float r;
                if (string.Equals(a, "drops", StringComparison.OrdinalIgnoreCase))
                {
                    drops = true;
                }
                else if (float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out r))
                {
                    radius = r;
                }
                else
                {
                    // nothing else to do for this case
                }
            }
        }

        radius = Mathf.Clamp(radius, 1f, MaxRadius);
        Player p = Player.m_localPlayer;
        if (p == null || ZNetScene.instance == null || ZDOMan.instance == null)
        {
            Console.instance.Print("stt_clear: no player / world");
        }
        else if (!Terminal.m_cheat)
        {
            Console.instance.Print("stt_clear: needs devcommands");
        }
        else
        {
            ClearAround(p.transform.position, radius, drops);
        }
    }

    // Kills or removes the loaded creatures around the point (players stay), then removes the unloaded ones.
    private static void ClearAround(Vector3 at, float radius, bool drops)
    {
        int killed;
        int removed;
        var loaded = new HashSet<ZDO>();
        ClearLoaded(at, radius, drops, loaded, out killed, out removed);
        int far = ClearUnloaded(at, radius, loaded);
        string msg =
            $"stt_clear: {(drops ? $"{killed} killed, " : "")}{removed} removed nearby, {far} removed in unloaded " +
            $"areas (radius {radius.ToString("0", CultureInfo.InvariantCulture)} m, players kept)";
        Console.instance.Print(msg);
        ModLog.Info($"ClearCommand: {msg}");
    }

    private static void ClearLoaded(Vector3 at, float radius, bool drops, HashSet<ZDO> loaded, out int killed,
        out int removed)
    {
        killed = 0;
        removed = 0;
        foreach (Character c in new List<Character>(Character.GetAllCharacters()))
        {
            if (c != null && !(c is Player))
            {
                ZNetView view = c.GetComponent<ZNetView>();
                if (view != null && view.GetZDO() != null)
                {
                    loaded.Add(view.GetZDO());
                }

                int how = Within(at, c.transform.position, radius) ? Discard(c, view, drops) : 0;
                if (how == 1)
                {
                    killed++;
                }
                else if (how == ByRemoving)
                {
                    removed++;
                }
                else
                {
                    // nothing else to do for this case
                }
            }
        }
    }

    // Kills the creature (1) when asked to and it is alive, else removes it from the world (2); 0 = nothing done.
    private static int Discard(Character c, ZNetView view, bool drops)
    {
        int how = 0;
        if (drops && !c.IsDead())
        {
            var hit = new HitData { m_point = c.transform.position };
            hit.m_damage.m_damage = DeadlyDamage;
            c.Damage(hit);
            how = 1;
        }
        else if (view != null && view.IsValid())
        {
            view.ClaimOwnership();
            ZNetScene.instance.Destroy(c.gameObject);
            how = ByRemoving;
        }
        else
        {
            // nothing else to do for this case
        }

        return how;
    }

    // Removes the creature ZDOs around the point that are not loaded. Returns how many.
    private static int ClearUnloaded(Vector3 at, float radius, HashSet<ZDO> loaded)
    {
        HashSet<int> creatures = CreaturePrefabs();
        var gone = new List<ZDO>();
        foreach (ZDO z in Objects(ZDOMan.instance).Values)
        {
            if (z != null && !loaded.Contains(z) && creatures.Contains(z.GetPrefab()) &&
                Within(at, z.GetPosition(), radius))
            {
                gone.Add(z);
            }
        }

        int far = 0;
        long me = ZDOMan.GetSessionID();
        foreach (ZDO z in gone)
        {
            if (ZNetScene.instance.FindInstance(z) == null) // loaded meanwhile: handled above / next run
            {
                z.SetOwner(me);
                ZDOMan.instance.DestroyZDO(z);
                far++;
            }
        }

        return far;
    }

    /// Pure: flat (x / z) distance within the radius, inclusive.
    internal static bool Within(Vector3 centre, Vector3 point, float radius)
    {
        float dx = point.x - centre.x;
        float dz = point.z - centre.z;
        return dx * dx + dz * dz <= radius * radius;
    }

    private static HashSet<int> CreaturePrefabs()
    {
        var set = new HashSet<int>();
        foreach (GameObject go in ZNetScene.instance.m_prefabs)
        {
            if (go != null && go.GetComponent<Character>() != null && go.GetComponent<Player>() == null)
            {
                set.Add(go.name.GetStableHashCode());
            }
        }

        return set;
    }
}
