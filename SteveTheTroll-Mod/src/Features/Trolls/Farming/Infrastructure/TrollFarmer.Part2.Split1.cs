using System;
using KydlCore.Common;
using KydlCore.Core;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Domain;
using SteveTheTroll.Features.Trolls.Recovery.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

// Size split of TrollFarmer (PROJECT_RULES 7): the members of TrollFarmer.Part2.cs that did not fit the 500-line limit, unchanged.
internal sealed partial class TrollFarmer
{

    // D-062: a full backpack ends farming - the troll walks to the owner's bed (T-008e). Expected outcome: true = it is
    // full.
    private bool Full()
    {
        _nextFullCheck = Time.time + FullCheckSeconds;
        ZNetView view = GetComponent<ZNetView>();
        if (view == null || !view.IsValid() || !BackpackStore.IsFull(view.GetZDO()))
        {
            {
                bool isFull = IsFull;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:444", 2d))
                {
                    ModLog.Every("TrollFarmer.Full:444", 2d, $"TrollFarmer.Full: returns {isFull} (line 444)");
                }

                return isFull;
            }
        }

        ModLog.Info("TrollFarmer: " + TrollTaming.Tag(this) + " backpack is full - goes to " +
                    HubRegistry.DestinationName(GetComponent<Character>()));
        if (Travelling && _toSpot)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.SpotCancelled, "backpack full");
        }

        if (!IsFull)
        {
            FarmHomeTrip.Note(GetComponent<Character>(), TripGrammar.Full);
        }

        GoingHome = true;
        Auto = true;
        IsFull = true;
        Target = null;
        _hit = null;
        CurrentItem = "";
        Travelling = false;
        if (IsMine())
        {
            Notify.Show(
                Loc.T("stevethetroll_backpack_full", Shown(), HubRegistry.DestinationName(GetComponent<Character>())),
                Notify.Kind.Farm);
        }

        {
            bool fullResult = IsFull;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Full:481", 2d))
            {
                ModLog.Every("TrollFarmer.Full:481", 2d, $"TrollFarmer.Full: returns {fullResult} (line 481)");
            }

            return fullResult;
        }
    }


    internal bool IsMine()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.IsMine", 2d))
        {
            ModLog.Every("TrollFarmer.IsMine", 2d, $"TrollFarmer.IsMine: entered (tick {Environment.TickCount})");
        }

        return TrollTaming.Owner(GetComponent<Character>()) ==
               (Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : -1L);
    }


    internal string Shown()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Shown", 2d))
        {
            ModLog.Every("TrollFarmer.Shown", 2d, $"TrollFarmer.Shown: entered (tick {Environment.TickCount})");
        }

        {
            string shownName = TrollTaming.ShownName(this);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Shown:510", 2d))
            {
                ModLog.Every("TrollFarmer.Shown:510", 2d, $"TrollFarmer.Shown: returns {shownName} (line 510)");
            }

            return shownName;
        }
    }


    /// The farmer removes itself (the game's AI runs again).
    internal void Remove()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollFarmer.Remove", 2d))
        {
            ModLog.Every("TrollFarmer.Remove", 2d, $"TrollFarmer.Remove: entered (tick {Environment.TickCount})");
        }

        Destroy(this);
    }
}
