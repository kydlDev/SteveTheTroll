using System;
using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>
///     2026-11-09 (agent24, full12 + the spot-return history): tests that POLL a state (travelling, backpack = 0,
///     unloading) miss anything that comes and goes between two looks - the troll unloads 1 s after it is full, a
///     pickup puts one item back 15 ms after the delivery. A trip is a sequence of EVENTS, so it is recorded as one:
///     per troll (ZDO id) an ordered, bounded list of what happened (Full, DepotWalk, Unloaded, SpotWalk / SpotSkipped
///     / TripDone, SpotArrived / SpotGaveUp / SpotCancelled / SpotSource). Read by the test hooks (a test waits for an
///     event or checks the order with <see cref="TripGrammar" />) and by the debug log; nothing in the game logic
///     depends on it. Memory: at most MaxPerTroll small entries for MaxTrolls trolls. Unity-free on purpose (unit tests
///     link this file); callers pass the time.
/// </summary>
internal static class TrollJournal
{
    internal const int MaxPerTroll = 64, MaxTrolls = 128;

    private static readonly Dictionary<string, List<Item>> ByTroll = new();
    private static int _seq;

    /// Records one event. An empty key (a troll without a ZDO) records nothing. Expected outcome: the sequence number
    /// of the event, 0 when nothing was recorded.
    internal static int Add(string key, float time, string name, string detail = "")
    {
        if (RuleLog.Due("Item.Add", 2d))
        {
            RuleLog.Every("Item.Add", 2d, $"Item.Add(key={key}, time={time}, name={name}, detail={detail})");
        }

        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(name))
        {
            {
                if (RuleLog.Due("Item.Add:34", 2d))
                {
                    RuleLog.Every("Item.Add:34", 2d,
                        $"Item.Add: returns 0 (line 34) - inputs (key={key}, time={time}, name={name}, " +
                        $"detail={detail})");
                }

                return 0;
            }
        }

        List<Item> list;
        if (!ByTroll.TryGetValue(key, out list))
        {
            if (ByTroll.Count >= MaxTrolls)
            {
                ByTroll.Clear(); // diagnostics only: starting over beats growing
            }

            list = new List<Item>();
            ByTroll[key] = list;
        }

        if (list.Count >= MaxPerTroll)
        {
            list.RemoveAt(0);
        }

        _seq++;
        list.Add(new Item { Seq = _seq, Time = time, Name = name, Detail = detail ?? "" });
        {
            int add = _seq;
            if (RuleLog.Due("Item.Add:56", 2d))
            {
                RuleLog.Every("Item.Add:56", 2d, $"Item.Add: returns {add} (line 56)");
            }

            return add;
        }
    }

    /// The event names of one troll, oldest first (empty list for an unknown troll).
    internal static List<string> Names(string key)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Item.Names(key={key})");
        }

        var names = new List<string>();
        List<Item> list;
        if (key != null && ByTroll.TryGetValue(key, out list))
        {
            foreach (Item i in list)
            {
                names.Add(i.Name);
            }
        }

        {
            List<string> namesResult = names;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"Item.Names: returns {namesResult} (line 73)");
            }

            return namesResult;
        }
    }

    /// How many events with this name the troll has.
    internal static int Count(string key, string name)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Item.Count(key={key}, name={name})");
        }

        int n = 0;
        List<Item> list;
        if (key != null && ByTroll.TryGetValue(key, out list))
        {
            foreach (Item i in list)
            {
                if (i.Name == name)
                {
                    n++;
                }
            }
        }

        {
            int count = n;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"Item.Count: returns {count} (line 93)");
            }

            return count;
        }
    }

    /// The newest event of one troll ("" name when there is none).
    internal static Item Last(string key)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Item.Last(key={key})");
        }

        List<Item> list;
        if (key != null && ByTroll.TryGetValue(key, out list) && list.Count > 0)
        {
            {
                Item last = list[list.Count - 1];
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"Item.Last: returns {last} (line 103)");
                }

                return last;
            }
        }

        {
            var lastResult = new Item { Name = "", Detail = "" };
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"Item.Last: returns {lastResult} (line 106)");
            }

            return lastResult;
        }
    }

    /// Detail of the newest event with this name ("" when none).
    internal static string DetailOf(string key, string name)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Item.DetailOf(key={key}, name={name})");
        }

        List<Item> list;
        if (key != null && ByTroll.TryGetValue(key, out list))
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Name == name)
                {
                    {
                        string detailOf = list[i].Detail;
                        if (RuleLog.IsOn())
                        {
                            RuleLog.Verbose($"Item.DetailOf: returns {detailOf} (line 120)");
                        }

                        return detailOf;
                    }
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"Item.DetailOf: returns \"\" (line 125) - inputs (key={key}, name={name})");
            }

            return "";
        }
    }

    /// One line per event for a log or a failing hook: "Full | DepotWalk (12.0 m) | Unloaded (96 moved, 0 left)".
    internal static string Text(string key)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Item.Text(key={key})");
        }

        List<Item> list;
        if (key == null || !ByTroll.TryGetValue(key, out list) || list.Count == 0)
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Verbose($"Item.Text: returns \"(no events)\" (line 135) - inputs (key={key})");
                }

                return "(no events)";
            }
        }

        var parts = new List<string>();
        foreach (Item i in list)
        {
            parts.Add(i.Name + (i.Detail.Length > 0 ? " (" + i.Detail + ")" : ""));
        }

        {
            string join = string.Join(" | ", parts.ToArray());
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"Item.Text: returns {join} (line 144)");
            }

            return join;
        }
    }

    /// Forgets everything (stt.reset). Expected outcome: 0.
    internal static int Clear()
    {
        if (RuleLog.Due("Item.Clear", 2d))
        {
            RuleLog.Every("Item.Clear", 2d, $"Item.Clear: entered (tick {Environment.TickCount})");
        }

        ByTroll.Clear();
        _seq = 0;
        {
            int count = ByTroll.Count;
            if (RuleLog.Due("Item.Clear:153", 2d))
            {
                RuleLog.Every("Item.Clear:153", 2d, $"Item.Clear: returns {count} (line 153)");
            }

            return count;
        }
    }

    internal struct Item
    {
        internal int Seq;
        internal float Time;
        internal string Name, Detail;
    }
}
