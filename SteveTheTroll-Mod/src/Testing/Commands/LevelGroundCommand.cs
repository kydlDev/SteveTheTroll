// LevelGroundCommand.cs - D-105 (TEST-044: the depot levelling made a spike and a pit): console command ...

using System.Collections.Generic;
using System.Linq;
using SteveTheTroll.Core;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.Commands;

/// <summary>
///     D-105 (TEST-044: the depot levelling made a spike and a pit): console command stt_levelground. Levels one 14 x
///     14 m square flat (DepotGround.RepairRadius) - around the nearest troll depot within 15 m at the height it stands
///     on, or else around the player at the height of the player's feet. Saved and synced like hoe work. Needs
///     devcommands.
/// </summary>
internal sealed class LevelGroundCommand : SttCommand
{
    private const float SamePlaceMetres = 0.5f;

    private const float DepotSearch = 15f;
    public override string Name => "stt_levelground";

    public override string Help =>
        "SteveTheTroll test: level a 14 x 14 m square flat (at the nearest troll depot within 15 m, else where you " +
        "stand)";

    protected override void Execute(string[] args)
    {
        Player p = Player.m_localPlayer;
        if (p == null || ZNetScene.instance == null)
        {
            Console.instance.Print("stt_levelground: no player / world");
            return;
        }

        if (!Terminal.m_cheat)
        {
            Console.instance.Print("stt_levelground: needs devcommands");
            return;
        }

        Vector3 centre = p.transform.position;
        float height = centre.y;
        string where = "where you stand";
        List<Vector3> frames = DepotFrames();
        List<Vector3> near = frames.Where(at => Vector3.Distance(at, p.transform.position) <= DepotSearch).ToList();
        if (near.Count > 0)
        {
            // the lowest frame of that stack is the one standing on the ground
            centre = near.OrderBy(at => Vector3.Distance(at, p.transform.position)).First();
            Vector3 middle = centre;
            height = frames.Where(at => Flat(at - middle) < SamePlaceMetres).Min(at => at.y);
            where = $"at the troll depot {Vector3.Distance(centre, p.transform.position):0} m away";
        }

        bool ok = DepotGround.Repair(centre, height);
        string msg = ok
            ? $"stt_levelground: levelled {(2f * DepotGround.RepairRadius).ToString("0", CultureInfo.InvariantCulture)} " +
              $"x {(2f * DepotGround.RepairRadius).ToString("0", CultureInfo.InvariantCulture)} m {where} at height {height:F1}"
            : "stt_levelground: the level op is not available";
        Console.instance.Print(msg);
        ModLog.Info($"LevelGroundCommand: {msg}");
    }

    private static float Flat(Vector3 way)
    {
        return RuleLog.Decision("LevelGroundCommand.Flat", new Vector2(way.x, way.z).magnitude);
    }

    private static List<Vector3> DepotFrames()
    {
        List<Vector3> frames = Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None)
            .Where(view => view.IsValid() && Utils.GetPrefabName(view.gameObject) == DepotPrefab.Name)
            .Select(view => view.transform.position).ToList();
        ModLog.Verbose($"LevelGroundCommand.DepotFrames: returns {frames.Count} frame(s)");
        return frames;
    }
}
