// FrozenRebuild.cs - The last steps that get a frozen troll moving again

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using KydlCore.Features.Diagnostics.Contracts;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Features.Trolls.World.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>The last steps that get a frozen troll moving again.</summary>
internal static class FrozenRebuild
{
    internal static void Climb(ZDO z, Character c, ZNetView view, TrollFrozenWatch.Watch w, FrozenStage stage,
        Vector3 pos)
    {
        float still = Time.time - w.StillSince;
        string who = c != null ? TrollTaming.Tag(c) : "troll " + z.m_uid;
        ModLog.State("troll " + z.m_uid, w.Stage.ToString(), stage.ToString(), "not moved for "
            + still.ToString("F0", CultureInfo.InvariantCulture) +
                                                                               " s at "
                                                                                   + pos.ToString("F0",
                                                                                   CultureInfo.InvariantCulture) +
                                                                               ", loaded " + (c != null) +
                                                                               ", owner here " + z.IsOwner());
        w.Stage = stage;
        if (stage == FrozenStage.Reclaim)
        {
            string text = $"FrozenRebuild: {who} has not moved for {still:F0} s although it should be travelling";
            ModLog.Info(text + " - evidence dumped, player told");
            FlightRecorder.Dump($"{text} (at {pos:F0})");
            TrollFrozenWatch.Tell(w, pos, still);
            if (!z.IsOwner())
            {
                z.SetOwner(ZDOMan.GetSessionID());
            }

            TrollZones.KeepAround(pos);
        }
        else if (stage == FrozenStage.Rebuild)
        {
            Rebuild(view, who, still, pos);
        }
        else if (stage == FrozenStage.CatchUp)
        {
            ModLog.Warn($"FrozenRebuild: {who} still frozen after {still:F0} s - it is moved along its route");
        }
        else
        {
            // it moves again, or it is only watched
        }
    }

    // T-214 B2: ZNetScene.Destroy(go) DESTROYS the ZDO of an owned object (the troll and its backpack were gone in
    // cliff-walk-high-down) - only the instance may go; the ZDO stays and the game builds the troll again
    internal static void Rebuild(ZNetView view, string who, float still, Vector3 pos)
    {
        if (view != null && view.IsValid())
        {
            ZDO zdo = view.GetZDO();
            view.ClaimOwnership();
            bool dropped = TrollFrozenWatch.DropInstanceKeepZdo(view);
            bool there = zdo != null && ZDOMan.instance.GetZDO(zdo.m_uid) != null;
            ModLog.Warn($"FrozenRebuild: {who} rebuilt from its ZDO={dropped} (frozen for {still:F0} s), its ZDO is " +
                        $"still there={there}");
        }
        else
        {
            TrollZones.KeepAround(pos);
        }
    }
}
