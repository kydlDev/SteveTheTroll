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
    /// Expected outcome: true at `flatMetres` <
    /// =
    /// UnloadMetres.
    internal static bool InUnloadRange(float flatMetres)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripRules.InUnloadRange(flatMetres={flatMetres})");
        }

        {
            bool inUnloadRange = flatMetres <= UnloadMetres;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripRules.InUnloadRange: returns {inUnloadRange} (line 32)");
            }

            return inUnloadRange;
        }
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
            {
                ResumeDecision noSpot = ResumeDecision.NoSpot;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripRules.Resume: returns {noSpot} (line 42)");
                }

                return noSpot;
            }
        }

        if (awayMetres < SpotMinMetres)
        {
            {
                ResumeDecision tooClose = ResumeDecision.TooClose;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripRules.Resume: returns {tooClose} (line 47)");
                }

                return tooClose;
            }
        }

        {
            ResumeDecision resume = farmAllowed ? ResumeDecision.Walk : ResumeDecision.OutsideLeash;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripRules.Resume: returns {resume} (line 50)");
            }

            return resume;
        }
    }

    /// The journal event name of a decision.
    internal static string EventOf(ResumeDecision d)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripRules.EventOf(d={d})");
        }

        {
            string eventOf = d == ResumeDecision.Walk ? TripGrammar.SpotWalk : TripGrammar.SpotSkipped;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripRules.EventOf: returns {eventOf} (line 57)");
            }

            return eventOf;
        }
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
                {
                    if (RuleLog.IsOn())
                    {
                        RuleLog.Verbose($"TripGrammar.Valid: returns false (line 92) - inputs (events={events})");
                    }

                    return false;
                }
            }

            phase = e == SpotRemembered ? phase : next;
        }

        why = "";
        {
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripGrammar.Valid: returns true (line 99) - inputs (events={events})");
            }

            return true;
        }
    }

    /// The phase after `e` from `phase`, -1 when not allowed.
    internal static int Next(int phase, string e)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripGrammar.Next(phase={phase}, e={e})");
        }

        switch (e)
        {
            case SpotRemembered:
            {
                int nextResult = phase;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns {nextResult} (line 109)");
                }

                return nextResult;
            }
            case Full:
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns 1 (line 111) - inputs (phase={phase}, e={e})");
                }

                return 1;
            }
            case DepotWalk:
            {
                int nextValue = phase == 0 || phase == 1 ? 2 : -1;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns {nextValue} (line 113)");
                }

                return nextValue;
            }
            case Unloaded:
            {
                int next2 = phase == 2 ? 3 : -1;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns {next2} (line 115)");
                }

                return next2;
            }
            case SpotWalk:
            {
                int next3 = phase == 3 ? 4 : -1;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns {next3} (line 117)");
                }

                return next3;
            }
            case SpotSkipped:
            case TripDone:
            {
                int next4 = phase == 3 ? 0 : -1;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns {next4} (line 120)");
                }

                return next4;
            }
            case SpotArrived:
            case SpotGaveUp:
            case SpotCancelled:
            case SpotSource:
            {
                int next5 = phase == 4 ? 0 : -1;
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns {next5} (line 125)");
                }

                return next5;
            }
            default:
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.Next: returns -1 (line 127) - inputs (phase={phase}, e={e})");
                }

                return -1;
            }
        }
    }

    internal static string PhaseName(int phase)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripGrammar.PhaseName(phase={phase})");
        }

        switch (phase)
        {
            case 0:
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.PhaseName: returns \"idle\" (line 137) - inputs (phase={phase})");
                }

                return "idle";
            }
            case 1:
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"TripGrammar.PhaseName: returns \"full\" (line 139) - inputs (phase={phase})");
                }

                return "full";
            }
            case 2:
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"TripGrammar.PhaseName: returns \"walking to the depot\" (line 141) - inputs (phase={phase})");
                }

                return "walking to the depot";
            }
            case 3:
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"TripGrammar.PhaseName: returns \"unloaded (decision due)\" (line 143) - inputs " +
                        $"(phase={phase})");
                }

                return "unloaded (decision due)";
            }
            default:
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose(
                        $"TripGrammar.PhaseName: returns \"walking to the spot\" (line 145) - inputs (phase={phase})");
                }

                return "walking to the spot";
            }
        }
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
                {
                    string lastDecision = events[i];
                    if (RuleLog.IsOn())
                    {
                        RuleLog.Verbose($"TripGrammar.LastDecision: returns {lastDecision} (line 157)");
                    }

                    return lastDecision;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripGrammar.LastDecision: returns \"\" (line 161) - inputs (events={events})");
            }

            return "";
        }
    }

    /// How the newest spot walk ended: "SpotArrived", "SpotGaveUp", "SpotCancelled", "SpotSource" ("" = not ended, or
    /// no walk).
    internal static string LastSpotEnd(IList<string> events)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TripGrammar.LastSpotEnd(events={events})");
        }

        for (int i = events.Count - 1; i >= 0; i--)
        {
            string e = events[i];
            if (e == SpotArrived || e == SpotGaveUp || e == SpotCancelled || e == SpotSource)
            {
                {
                    string lastSpotEnd = e;
                    if (RuleLog.IsOn())
                    {
                        RuleLog.Verbose($"TripGrammar.LastSpotEnd: returns {lastSpotEnd} (line 173)");
                    }

                    return lastSpotEnd;
                }
            }

            if (e == SpotWalk)
            {
                {
                    if (RuleLog.IsOn())
                    {
                        RuleLog.Verbose($"TripGrammar.LastSpotEnd: returns \"\" (line 178) - inputs (events={events})");
                    }

                    return "";
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TripGrammar.LastSpotEnd: returns \"\" (line 182) - inputs (events={events})");
            }

            return "";
        }
    }
}
