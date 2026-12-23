// TrollMapPins.cs - D-081 (user: "add icons, of the head piece item, for showing each troll on the map ...

using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Presentation.Map;

/// <summary>
///     D-081 (user: "add icons, of the head piece item, for showing each troll on the map (its last known location)"):
///     one map pin per living own tamed troll from TrollRegistry (live position while loaded, else where it was last
///     seen), with the costume head icon and the troll's name. Pins are not saved with the map (made again every
///     session) and are removed when a troll dies or leaves the list.
/// </summary>
internal static class TrollMapPins
{
    private const int CheckedArgument = 4;
    private const int SaveArgument = 3;
    private const int NameArgument = 2;

    private const string IconName = BundleAssets.CostumeHelmetIcon;
    private const float RefreshSeconds = 2f;
    private static readonly Dictionary<string, Minimap.PinData> Pins = new();
    private static readonly MethodInfo AddPinMethod = AccessTools.Method(typeof(Minimap), "AddPin");
    private static Minimap _map;
    private static Sprite _icon;
    private static bool _iconLooked;
    private static float _next;

    /// Plugin.Update. Expected outcome: how many pins exist after this refresh (-1 = nothing done this frame).
    internal static int Tick()
    {
        int result = -1;
        if (Time.time >= _next)
        {
            _next = Time.time + RefreshSeconds;
            Minimap map = Minimap.instance;
            if (map != _map)
            {
                Pins.Clear();
                _map = map;
            } // a new world / map: the old pins went with the old map

            if (map == null || Player.m_localPlayer == null || !ModSettings.On || !ModSettings.TrollMapPins.Value)
            {
                Clear();
                result = 0;
            }
            else
            {
                result = Refresh(map);
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.Tick:62", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMapPins.Tick:62", RuleLog.StatusSeconds,
                $"TrollMapPins.Tick: returns {result} (tick {Environment.TickCount})");
        }

        return result;
    }

    // One pin per living troll; the pins of dead / gone trolls are removed. Returns the number of pins.
    private static int Refresh(Minimap map)
    {
        Sprite icon = Icon();
        var alive = new HashSet<string>();
        foreach (TrollInfo t in TrollRegistry.Peek())
        {
            if (t.DiedTicks <= 0)
            {
                alive.Add(t.Id);
                SyncTroll(map, t, icon);
            }
        }

        var gone = new List<string>();
        foreach (KeyValuePair<string, Minimap.PinData> kv in Pins)
        {
            if (!alive.Contains(kv.Key))
            {
                gone.Add(kv.Key);
            }
        }

        foreach (string id in gone)
        {
            map.RemovePin(Pins[id]);
            Pins.Remove(id);
            ModLog.Verbose("TrollMapPins: pin of [" + id + "] removed (dead / gone)");
        }

        int count = Pins.Count;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.Refresh:101", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMapPins.Refresh:101", RuleLog.StatusSeconds,
                $"TrollMapPins.Refresh: returns {count} - inputs (map={map})");
        }

        return count;
    }

    // The pin of one living troll: made when it has none, else moved and renamed; a frozen troll's pin stands out.
    private static void SyncTroll(Minimap map, TrollInfo t, Sprite icon)
    {
        var pos = new Vector3(t.X, t.Y, t.Z);
        string label = t.Shown(k => Loc.T(k));
        if (TrollFrozenWatch.IsFrozen(t.Id))
        {
            label = "! " + label + " (" + Loc.T("stevethetroll_stuck_short") +
                    ")"; // item 4: the pin of a frozen troll stands out
        }

        Minimap.PinData pin;
        if (Pins.TryGetValue(t.Id, out pin) && pin != null)
        {
            pin.m_pos = pos;
            pin.m_name = label;
        }
        else
        {
            NewPin(map, t, pos, label, icon);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.SyncTroll:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMapPins.SyncTroll:0", RuleLog.StatusSeconds, $"TrollMapPins.SyncTroll: done - inputs (t={t})");
        }
    }

    // Puts a pin for the troll on the map (when the map takes it) and remembers it.
    private static void NewPin(Minimap map, TrollInfo t, Vector3 pos, string label, Sprite icon)
    {
        Minimap.PinData pin = Add(map, pos, label);
        if (pin != null)
        {
            if (icon != null)
            {
                pin.m_icon = icon;
            }

            Pins[t.Id] = pin;
            ModLog.Verbose("TrollMapPins: pin for " + label + " [" + t.Id + "] at " + pos.ToString("F0", CultureInfo.InvariantCulture) +
                           (t.Loaded ? " (live)" : " (last seen)") + ", icon " + (icon != null));
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.NewPin:0", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMapPins.NewPin:0", RuleLog.StatusSeconds,
                $"TrollMapPins.NewPin: done - inputs (t={t}, pos={pos}, label={label}, pin={pin})");
        }
    }

    private static void Clear()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.Clear", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMapPins.Clear", RuleLog.StatusSeconds, $"TrollMapPins.Clear: entered (tick {Environment.TickCount})");
        }

        if (_map != null)
        {
            foreach (Minimap.PinData p in Pins.Values)
            {
                if (p != null)
                {
                    _map.RemovePin(p);
                }
            }
        }

        Pins.Clear();
    }

    private static Sprite Icon()
    {
        if (_iconLooked)
        {
            Sprite iconResult = _icon;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.Icon:186", RuleLog.StatusSeconds))
            {
                ModLog.Every("TrollMapPins.Icon:186", RuleLog.StatusSeconds, $"TrollMapPins.Icon: returns {iconResult}");
            }

            return iconResult;
        }

        _iconLooked = true;
        _icon = BundleAssets.Load<Sprite>(IconName);
        if (_icon == null)
        {
            ModLog.Warn("TrollMapPins: icon '" + IconName + "' not in the bundle - the game's pin icon is used");
        }

        Sprite _iconResult = _icon;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.Icon:204", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMapPins.Icon:204", RuleLog.StatusSeconds, $"TrollMapPins.Icon: returns {_iconResult}");
        }

        return _iconResult;
    }

    // Minimap.AddPin(pos, type, name, save, isChecked, ownerID, author): the last parameter's type lives in an assembly
    // the mod does not reference, so the call goes through reflection with that parameter's default value.
    private static Minimap.PinData Add(Minimap map, Vector3 pos, string name)
    {
        if (AddPinMethod == null)
        {
            ModLog.Warn($"TrollMapPins: Minimap.AddPin not found (tick {Environment.TickCount})");
            return null;
        }

        ParameterInfo[] ps = AddPinMethod.GetParameters();
        object[] args = new object[ps.Length];
        args[0] = pos;
        args[1] = Minimap.PinType.Icon3;
        args[NameArgument] = name;
        args[SaveArgument] = false;
        args[CheckedArgument] = false;
        for (int i = 5; i < ps.Length; i++)
        {
            object defaultArg = null;
            if (ps[i].ParameterType == typeof(long))
            {
                defaultArg = 0L;
            }
            else if (ps[i].ParameterType.IsValueType)
            {
                defaultArg = Activator.CreateInstance(ps[i].ParameterType);
            }
            else
            {
                // nothing else to do for this case
            }

            args[i] = defaultArg;
        }

        var addResult = AddPinMethod.Invoke(map, args) as Minimap.PinData;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollMapPins.Add:247", RuleLog.StatusSeconds))
        {
            ModLog.Every("TrollMapPins.Add:247", RuleLog.StatusSeconds, $"TrollMapPins.Add: returns {addResult}");
        }

        return addResult;
    }
}
