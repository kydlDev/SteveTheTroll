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
    private static TMP_Text _timed;
    private static float _timedUntil;

    private static string Colour(Kind k)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour", 2d))
        {
            ModLog.Every("Notify.Colour", 2d, $"Notify.Colour(k={k})");
        }

        switch (k)
        {
            case Kind.Good:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour:24", 2d))
                {
                    ModLog.Every("Notify.Colour:24", 2d,
                        $"Notify.Colour: returns \"#9BE07A\" (line 24) - inputs (k={k})");
                }

                return "#9BE07A";
            }
            case Kind.Warn:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour:25", 2d))
                {
                    ModLog.Every("Notify.Colour:25", 2d,
                        $"Notify.Colour: returns \"#FFB347\" (line 25) - inputs (k={k})");
                }

                return "#FFB347";
            }
            case Kind.Bad:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour:26", 2d))
                {
                    ModLog.Every("Notify.Colour:26", 2d,
                        $"Notify.Colour: returns \"#FF6B6B\" (line 26) - inputs (k={k})");
                }

                return "#FF6B6B";
            }
            case Kind.Farm:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour:27", 2d))
                {
                    ModLog.Every("Notify.Colour:27", 2d,
                        $"Notify.Colour: returns \"#C9A227\" (line 27) - inputs (k={k})");
                }

                return "#C9A227";
            }
            case Kind.Attack:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour:28", 2d))
                {
                    ModLog.Every("Notify.Colour:28", 2d,
                        $"Notify.Colour: returns \"#FF4040\" (line 28) - inputs (k={k})");
                }

                return "#FF4040";
            }
            case Kind.Death:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour:29", 2d))
                {
                    ModLog.Every("Notify.Colour:29", 2d,
                        $"Notify.Colour: returns \"#5AA9FF\" (line 29) - inputs (k={k})");
                }

                return "#5AA9FF";
            }
            default:
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Colour:30", 2d))
                {
                    ModLog.Every("Notify.Colour:30", 2d,
                        $"Notify.Colour: returns \"#E8E0D0\" (line 30) - inputs (k={k})");
                }

                return "#E8E0D0";
            }
        }
    }

    /// The text with the kind's colour (rich text, MessageHud shows it).
    internal static string Paint(string text, Kind kind)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Notify.Paint", 2d))
        {
            ModLog.Every("Notify.Paint", 2d, $"Notify.Paint(text={text}, kind={kind})");
        }

        {
            string paint = "<color=" + Colour(kind) + ">" + text + "</color>";
            if (RuleLog.IsOn() && ModLog.IsDue("Notify.Paint:38", 2d))
            {
                ModLog.Every("Notify.Paint:38", 2d, $"Notify.Paint: returns {paint} (line 38)");
            }

            return paint;
        }
    }

    /// Expected outcome: returns whether a local player got the message.
    internal static bool Show(string text, Kind kind)
    {
        Player p = Player.m_localPlayer;
        ModLog.Verbose("Notify: [" + kind + "] " + text + (p == null ? " (no local player - not shown)" : ""));
        if (p == null)
        {
            {
                bool show = p != null;
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Show:48", 2d))
                {
                    ModLog.Every("Notify.Show:48", 2d, $"Notify.Show: returns {show} (line 48)");
                }

                return show;
            }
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

        {
            bool showResult = p != null;
            if (RuleLog.IsOn() && ModLog.IsDue("Notify.Show:61", 2d))
            {
                ModLog.Every("Notify.Show:61", 2d, $"Notify.Show: returns {showResult} (line 61)");
            }

            return showResult;
        }
    }

    /// D-058: the big message in the middle of the screen (MessageHud Center, 150 % size, on top of the game view), for
    /// the first troll a player ever tames. Expected outcome: returns whether a local player got it.
    internal static bool Big(string text, Kind kind)
    {
        Player p = Player.m_localPlayer;
        ModLog.Verbose("Notify: BIG [" + kind + "] " + text + (p == null ? " (no local player - not shown)" : ""));
        if (p == null)
        {
            {
                bool bigResult = p != null;
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Big:72", 2d))
                {
                    ModLog.Every("Notify.Big:72", 2d, $"Notify.Big: returns {bigResult} (line 72)");
                }

                return bigResult;
            }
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

        {
            bool bigValue = p != null;
            if (RuleLog.IsOn() && ModLog.IsDue("Notify.Big:85", 2d))
            {
                ModLog.Every("Notify.Big:85", 2d, $"Notify.Big: returns {bigValue} (line 85)");
            }

            return bigValue;
        }
    }

    /// D-159: a message in `kind`'s colour at the top of the screen that stays exactly `seconds` (a clone of the
    /// MessageHud's centre text, hidden by Tick). Expected outcome: returns whether it was shown.
    internal static bool Timed(string text, Kind kind, float seconds)
    {
        MessageHud hud = MessageHud.instance;
        ModLog.Verbose("Notify: TIMED " + seconds.ToString("0.#") + " s [" + kind + "] " + text);
        if (hud == null || hud.m_messageText == null || Player.m_localPlayer == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("Notify.Timed:96", 2d))
                {
                    ModLog.Every("Notify.Timed:96", 2d,
                        $"Notify.Timed: returns false (line 96) - inputs (text={text}, kind={kind}, " +
                        $"seconds={seconds})");
                }

                return false;
            }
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
            rt.anchoredPosition = new Vector2(0f, -170f);
            _timed.alignment = TextAlignmentOptions.Top;
            _timed.textWrappingMode = TextWrappingModes.Normal;
            _timed.overflowMode = TextOverflowModes.Overflow;
            _timed.richText = true;
        }

        _timed.text = Paint(text, kind);
        _timed.gameObject.SetActive(true);
        _timedUntil = Time.time + seconds;
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Notify.Timed:120", 2d))
            {
                ModLog.Every("Notify.Timed:120", 2d,
                    $"Notify.Timed: returns true (line 120) - inputs (text={text}, kind={kind}, seconds={seconds})");
            }

            return true;
        }
    }

    /// Hides the timed message when its time is up (called every frame by HubSpeed.Tick).
    internal static void TickTimed()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("Notify.TickTimed", 2d))
        {
            ModLog.Every("Notify.TickTimed", 2d, $"Notify.TickTimed: entered (tick {Environment.TickCount})");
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
