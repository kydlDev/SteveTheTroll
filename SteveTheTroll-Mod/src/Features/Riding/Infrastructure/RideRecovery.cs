using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Features.Riding.Domain;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Riding.Infrastructure;

/// <summary>
///     T-213 relog recovery (user 2026-11-06; built 2026-11-17 - before, the mount file was written on every mount but never read): when the game
///     closed while the player rode a troll, the troll kept "ridden by this player" in its ZDO (another player could not mount it) and nobody sent it
///     back. After a login this reads the mount file, waits until that troll is loaded, frees it (RideSession.Release: marker cleared, follow order
///     dropped, so TrollIdle sends it back to work from its hub) and empties the file. The DECISION is RideRules.OnLogin (game-free, unit-tested);
///     this class only reads the game and acts.
/// </summary>
internal static class RideRecovery
{
    private static Player _player;
    private static string _pending = "";
    private static float _next;

    /// The troll id still waiting to be freed ("" = none). Read by the TestLab hooks.
    internal static string Pending => _pending;

    /// What the last step did (TestLab hooks, diagnosis): "", "waiting", "released", "other rider", "new ride".
    internal static string Last { get; private set; } = "";

    /// Plugin.Update, once a second. Expected outcome: the step taken this time ("" = nothing to do).
    internal static string Tick()
    {
        if (Time.time < _next || !ModSettings.On)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.Tick:35", 2d)) ModLog.Every("RideRecovery.Tick:35", 2d, $"RideRecovery.Tick: returns \"\" (line 35) (tick {System.Environment.TickCount})"); return ""; }
        }

        _next = Time.time + 1f;
        Player p = Player.m_localPlayer;
        if (p != _player)
        {
            _player = p;
            _pending = p != null ? StoredTroll(p.GetPlayerID()) : "";
            if (_pending.Length > 0)
            {
                ModLog.Info($"RideRecovery: login of {p.GetPlayerName()} with a mount file for troll {_pending} (the game closed during a ride) - it is freed once it is loaded");
            }
        }

        if (p == null || _pending.Length == 0)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.Tick:52", 2d)) ModLog.Every("RideRecovery.Tick:52", 2d, $"RideRecovery.Tick: returns \"\" (line 52) (tick {System.Environment.TickCount})"); return ""; }
        }

        long me = p.GetPlayerID();
        bool newRide = RideSession.Troll != null;
        Character troll = newRide ? null : TrollRegistry.FindLoaded(_pending);
        LoginRecovery step = RideRules.OnLogin(true, newRide, troll != null, troll != null ? RideSession.RiderOf(troll) : 0L, me);
        { var returnedAt59 = Apply(step, troll, me); if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.Tick:59", 2d)) ModLog.Every("RideRecovery.Tick:59", 2d, $"RideRecovery.Tick: returns {returnedAt59} (line 59)"); return returnedAt59; }
    }

    private static string Apply(LoginRecovery step, Character troll, long me)
    {
        switch (step)
        {
            case LoginRecovery.WaitForTroll:
                ModLog.Every("RideRecoveryWait", 60d, $"RideRecovery: troll {_pending} is not loaded yet (its zone is far away) - still waiting");
                Last = "waiting";
                { var returnedAt69 = Last; if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.Apply:69", 2d)) ModLog.Every("RideRecovery.Apply:69", 2d, $"RideRecovery.Apply: returns {returnedAt69} (line 69)"); return returnedAt69; }
            case LoginRecovery.YieldToNewRide:
                ModLog.Info($"RideRecovery: a new ride started before troll {_pending} was loaded - the new ride owns the mount file now (kept)");
                return Done("new ride", step);
            case LoginRecovery.LeaveToOtherRider:
                ModLog.Info($"RideRecovery: troll {_pending} is ridden by another player now - only the mount file is emptied");
                return Done("other rider", step);
            case LoginRecovery.ReleaseTroll:
                bool freed = RideSession.Release(troll, me);
                TrollIdle.ResumeNow("troll freed after a relog during a ride");
                { var returnedAt79 = Done(freed ? "released" : "release failed", step); if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.Apply:79", 2d)) ModLog.Every("RideRecovery.Apply:79", 2d, $"RideRecovery.Apply: returns {returnedAt79} (line 79)"); return returnedAt79; }
            default:
                { var returnedAt81 = Done("", step); if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.Apply:81", 2d)) ModLog.Every("RideRecovery.Apply:81", 2d, $"RideRecovery.Apply: returns {returnedAt81} (line 81)"); return returnedAt81; }
        }
    }

    private static string Done(string what, LoginRecovery step)
    {
        bool cleared = RideRules.EmptiesMountFile(step) && RideSession.ClearMountFile();
        ModLog.Verbose($"RideRecovery: {(what.Length > 0 ? what : "nothing stored")}, mount file emptied {cleared}");
        _pending = "";
        Last = what;
        { var returnedAt91 = what; if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.Done:91", 2d)) ModLog.Every("RideRecovery.Done:91", 2d, $"RideRecovery.Done: returns {returnedAt91} (line 91)"); return returnedAt91; }
    }

    /// The troll id the mount file stores for this player, "" for none (another player's line, damage, empty).
    private static string StoredTroll(long playerId)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.StoredTroll", 2d)) ModLog.Every("RideRecovery.StoredTroll", 2d, $"RideRecovery.StoredTroll(playerId={playerId})");
        string troll;
        { var returnedAt99 = MountFile.TryRead(RideSession.ReadMountFile(), playerId, out troll) ? troll : ""; if (RuleLog.IsOn() && ModLog.IsDue("RideRecovery.StoredTroll:99", 2d)) ModLog.Every("RideRecovery.StoredTroll:99", 2d, $"RideRecovery.StoredTroll: returns {returnedAt99} (line 99)"); return returnedAt99; }
    }
}
