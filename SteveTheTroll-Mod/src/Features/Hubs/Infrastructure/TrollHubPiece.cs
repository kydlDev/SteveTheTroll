// TrollHubPiece.cs - D-135: on the hub prefab. The first frame after the player placed it (its creator is ...

using System.Collections.Generic;
using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Domain;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135: on the hub prefab. The first frame after the player placed it (its creator is set by then) the owner's
///     client numbers it (HUB 1, 2, 3 ...: the smallest free number of that player), stores owner and name in the ZDO
///     and levels the ground around it. The rules (10 per player, 2000 m apart) are checked before it is placed
///     (HubPlacement).
/// </summary>
internal class TrollHubPiece : MonoBehaviour
{
    private const float TrySeconds = 5f;
    private const double StatusPause = 10d;

    private ZNetView _nview;
    private Piece _piece;
    private float _tries;

    private void Awake()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollHubPiece.Awake", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHubPiece.Awake", RuleLog.StatusSeconds, $"TrollHubPiece.Awake: entered (tick {Environment.TickCount})");
        }

        _nview = GetComponent<ZNetView>();
        _piece = GetComponent<Piece>();
    }

    private void Update()
    {
        if (ModLog.IsDue("TrollHubPiece.status", StatusPause))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollHubPiece.status", StatusPause,
                    "TrollHubPiece: " + name + " waiting for its creator, tried " + _tries.ToString("F1", CultureInfo.InvariantCulture) + " s");
            }
        }

        bool mine = _nview != null && _nview.IsValid() && _nview.IsOwner();
        if (mine)
        {
            Number(_nview.GetZDO());
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollHubPiece.Update:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHubPiece.Update:0", RuleLog.StatusSeconds,
                $"TrollHubPiece.Update: owner {mine} (tick {Environment.TickCount})");
        }
    }

    // Numbers the hub once its creator is known (a hub the game spawned without a builder is not ours to number: it
    // gives up after 5 s).
    private void Number(ZDO zdo)
    {
        long creator = _piece != null ? _piece.GetCreator() : 0L;
        if (zdo.GetInt(HubRegistry.NumberKey) > 0)
        {
            enabled = false;
        }
        else if (creator == 0L)
        {
            _tries += Time.deltaTime;
            if (_tries > TrySeconds)
            {
                enabled = false;
            }
        }
        else
        {
            SetUp(zdo, creator);
            enabled = false;
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollHubPiece.Number:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHubPiece.Number:0", RuleLog.StatusSeconds,
                $"TrollHubPiece.Number: done - creator {creator} - inputs (zdo={zdo})");
        }
    }

    // Writes the owner, number and name of the hub, levels the ground and tells the builder.
    private void SetUp(ZDO zdo, long creator)
    {
        var used = new List<int>();
        foreach (HubInfo h in HubRegistry.Own(creator))
        {
            used.Add(h.Number);
        }

        int no = HubRules.NextNumber(used);
        Player p = Player.m_localPlayer;
        zdo.Set(HubRegistry.OwnerKey, creator);
        zdo.Set(HubRegistry.OwnerNameKey, p != null && p.GetPlayerID() == creator ? p.GetPlayerName() : "");
        zdo.Set(HubRegistry.NumberKey, no);
        zdo.Set(HubRegistry.NameKey, HubRules.DefaultName(no));
        bool levelled = DepotGround.FlattenHub(transform.position);
        ModLog.Info("TrollHubPiece: " + HubRules.DefaultName(no) + " set up at " + transform.position.ToString("F1", CultureInfo.InvariantCulture) +
                    " for player " + creator +
                    (levelled ? ", ground levelled" : ", ground NOT levelled (no level op)"));
        HubRegistry.All(true);
        if (p != null && p.GetPlayerID() == creator)
        {
            Notify.Show(Loc.T("stevethetroll_hub_msg_built", HubRules.DefaultName(no)), Notify.Kind.Good);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollHubPiece.SetUp:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollHubPiece.SetUp:0", RuleLog.StatusSeconds,
                $"TrollHubPiece.SetUp: done - number {no} - inputs (zdo={zdo}, creator={creator})");
        }
    }
}
