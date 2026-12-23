// TripRules.cs - What an emptied troll does about the place where it farmed (FarmHomeTrip.ResumeAtSpot)

using System;
using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>What an emptied troll does about the place where it farmed (FarmHomeTrip.ResumeAtSpot).</summary>
internal enum ResumeDecision
{
    Walk,
    NoSpot,
    TooClose,
    OutsideLeash
}

/// <summary>
///     2026-11-09 (agent24): the decisions of a home trip as PURE functions, so the game code and the tests ask the
///     same question and a property test can try every combination. Unity-free (unit tests link this file).
/// </summary>
internal static class TripRules
{
    /// User 2026-10-31: a remembered spot closer than this to the troll (after unloading) is not worth the walk.
    internal const float SpotMinMetres = 40f;

    /// D-106: a full troll empties its backpack once it is this close (flat metres) to its depot - it never has to
    /// reach the depot itself.
    internal const float UnloadMetres = 10f;

    /// 2026-11-10 (a26rep2 ledge-forced-medium-down, 3 of 5 repeats: the depot was built exactly at the ledge walk's
    /// goal, the walk stopped 1.9 m short at the depot's wall and ran into its 40 s timeout while the troll stood
    /// inside the unload range): the troll is close enough to unload. Recovery must not hold the troll back from here.
    /// Expected outcome: true at `flatMetres` &lt;= UnloadMetres.
    internal static bool InUnloadRange(float flatMetres)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripRules.InUnloadRange(flatMetres={flatMetres})");
        }

        bool inUnloadRange = flatMetres <= UnloadMetres;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripRules.InUnloadRange: returns {inUnloadRange}");
        }

        return inUnloadRange;
    }

    /// What to do with the remembered spot after an unload. `awayMetres` = flat distance troll -> spot, `farmAllowed` =
    /// the hub's farm leash lets the troll farm at the spot (HubRules.FarmAllowed). Order matters and is part of the
    /// contract: no spot, then too close, then the leash. Expected outcome: exactly one decision.
    internal static ResumeDecision Resume(bool spotKnown, float awayMetres, bool farmAllowed)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"TripRules.Resume(spotKnown={spotKnown}, awayMetres={awayMetres}, farmAllowed={farmAllowed})");
        }

        if (!spotKnown)
        {
            const ResumeDecision noSpot = ResumeDecision.NoSpot;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripRules.Resume: returns {noSpot}");
            }

            return noSpot;
        }

        if (awayMetres < SpotMinMetres)
        {
            const ResumeDecision tooClose = ResumeDecision.TooClose;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripRules.Resume: returns {tooClose}");
            }

            return tooClose;
        }

        ResumeDecision resume = farmAllowed ? ResumeDecision.Walk : ResumeDecision.OutsideLeash;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripRules.Resume: returns {resume}");
        }

        return resume;
    }

    /// The journal event name of a decision.
    internal static string EventOf(ResumeDecision d)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripRules.EventOf(d={d})");
        }

        string eventOf = d == ResumeDecision.Walk ? TripGrammar.SpotWalk : TripGrammar.SpotSkipped;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripRules.EventOf: returns {eventOf}");
        }

        return eventOf;
    }
}

/// <summary>
///     The legal order of the trip events in <see cref="TrollJournal" /> (a small state machine). Phases: 0 idle, 1
///     full, 2 walking to the depot, 3 unloaded (a decision is due), 4 walking to the spot. A decision may only follow
///     an unload, a spot outcome only a spot walk, an unload only a depot walk. "Full" may restart from any phase (an
///     order ends a trip silently); a depot walk may also start from idle (SetupUnload after a logout never says
///     "full"). "SpotRemembered" is free. Used by the lab hooks (is the order of this troll's trip legal?) and
///     property-tested.
/// </summary>
internal static class TripGrammar
{
    private const int PhaseSpot = 3;
    private const int PhaseUnload = 2;
    private const int PhaseDone = 4;

    // what the player reads, by phase
    private static readonly string[] PhaseNames =
    {
        "idle", "full", "walking to the depot", "unloaded (decision due)", "walking to the spot"
    };

