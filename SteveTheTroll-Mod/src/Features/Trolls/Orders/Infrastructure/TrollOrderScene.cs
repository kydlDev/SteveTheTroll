// TrollOrderScene.cs - The attack key, step 2 (D-170, split out of TrollOrders for S3776): finds the nearest ...

using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Infrastructure;
using SteveTheTroll.Features.Trolls.Orders.Application;
using SteveTheTroll.Features.Trolls.Orders.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Orders.Infrastructure;

/// <summary>
///     The attack key, step 2 (D-170, split out of TrollOrders for S3776): finds the nearest own troll, takes over its
///     steering when another client owns it, looks at what the crosshair is on, and says why the pipeline refused.
/// </summary>
internal static class TrollOrderScene
{
    /// The nearest own troll and what the player looks at, written into the scene and the key record.
    internal static void Find(TrollOrders.KeyRecord rec, ref OrderScene scene)
    {
        Character troll = TrollOrderTarget.Nearest(scene.Player);
        ZNetView view = troll != null ? troll.GetComponent<ZNetView>() : null;
        bool valid = view != null && view.IsValid();
        rec.Troll = troll != null ? TrollTaming.Tag(troll) : "none";
        rec.Owner = valid ? view.IsOwner().ToString() : "no valid view";
        if (valid && !view.IsOwner())
        {
            TakeOver(troll, view, scene.Player);
        }

        bool steer = valid && view.IsOwner();
        rec.Steer = steer;
        rec.Camera = GameCamera.instance != null;
        scene.Troll = troll;
        scene.View = view;
        scene.Steer = steer;
        if (steer)
        {
            Look(rec, ref scene);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderScene.Find:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderScene.Find:0", RuleLog.StatusSeconds,
                $"TrollOrderScene.Find: troll {rec.Troll}, owner {rec.Owner}, steer {steer}, " +
                $"candidate {rec.Candidate}");
        }
    }

    /// D-066 (TEST-029: "steered by another client" twice): the owner of the troll gives an order -> takes over its
    /// steering.
    private static void TakeOver(Character troll, ZNetView view, Player player)
    {
        ModLog.Info("TrollOrders: " + TrollTaming.Tag(troll) + " was steered by client " +
                    view.GetZDO().GetOwner() + " - " + player.GetPlayerName() + " takes it over");
        view.ClaimOwnership();
    }

    private static void Look(TrollOrders.KeyRecord rec, ref OrderScene scene)
    {
        GameObject source;
        Character creature = TrollOrderTarget.Look(scene.Player, out source);
        rec.Candidate = source != null ? source.name + " (a source)" : "none";
        if (creature != null)
        {
            rec.Candidate = creature.name;
        }

        scene.Creature = creature;
        scene.Source = source;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderScene.Look:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderScene.Look:0", RuleLog.StatusSeconds, $"TrollOrderScene.Look: candidate {rec.Candidate}");
        }
    }

    /// The facts the order pipeline decides on.
    internal static OrderInput Input(in OrderScene scene)
    {
        var input = new OrderInput
        {
            KeyPressed = scene.Pressed,
            PlayerAlive = scene.Alive,
            UiBlocked = scene.Blocked,
            HasTroll = scene.Troll != null,
            CanSteer = scene.Steer,
            HasCreature = scene.Creature != null,
            HasSource = scene.Source != null,
            SourceIsWall = scene.Source != null && TrollWalls.IsWall(scene.Source)
        };
        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderScene.Input:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderScene.Input:0", RuleLog.StatusSeconds,
                $"TrollOrderScene.Input: returns key {input.KeyPressed}, alive {input.PlayerAlive}, " +
                $"troll {input.HasTroll}");
        }

        return input;
    }

    /// The pipeline refused: says which rule, for the two refusals a player can act on. Returns whether it was a
    /// success (false).
    internal static bool Explain(in OrderScene scene, OperationResponse<OrderKind> decision)
    {
        if (decision.Reason == OrderPipeline.NoTroll)
        {
            ModLog.Info("TrollOrders: attack key - no own tamed troll within " + TrollOrders.OrderRange + " m");
        }
        else if (decision.Reason == OrderPipeline.NoSteer)
        {
            ModLog.Warn("TrollOrders: " + TrollTaming.Tag(scene.Troll) + " cannot be steered here (valid " +
                        (scene.View != null && scene.View.IsValid()) + ")");
        }
        else
        {
            // nothing else to do for this case
        }

        bool isSuccess = decision.IsSuccess;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollOrderScene.Explain:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollOrderScene.Explain:0", RuleLog.StatusSeconds,
                $"TrollOrderScene.Explain: returns {isSuccess} - reason {decision.Reason}");
        }

        return isSuccess;
    }
}
