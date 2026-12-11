using System;
using KydlCore.Common;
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
    private const float ArriveMetres = 5f, GiveUpSeconds = 180f, CheckSeconds = 0.5f;
    private MonsterAI _ai;
    private Player _player;
    private float _start, _next;

    private void Update()
    {
        if (ModLog.IsDue("TrollArrival.status", 5d))
        {
            ModLog.Every("TrollArrival.status", 5d,
                "TrollArrival: " + TrollTaming.Tag(this) + " walking to its player, " +
                (Time.time - _start).ToString("F1") + " s so far (gives up after " + GiveUpSeconds.ToString("F0") +
                " s)");
        }

        if (Time.time < _next)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Update:34", 2d))
                {
                    ModLog.Every("TrollArrival.Update:34", 2d,
                        $"TrollArrival.Update: returns (line 34) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        _next = Time.time + CheckSeconds;
        if (_player == null || _ai == null)
        {
            ModLog.Verbose("TrollArrival: " + TrollTaming.Tag(this) + " lost its player / AI - done");
            Destroy(this);
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Update:42", 2d))
                {
                    ModLog.Every("TrollArrival.Update:42", 2d,
                        $"TrollArrival.Update: returns (line 42) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        float d = Vector3.Distance(transform.position, _player.transform.position);
        bool late = Time.time - _start > GiveUpSeconds;
        if (d > ArriveMetres && !late)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Update:49", 2d))
                {
                    ModLog.Every("TrollArrival.Update:49", 2d,
                        $"TrollArrival.Update: returns (line 49) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        TrollTaming.StopFollow(_ai);
        _ai.SetPatrolPoint();
        ModLog.Info("TrollArrival: " + TrollTaming.Tag(this) +
                    (late
                        ? " gave up walking after " + GiveUpSeconds + " s"
                        : " arrived (" + d.ToString("F1") + " m)") + " - stays and waits for orders");
        if (!late && _player == Player.m_localPlayer)
        {
            Notify.Show(Loc.T("stevethetroll_troll_waits", Shown()), Notify.Kind.Good);
        }

        Destroy(this);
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
                    Vector3.Distance(troll.transform.position, player.transform.position).ToString("F1") + " m)");
        {
            TrollArrival begin = a;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Begin:82", 2d))
            {
                ModLog.Every("TrollArrival.Begin:82", 2d, $"TrollArrival.Begin: returns {begin} (line 82)");
            }

            return begin;
        }
    }

    private string Shown()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Shown", 2d))
        {
            ModLog.Every("TrollArrival.Shown", 2d, $"TrollArrival.Shown: entered (tick {Environment.TickCount})");
        }

        {
            string shownName = TrollTaming.ShownName(this);
            if (RuleLog.IsOn() && ModLog.IsDue("TrollArrival.Shown:88", 2d))
            {
                ModLog.Every("TrollArrival.Shown:88", 2d, $"TrollArrival.Shown: returns {shownName} (line 88)");
            }

            return shownName;
        }
    }
}
