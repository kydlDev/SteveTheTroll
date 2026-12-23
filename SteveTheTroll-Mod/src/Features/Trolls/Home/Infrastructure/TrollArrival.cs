// TrollArrival.cs - D-043: a newly tamed troll walks to the player who tamed it (follow) and, once within ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Home.Infrastructure;

/// <summary>
///     D-043: a newly tamed troll walks to the player who tamed it (follow) and, once within ArriveMetres, stays there
///     and waits for orders (follow off, patrol point here) with a message to that player. Added on the client that
///     tamed it (owner of the troll's ZDO); gives up after GiveUpSeconds. Lost when the troll unloads before it arrives
///     (it then simply follows). D-058 / D-062: after arriving it is idle - TrollIdle sends it farming after
///     AutoFarmSeconds (2 min) without an order.
/// </summary>
internal sealed class TrollArrival : MonoBehaviour
{
    private const float BeyondKeepOut = 2f;
    private const double StatusPause = 5d;

    private const float ArriveMetres = 5f;
    private const float GiveUpSeconds = 180f;
    private const float CheckSeconds = 0.5f;
    private MonsterAI _ai;
    private Player _player;
    private float _start;
    private float _next;

    private void Update()
    {
        if (ModLog.IsDue("TrollArrival.status", StatusPause))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TrollArrival.status", StatusPause,
                    "TrollArrival: " + TrollTaming.Tag(this) + " walking to its player, " +
                    (Time.time - _start).ToString("F1", CultureInfo.InvariantCulture) + " s so far (gives up after " + GiveUpSeconds.ToString("F0", CultureInfo.InvariantCulture) +
                    " s)");
            }
        }

        if (Time.time >= _next)
        {
            _next = Time.time + CheckSeconds;
            if (_player == null || _ai == null)
            {
                ModLog.Verbose("TrollArrival: " + TrollTaming.Tag(this) + " lost its player / AI - done");
                Destroy(this);
            }
            else
            {
                CheckArrived();
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Update:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollArrival.Update:0", RuleLog.StatusSeconds, $"TrollArrival.Update: done (tick {Environment.TickCount})");
        }
    }

    // The troll stays and waits once it is near the player or has walked too long.
    private void CheckArrived()
    {
        float d = Vector3.Distance(transform.position, _player.transform.position);
        bool late = Time.time - _start > GiveUpSeconds;
        if (d <= Math.Max(ArriveMetres, ModSettings.PlayerKeepOutRange.Value + BeyondKeepOut) || late)
        {
            TrollTaming.StopFollow(_ai);
            _ai.SetPatrolPoint();
            ModLog.Info("TrollArrival: " + TrollTaming.Tag(this) +
                        (late
                            ? " gave up walking after " + GiveUpSeconds + " s"
                            : " arrived (" + d.ToString("F1", CultureInfo.InvariantCulture) + " m)") + " - stays and waits for orders");
            if (!late && _player == Player.m_localPlayer)
            {
                Notify.Show(Loc.T("stevethetroll_troll_waits", Shown()), Notify.Kind.Good);
            }

            Destroy(this);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.CheckArrived:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollArrival.CheckArrived:0", RuleLog.StatusSeconds,
                $"TrollArrival.CheckArrived: distance {d:F1} m, late {late}");
        }
    }

    internal static TrollArrival Begin(Character troll, Player player)
    {
        MonsterAI ai = troll != null ? troll.GetComponent<MonsterAI>() : null;
        if (ai == null || player == null)
        {
            ModLog.Warn($"TrollArrival: no AI / player - the troll stays where it is (tick {Environment.TickCount})");
            return null;
        }

        TrollArrival a = troll.gameObject.AddComponent<TrollArrival>();
        a._player = player;
        a._ai = ai;
        a._start = Time.time;
        ai.SetFollowTarget(player.gameObject);
        TrollFollowTimeout.Touch(troll);
        ModLog.Info("TrollArrival: " + TrollTaming.Tag(troll) + " walks to " + player.GetPlayerName() + " (" +
                    Vector3.Distance(troll.transform.position, player.transform.position).ToString("F1", CultureInfo.InvariantCulture) + " m)");
        TrollArrival begin = a;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Begin:105", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollArrival.Begin:105", RuleLog.StatusSeconds, $"TrollArrival.Begin: returns {begin}");
        }

        return begin;
    }

    private string Shown()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Shown", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollArrival.Shown", RuleLog.StatusSeconds, $"TrollArrival.Shown: entered (tick {Environment.TickCount})");
        }

        string shownName = TrollTaming.ShownName(this);
        if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Shown:123", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollArrival.Shown:123", RuleLog.StatusSeconds, $"TrollArrival.Shown: returns {shownName}");
        }

        return shownName;
    }
}
