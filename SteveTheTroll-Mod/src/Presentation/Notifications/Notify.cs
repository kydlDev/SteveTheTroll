// Notify.cs - D-047: every message of the mod goes to the LEFT side of the screen (MessageHud ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SteveTheTroll.Presentation.Notifications;

/// <summary>
///     D-047: every message of the mod goes to the LEFT side of the screen (MessageHud TopLeft, normal text), coloured
///     by kind. D-048 (user colours): Farm dark yellow, Attack red, Good green (coming, follow / stay), Death blue;
///     Info white, Warn orange.
/// </summary>
internal static class Notify
{
    private const float BelowTopPixels = 170f;

    private static TMP_Text _timed;
    private static float _timedUntil;

    private static string Colour(Kind k)
    {
        if (RuleLog.IsOn() && RuleLog.Due("Notify.Colour", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.Colour", RuleLog.StatusSeconds, $"Notify.Colour(k={k})");
        }

        string colour;
        switch (k)
        {
            case Kind.Good:
                colour = "#9BE07A";
                break;
            case Kind.Warn:
                colour = "#FFB347";
                break;
            case Kind.Bad:
                colour = "#FF6B6B";
                break;
            case Kind.Farm:
                colour = "#C9A227";
                break;
            case Kind.Attack:
                colour = "#FF4040";
                break;
            case Kind.Death:
                colour = "#5AA9FF";
                break;
            default:
                colour = "#E8E0D0";
                break;
        }

        if (RuleLog.IsOn() && RuleLog.Due("Notify.Colour:58", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.Colour:58", RuleLog.StatusSeconds, $"Notify.Colour: returns {colour} - inputs (k={k})");
        }

        return colour;
    }

    /// The text with the kind's colour (rich text, MessageHud shows it).
    internal static string Paint(string text, Kind kind)
    {
        if (RuleLog.IsOn() && RuleLog.Due("Notify.Paint", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.Paint", RuleLog.StatusSeconds, $"Notify.Paint(text={text}, kind={kind})");
        }

        string paint = "<color=" + Colour(kind) + ">" + text + "</color>";
        if (RuleLog.IsOn() && RuleLog.Due("Notify.Paint:76", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.Paint:76", RuleLog.StatusSeconds, $"Notify.Paint: returns {paint}");
        }

        return paint;
    }

    /// Expected outcome: returns whether a local player got the message.
    internal static bool Show(string text, Kind kind)
    {
        Player p = Player.m_localPlayer;
        ModLog.Verbose("Notify: [" + kind + "] " + text + (p == null ? " (no local player - not shown)" : ""));
        if (p == null)
        {
            bool show = p != null;
            if (RuleLog.IsOn() && RuleLog.Due("Notify.Show:94", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Notify.Show:94", RuleLog.StatusSeconds, $"Notify.Show: returns {show}");
            }

            return show;
        }

        TrollMessages.Passing = true;
        try
        {
            p.Message(MessageHud.MessageType.TopLeft, Paint(text, kind));
        }
        finally
        {
            TrollMessages.Passing = false;
        }

        bool showResult = p != null;
        if (RuleLog.IsOn() && RuleLog.Due("Notify.Show:115", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.Show:115", RuleLog.StatusSeconds, $"Notify.Show: returns {showResult}");
        }

        return showResult;
    }

    /// D-058: the big message in the middle of the screen (MessageHud Center, 150 % size, on top of the game view), for
    /// the first troll a player ever tames. Expected outcome: returns whether a local player got it.
    internal static bool Big(string text, Kind kind)
    {
        Player p = Player.m_localPlayer;
        ModLog.Verbose("Notify: BIG [" + kind + "] " + text + (p == null ? " (no local player - not shown)" : ""));
        if (p == null)
        {
            bool bigResult = p != null;
            if (RuleLog.IsOn() && RuleLog.Due("Notify.Big:134", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Notify.Big:134", RuleLog.StatusSeconds, $"Notify.Big: returns {bigResult}");
            }

            return bigResult;
        }

        TrollMessages.Passing = true;
        try
        {
            p.Message(MessageHud.MessageType.Center, "<size=150%>" + Paint(text, kind) + "</size>");
        }
        finally
        {
            TrollMessages.Passing = false;
        }

        bool bigValue = p != null;
        if (RuleLog.IsOn() && RuleLog.Due("Notify.Big:155", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.Big:155", RuleLog.StatusSeconds, $"Notify.Big: returns {bigValue}");
        }

        return bigValue;
    }

    /// D-159: a message in `kind`'s colour at the top of the screen that stays exactly `seconds` (a clone of the
    /// MessageHud's centre text, hidden by Tick). Expected outcome: returns whether it was shown.
    internal static bool Timed(string text, Kind kind, float seconds)
    {
        MessageHud hud = MessageHud.instance;
        ModLog.Verbose("Notify: TIMED " + seconds.ToString("0.#", CultureInfo.InvariantCulture) + " s [" + kind + "] " + text);
        if (hud == null || hud.m_messageText == null || Player.m_localPlayer == null)
        {
            if (RuleLog.IsOn() && RuleLog.Due("Notify.Timed:175", RuleLog.StatusSeconds))
            {
                RuleLog.Every("Notify.Timed:175", RuleLog.StatusSeconds,
                    $"Notify.Timed: returns false - inputs (text={text}, kind={kind}, " +
                    $"seconds={seconds})");
            }

            return false;
        }

        if (_timed == null)
        {
            // The centre text lives in the full-screen hud root (the left text sits in the TopLeft area and was clipped
            // there).
            TMP_Text src = hud.m_messageCenterText != null ? hud.m_messageCenterText : hud.m_messageText;
            GameObject go = Object.Instantiate(src.gameObject, hud.transform);
            go.name = "STT_TimedMessage";
            _timed = go.GetComponent<TMP_Text>();
            RectTransform rt = _timed.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(1600f, 60f);
            rt.anchoredPosition = new Vector2(0f, -BelowTopPixels);
            _timed.alignment = TextAlignmentOptions.Top;
            _timed.textWrappingMode = TextWrappingModes.Normal;
            _timed.overflowMode = TextOverflowModes.Overflow;
            _timed.richText = true;
        }

        _timed.text = Paint(text, kind);
        _timed.gameObject.SetActive(true);
        _timedUntil = Time.time + seconds;
        if (RuleLog.IsOn() && RuleLog.Due("Notify.Timed:208", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.Timed:208", RuleLog.StatusSeconds,
                $"Notify.Timed: returns true - inputs (text={text}, kind={kind}, seconds={seconds})");
        }

        return true;
    }

    /// Hides the timed message when its time is up (called every frame by HubSpeed.Tick).
    internal static void TickTimed()
    {
        if (RuleLog.IsOn() && RuleLog.Due("Notify.TickTimed", RuleLog.StatusSeconds))
        {
            RuleLog.Every("Notify.TickTimed", RuleLog.StatusSeconds, $"Notify.TickTimed: entered (tick {Environment.TickCount})");
        }

        if (_timed != null && _timed.gameObject.activeSelf && Time.time >= _timedUntil)
        {
            _timed.gameObject.SetActive(false);
        }
    }

    internal enum Kind
    {
        Info,
        Good,
        Warn,
        Bad,
        Farm,
        Attack,
        Death
    }
}
