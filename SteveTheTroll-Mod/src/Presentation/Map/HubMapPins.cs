// HubMapPins.cs - 2026-11-06 (user: "add a map marker for the hub, the word HUB, even the hub's icon; ...

using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Integrations.Unity;
using UnityEngine;

namespace SteveTheTroll.Presentation.Map;

/// <summary>
///     2026-11-06 (user: "add a map marker for the hub, the word HUB, even the hub's icon; all hubs get an icon;
///     players cannot remove hub pins; a pin goes only when the hub is removed"): one map pin per Troll Hub that the
///     registry knows (every owner's), with the hub's own plaque icon (the word HUB) and its name. The pins are not
///     saved with the map (made again every session). A player cannot remove one: the game's RemovePin is refused for
///     them (HubsPatches), and a pin that was lost anyway is made again at the next refresh.
/// </summary>
internal static class HubMapPins
{
    private const int CheckedArgument = 4;
    private const int SaveArgument = 3;
    private const int NameArgument = 2;

    private const float RefreshSeconds = 2f;
    private static readonly Dictionary<string, Minimap.PinData> Pins = new();
    private static readonly MethodInfo AddPinMethod = AccessTools.Method(typeof(Minimap), "AddPin");
    private static readonly FieldInfo PinsField = AccessTools.Field(typeof(Minimap), "m_pins");
    private static Minimap _map;
    private static Sprite _icon;
    private static bool _iconLooked;
    private static float _next;

    /// True while this class removes a pin itself (the hub is gone); the patch lets that one through.
    internal static bool Removing { get; set; }

    /// Is this pin a hub pin (the patch refuses the player's removal)? Expected outcome: true for a pin made here.
    internal static bool IsHubPin(Minimap.PinData pin)
    {
        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.IsHubPin", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.IsHubPin", RuleLog.StatusSeconds, $"HubMapPins.IsHubPin(pin={pin})");
        }

        bool isHubPin = pin != null && Pins.ContainsValue(pin);
        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.IsHubPin:50", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.IsHubPin:50", RuleLog.StatusSeconds, $"HubMapPins.IsHubPin: returns {isHubPin}");
        }

        return isHubPin;
    }

    /// Plugin.Update. Expected outcome: how many hub pins exist after this refresh (-1 = nothing done this frame).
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
            }

            result = map == null || Player.m_localPlayer == null || !ModSettings.On ? 0 : Refresh(map);
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.Tick:76", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.Tick:76", RuleLog.StatusSeconds,
                $"HubMapPins.Tick: returns {result} (tick {Environment.TickCount})");
        }

        return result;
    }

    // One pin per hub; the pins of hubs that are gone are removed. Returns the number of pins.
    private static int Refresh(Minimap map)
    {
        Sprite icon = Icon();
        var alive = new HashSet<string>();
        foreach (HubInfo h in HubRegistry.All())
        {
            alive.Add(SyncHub(map, h, icon));
        }

        var gone = new List<string>();
        foreach (KeyValuePair<string, Minimap.PinData> kv in Pins)
        {
            if (!alive.Contains(kv.Key))
            {
                gone.Add(kv.Key);
            }
        }

        foreach (string key in gone)
        {
            Removing = true;
            try
            {
                map.RemovePin(Pins[key]);
            }
            finally
            {
                Removing = false;
            }

            Pins.Remove(key);
            ModLog.Info("HubMapPins: the hub of pin " + key + " is gone - its pin is removed");
        }

        int count = Pins.Count;
        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.Refresh:120", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.Refresh:120", RuleLog.StatusSeconds,
                $"HubMapPins.Refresh: returns {count} - inputs (map={map})");
        }

        return count;
    }

    // The pin of one hub: made when it is not on the map (any more), else moved and renamed. Returns the pin's key.
    private static string SyncHub(Minimap map, HubInfo h, Sprite icon)
    {
        string key = h.Zdo != null ? h.Zdo.m_uid.ToString() : h.Number + "@" + h.Pos.ToString("F0", CultureInfo.InvariantCulture);
        string label = h.Name;
        Minimap.PinData pin;
        bool known = Pins.TryGetValue(key, out pin) && pin != null;
        List<Minimap.PinData> onMap = PinsField != null ? PinsField.GetValue(map) as List<Minimap.PinData> : null;
        if (known && onMap != null && !onMap.Contains(pin))
        {
            known = false; // the pin was taken off the map some other way: made again
            Pins.Remove(key);
        }

        if (known)
        {
            pin.m_pos = h.Pos;
            pin.m_name = label;
        }
        else
        {
            NewPin(map, h, key, icon);
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.SyncHub:152", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.SyncHub:152", RuleLog.StatusSeconds,
                $"HubMapPins.SyncHub: returns {key} - inputs (h={h})");
        }

        return key;
    }

    // Puts a pin for the hub on the map (when the map takes it) and remembers it.
    private static void NewPin(Minimap map, HubInfo h, string key, Sprite icon)
    {
        Minimap.PinData pin = Add(map, h.Pos, h.Name);
        if (pin != null)
        {
            if (icon != null)
            {
                pin.m_icon = icon;
            }

            Pins[key] = pin;
            ModLog.Info("HubMapPins: pin '" + h.Name + "' at " + h.Pos.ToString("F0", CultureInfo.InvariantCulture) + " (icon " + (icon != null) +
                        ")");
        }

        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.NewPin:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.NewPin:0", RuleLog.StatusSeconds, $"HubMapPins.NewPin: done - inputs (h={h}, key={key}, pin={pin})");
        }
    }

    private static Sprite Icon()
    {
        if (_iconLooked)
        {
            Sprite iconResult = _icon;
            if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.Icon:188", RuleLog.StatusSeconds))
            {
                RuleLog.Every("HubMapPins.Icon:188", RuleLog.StatusSeconds, $"HubMapPins.Icon: returns {iconResult}");
            }

            return iconResult;
        }

        _iconLooked = true;
        _icon = EmbeddedImages.Sprite(HubPrefab.IconResource);
        if (_icon == null)
        {
            ModLog.Warn(
                $"HubMapPins: the hub icon is not embedded - the game's pin icon is used " +
                $"(tick {Environment.TickCount})");
        }

        Sprite _iconResult = _icon;
        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.Icon:208", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.Icon:208", RuleLog.StatusSeconds, $"HubMapPins.Icon: returns {_iconResult}");
        }

        return _iconResult;
    }

    private static Minimap.PinData Add(Minimap map, Vector3 pos, string name)
    {
        if (AddPinMethod == null)
        {
            ModLog.Warn($"HubMapPins: Minimap.AddPin not found (tick {Environment.TickCount})");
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
        if (RuleLog.IsOn() && RuleLog.Due("HubMapPins.Add:249", RuleLog.StatusSeconds))
        {
            RuleLog.Every("HubMapPins.Add:249", RuleLog.StatusSeconds, $"HubMapPins.Add: returns {addResult}");
        }

        return addResult;
    }
}
