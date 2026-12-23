// RideRecovery.cs - T-213 relog recovery (user 2026-11-06; built 2026-11-17 - before, the mount file was ...

using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     T-213 relog recovery (user 2026-11-06; built 2026-11-17 - before, the mount file was written on every mount but
///     never read): when the game closed while the player rode a troll, the troll kept "ridden by this player" in its
///     ZDO (another player could not mount it) and nobody sent it back. After a login this reads the mount file, waits
///     until that troll is loaded, frees it (RideSession.Release: marker cleared, follow order dropped, so TrollIdle
///     sends it back to work from its hub) and empties the file. The DECISION is RideRules.OnLogin
///     (game-free, unit-tested);
///     this class only reads the game and acts.
/// </summary>
internal static class RideRecovery
{
    private const double WaitLogSeconds = 60d;

    private static Player _player;
    private static float _next;

    /// The troll id still waiting to be freed ("" = none). Read by the TestLab hooks.
    internal static string Pending { get; private set; } = "";

    /// What the last step did (TestLab hooks, diagnosis): "", "waiting", "released", "other rider", "new ride".
    internal static string Last { get; private set; } = "";

    /// Plugin.Update, once a second. Expected outcome: the step taken this time ("" = nothing to do).
    internal static string Tick()
    {
        string result = "";
        if (Time.time >= _next && ModSettings.On)
        {
            _next = Time.time + 1f;
            Player p = Player.m_localPlayer;
            if (p != _player)
            {
                Login(p);
            }

            if (p != null && Pending.Length > 0)
            {
                result = Recover(p);
            }
        }

        if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.Tick:57", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideRecovery.Tick:57", RuleLog.StatusSeconds,
                $"RideRecovery.Tick: returns {result} (tick {Environment.TickCount})");
        }

        return result;
    }

    // A new local player: reads its mount file (a ride the game closed during).
    private static void Login(Player p)
    {
        _player = p;
        Pending = p != null ? StoredTroll(p.GetPlayerID()) : "";
        if (Pending.Length > 0)
        {
            ModLog.Info(
                $"RideRecovery: login of {p.GetPlayerName()} with a mount file for troll {Pending} (the game " +
                $"closed during a ride) - it is freed once it is loaded");
        }

        if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.Login:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideRecovery.Login:0", RuleLog.StatusSeconds, $"RideRecovery.Login: pending '{Pending}' - inputs (p={p})");
        }
    }

    // Frees the troll of the mount file once it is loaded. Expected outcome: the applied step (text).
    private static string Recover(Player p)
    {
        long me = p.GetPlayerID();
        bool newRide = RideSession.Troll != null;
        Character troll = newRide ? null : TrollRegistry.FindLoaded(Pending);
        LoginRecovery step = RideRules.OnLogin(true, newRide, troll != null,
            troll != null ? RideSession.RiderOf(troll) : 0L, me);
        string apply = Apply(step, troll, me);
        if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.Recover:92", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideRecovery.Recover:92", RuleLog.StatusSeconds, $"RideRecovery.Recover: returns {apply}");
        }

        return apply;
    }

    private static string Apply(LoginRecovery step, Character troll, long me)
    {
        switch (step)
        {
            case LoginRecovery.WaitForTroll:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("RideRecoveryWait", WaitLogSeconds,
                        $"RideRecovery: troll {Pending} is not loaded yet (its zone is far away) - still waiting");
                }

                Last = "waiting";
                string apply = Last;
                if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.Apply:110", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("RideRecovery.Apply:110", RuleLog.StatusSeconds, $"RideRecovery.Apply: returns {apply}");
                }

                return apply;
            }
            case LoginRecovery.YieldToNewRide:
                ModLog.Info(
                    $"RideRecovery: a new ride started before troll {Pending} was loaded - the new ride owns the " +
                    $"mount file now (kept)");
                return Done("new ride", step);
            case LoginRecovery.LeaveToOtherRider:
                ModLog.Info(
                    $"RideRecovery: troll {Pending} is ridden by another player now - only the mount file is emptied");
                return Done("other rider", step);
            case LoginRecovery.ReleaseTroll:
            {
                bool freed = RideSession.Release(troll, me);
                TrollIdle.ResumeNow("troll freed after a relog during a ride");
                string applyResult = Done(freed ? "released" : "release failed", step);
                if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.Apply:131", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("RideRecovery.Apply:131", RuleLog.StatusSeconds, $"RideRecovery.Apply: returns {applyResult}");
                }

                return applyResult;
            }
            default:
            {
                string done = Done("", step);
                if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.Apply:141", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("RideRecovery.Apply:141", RuleLog.StatusSeconds, $"RideRecovery.Apply: returns {done}");
                }

                return done;
            }
        }
    }

    private static string Done(string what, LoginRecovery step)
    {
        bool cleared = RideRules.EmptiesMountFile(step) && RideSession.ClearMountFile();
        ModLog.Verbose($"RideRecovery: {(what.Length > 0 ? what : "nothing stored")}, mount file emptied {cleared}");
        Pending = "";
        Last = what;
        string done = what;
        if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.Done:159", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideRecovery.Done:159", RuleLog.StatusSeconds, $"RideRecovery.Done: returns {done}");
        }

        return done;
    }

    /// The troll id the mount file stores for this player, "" for none (another player's line, damage, empty).
    private static string StoredTroll(long playerId)
    {
        if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.StoredTroll", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideRecovery.StoredTroll", RuleLog.StatusSeconds, $"RideRecovery.StoredTroll(playerId={playerId})");
        }

        string troll;
        string storedTroll = MountFile.TryRead(RideSession.ReadMountFile(), playerId, out troll) ? troll : "";
        if (RuleLog.IsOn() && RuleLog.Due("RideRecovery.StoredTroll:180", RuleLog.StatusSeconds))
        {
            RuleLog.Every("RideRecovery.StoredTroll:180", RuleLog.StatusSeconds,
                $"RideRecovery.StoredTroll: returns {storedTroll}");
        }

        return storedTroll;
    }
}