    private static readonly string[] SpotEnds = { SpotArrived, SpotGaveUp, SpotCancelled, SpotSource };

    // event -> the phases it may come in (null = any) and the phase after it
    private static readonly Dictionary<string, (int[] From, int To)> Steps = new()
    {
        { Full, (null, 1) },
        { DepotWalk, (new[] { 0, 1 }, PhaseUnload) },
        { Unloaded, (new[] { PhaseUnload }, PhaseSpot) },
        { SpotWalk, (new[] { PhaseSpot }, PhaseDone) },
        { SpotSkipped, (new[] { PhaseSpot }, 0) },
        { TripDone, (new[] { PhaseSpot }, 0) },
        { SpotArrived, (new[] { PhaseDone }, 0) },
        { SpotGaveUp, (new[] { PhaseDone }, 0) },
        { SpotCancelled, (new[] { PhaseDone }, 0) },
        { SpotSource, (new[] { PhaseDone }, 0) }
    };

    internal const string Full = "Full",
        DepotWalk = "DepotWalk",
        Unloaded = "Unloaded",
        SpotWalk = "SpotWalk",
        SpotSkipped = "SpotSkipped",
        TripDone = "TripDone",
        SpotArrived = "SpotArrived",
        SpotGaveUp = "SpotGaveUp",
        SpotCancelled = "SpotCancelled",
        SpotSource = "SpotSource",
        SpotRemembered = "SpotRemembered";

    /// Is this sequence of event names a legal trip history? `why` names the first illegal event. Expected outcome:
    /// true for a legal (or empty, or unfinished) history.
    internal static bool Valid(IList<string> events, out string why)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripGrammar.Valid(events={events})");
        }

        int phase = 0;
        for (int i = 0; i < events.Count; i++)
        {
            string e = events[i];
            int next = Next(phase, e);
            if (next < 0)
            {
                why = "event " + (i + 1) + " '" + e + "' after phase " + PhaseName(phase) + " is not allowed";
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Valid: returns false - inputs (events={events})");
                }

                return false;
            }

            phase = e == SpotRemembered ? phase : next;
        }

        why = "";
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripGrammar.Valid: returns true - inputs (events={events})");
        }

        return true;
    }

    /// The phase after `e` from `phase`, -1 when not allowed.
    internal static int Next(int phase, string e)
    {
        int next = -1;
        if (e == SpotRemembered)
        {
            next = phase;
        }
        else if (Steps.TryGetValue(e ?? "", out (int[] From, int To) step) &&
                 (step.From == null || Array.IndexOf(step.From, phase) >= 0))
        {
            next = step.To;
        }
        else
        {
            // not allowed in this phase
        }

        return RuleLog.Decision("TripRules.Next", next);
    }

    internal static string PhaseName(int phase)
    {
        bool known = phase >= 0 && phase < PhaseNames.Length;
        return RuleLog.Decision("TripRules.PhaseName", PhaseNames[known ? phase : PhaseNames.Length - 1]);
    }

    /// The newest decision after an unload: "SpotWalk", "SpotSkipped" or "TripDone" ("" = none yet).
    internal static string LastDecision(IList<string> events)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripGrammar.LastDecision(events={events})");
        }

        for (int i = events.Count - 1; i >= 0; i--)
        {
            if (events[i] == SpotWalk || events[i] == SpotSkipped || events[i] == TripDone)
            {
                string lastDecision = events[i];
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.LastDecision: returns {lastDecision}");
                }

                return lastDecision;
            }
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripGrammar.LastDecision: returns \"\" - inputs (events={events})");
        }

        return "";
    }

    /// How the newest spot walk ended: "SpotArrived", "SpotGaveUp", "SpotCancelled", "SpotSource" ("" = not ended, or
    /// no walk).
    internal static string LastSpotEnd(IList<string> events)
    {
        string last = "";
        for (int i = events.Count - 1; i >= 0 && last.Length == 0; i--)
        {
            if (events[i] == SpotWalk || Array.IndexOf(SpotEnds, events[i]) >= 0)
            {
                last = events[i];
            }
        }

        return RuleLog.Decision("TripRules.LastSpotEnd", last == SpotWalk ? "" : last);
    }
}
