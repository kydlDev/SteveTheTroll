// ClearDepotsCommand.cs - D-104 (user: "a devcommand that removes all prefabs placed by the mod, so we can start ...

using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Backpack.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.Commands;

/// <summary>
///     D-104 (user: "a devcommand that removes all prefabs placed by the mod, so we can start clean"): console command
///     stt_cleardepots [radius m, default: the whole world]. Removes every troll depot the mod built - the frames
///     (STT_TrollDepot) and the depot chests (piece_chest marked stt_depot) WITH their contents - loaded ones through
///     the game, unloaded ones by deleting their saved world objects (ZDOs). The player's own chests are never touched
///     (no stt_depot mark). Levelled ground stays as it is. Needs devcommands.
/// </summary>
internal sealed class ClearDepotsCommand : SttCommand
{
    private static readonly AccessTools.FieldRef<ZDOMan, Dictionary<ZDOID, ZDO>> Objects =
        AccessTools.FieldRefAccess<ZDOMan, Dictionary<ZDOID, ZDO>>("m_objectsByID");

    public override string Name => "stt_cleardepots";

    public override string Help =>
        "SteveTheTroll test: remove every troll depot (frames + depot chests WITH contents) [within radius m, " +
        "default whole world]";

    protected override void Execute(string[] args)
    {
        float radius = float.MaxValue;
        float r;
        if (args != null && args.Length > 0 &&
            float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r) && r > 0f)
        {
            radius = r;
        }

        Player p = Player.m_localPlayer;
        if (p == null || ZNetScene.instance == null || ZDOMan.instance == null)
        {
            Console.instance.Print("stt_cleardepots: no player / world");
        }
        else if (!Terminal.m_cheat)
        {
            Console.instance.Print("stt_cleardepots: needs devcommands");
        }
        else
        {
            Clear(p.transform.position, radius);
        }
    }

    // Removes every depot frame and depot chest within the radius and says how many.
    private static void Clear(Vector3 at, float radius)
    {
        int frameHash = DepotPrefab.Name.GetStableHashCode();
        List<ZDO> gone = Ours(at, radius, frameHash);
        int frames = 0;
        int chests = 0;
        int loaded = 0;
        long me = ZDOMan.GetSessionID();
        foreach (ZDO z in gone)
        {
            if (z.GetPrefab() == frameHash)
            {
                frames++;
            }
            else
            {
                chests++;
            }

            if (Destroy(z, me))
            {
                loaded++;
            }
        }

        string radiusText = radius < float.MaxValue
            ? $" within {radius.ToString("0", CultureInfo.InvariantCulture)} m"
            : " in the whole world";
        string msg =
            $"stt_cleardepots: removed {frames} depot frame(s) and {chests} depot chest(s) ({loaded} " +
            $"loaded, {gone.Count - loaded} far " +
            $"away" +
            $"){radiusText}";
        Console.instance.Print(msg);
        ModLog.Info($"ClearDepotsCommand: {msg}");
    }

    // The depot frames and the mod's depot chests within the radius of the point.
    private static List<ZDO> Ours(Vector3 at, float radius, int frameHash)
    {
        int chestHash = DepotData.ChestPrefab.GetStableHashCode();
        var gone = new List<ZDO>();
        foreach (ZDO z in Objects(ZDOMan.instance).Values)
        {
            if (z != null)
            {
                int h = z.GetPrefab();
                bool ours = h == frameHash || (h == chestHash && z.GetBool(TrollDepot.FlagKey));
                if (ours && ClearCommand.Within(at, z.GetPosition(), radius))
                {
                    gone.Add(z);
                }
            }
        }

        return gone;
    }

    // Destroys one depot object. Expected outcome: true when it was loaded (its instance went), false when it was far
    // away (its ZDO went).
    private static bool Destroy(ZDO z, long me)
    {
        ZNetView view = ZNetScene.instance.FindInstance(z);
        bool loaded = view != null && view.IsValid();
        if (loaded)
        {
            view.ClaimOwnership();
            ZNetScene.instance.Destroy(view.gameObject);
        }
        else
        {
            z.SetOwner(me);
            ZDOMan.instance.DestroyZDO(z);
        }

        return loaded;
    }
}
