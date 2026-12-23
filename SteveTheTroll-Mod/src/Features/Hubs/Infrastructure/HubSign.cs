// HubSign.cs - D-135 (user: "a new sign like the one in WaterAndPools, without the font size ...

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Ui;
using TMPro;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135 (user: "a new sign like the one in WaterAndPools, without the font size change"): the sign on a Troll Hub.
///     Name and look (SignStyle) are stored in the HUB's ZDO (HubRegistry.NameKey / StyleKey), so every player sees the
///     same. Font size is fixed (ModSettings.HubSignFontSize, 50), the name stays on one horizontal line (no wrapping);
///     the sign has one fixed size sized for MaxName letters, whatever name is written. Only the hub's owner edits it.
/// </summary>
internal class HubSign : MonoBehaviour, Hoverable, Interactable
{
    internal const int MaxName = 20;

    // the line the board is sized for: MaxName letters of mixed width (wide and average ones), the same for every name
    private static readonly string
        ReferenceLine = new string('M', MaxName / 2) + new string('n', MaxName - MaxName / 2);

    internal static readonly List<HubSign> Loaded = new();
    private Vector3 _baseScale = Vector3.one;
    private TMP_FontAsset _defFont;
    private float _drawnSize;
    private uint _lastRev = uint.MaxValue;

    private ZNetView _nview;
    private string _previewName;
    private SignStyle _previewStyle;
    private TMP_Text _text;

    internal string SignName { get; private set; } = "";
    internal SignStyle Style { get; private set; } = new();

    private long OwnerId =>
        _nview != null && _nview.GetZDO() != null ? _nview.GetZDO().GetLong(HubRegistry.OwnerKey) : 0L;

    internal int Number =>
        _nview != null && _nview.GetZDO() != null ? _nview.GetZDO().GetInt(HubRegistry.NumberKey) : 0;

    internal bool Mine
    {
        get
        {
            Player p = Player.m_localPlayer;
            return p != null && OwnerId == p.GetPlayerID();
        }
    }

    private void Awake()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Awake", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Awake", RuleLog.StatusSeconds, $"HubSign.Awake: entered (tick {Environment.TickCount})");
        }

        _nview = GetComponentInParent<ZNetView>();
        _text = GetComponentInChildren<TMP_Text>(true);
        _baseScale = transform.localScale;
        if (_text != null)
        {
            _defFont = _text.font;
            _text.richText = true;
        }

        if (_nview == null || _nview.GetZDO() == null)
        {
            // the build ghost: no ZDO
            if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Awake:66", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubSign.Awake:66", RuleLog.StatusSeconds,
                    $"HubSign.Awake: returns (tick {Environment.TickCount})");
            }

            return;
        }

        Loaded.Add(this);
        Refresh();
        InvokeRepeating(nameof(Refresh), 1f, 1f);
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubSign.OnDestroy: entered (tick {Environment.TickCount})");
        }

        Loaded.Remove(this);
    }

    public string GetHoverName()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverName", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.GetHoverName", RuleLog.StatusSeconds, $"HubSign.GetHoverName: entered (tick {Environment.TickCount})");
        }

        string getHoverName = Loc.T("stevethetroll_hub_piece");
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverName:83", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.GetHoverName:83", RuleLog.StatusSeconds, $"HubSign.GetHoverName: returns {getHoverName}");
        }

        return getHoverName;
    }

    public float GetHoverOffset()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubSign.GetHoverOffset: entered (tick {Environment.TickCount})");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverOffset:89", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.GetHoverOffset:89", RuleLog.StatusSeconds,
                $"HubSign.GetHoverOffset: returns 0f (tick {Environment.TickCount})");
        }

        return 0f;
    }

    public string GetHoverText()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HubSign.GetHoverText: entered (tick {Environment.TickCount})");
        }

        string text = "\"" + SignName + "\"";
        text += Mine ? "\n[<color=yellow><b>$KEY_Use</b></color>] " + Loc.T("stevethetroll_hub_hover_edit") : "";
        string getHoverText = Localization.instance != null ? Localization.instance.Localize(text) : text;
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverText:97", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.GetHoverText:97", RuleLog.StatusSeconds, $"HubSign.GetHoverText: returns {getHoverText}");
        }

        return getHoverText;
    }

    public bool Interact(Humanoid user, bool hold, bool alt)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Interact", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Interact", RuleLog.StatusSeconds, $"HubSign.Interact(user={user}, hold={hold}, alt={alt})");
        }

        if (hold || !ModSettings.On || !Mine)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Interact:105", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubSign.Interact:105", RuleLog.StatusSeconds,
                    $"HubSign.Interact: returns false - inputs (user={user}, hold={hold}, alt={alt})");
            }

            return false;
        }

        bool interact = HubSignMenu.Open(this) == 1;
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Interact:108", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Interact:108", RuleLog.StatusSeconds, $"HubSign.Interact: returns {interact}");
        }

        return interact;
    }

    public bool UseItem(Humanoid user, ItemDrop.ItemData item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.UseItem", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.UseItem", RuleLog.StatusSeconds, $"HubSign.UseItem(user={user}, item={item})");
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.UseItem:114", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.UseItem:114", RuleLog.StatusSeconds,
                $"HubSign.UseItem: returns false - inputs (user={user}, item={item})");
        }

        return false;
    }

    private void Refresh()
    {
        if (_nview == null || !_nview.IsValid())
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Refresh:121", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubSign.Refresh:121", RuleLog.StatusSeconds,
                    $"HubSign.Refresh: returns (tick {Environment.TickCount})");
            }

            return;
        }

        ZDO zdo = _nview.GetZDO();
        // F7 (Tunables): a new font size redraws the sign
        if (!Mathf.Approximately(_drawnSize, ModSettings.HubSignFontSize.Value))
        {
            _drawnSize = ModSettings.HubSignFontSize.Value;
            _lastRev = uint.MaxValue;
        }

        if (zdo.DataRevision == _lastRev)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Refresh:134", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubSign.Refresh:134", RuleLog.StatusSeconds,
                    $"HubSign.Refresh: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _lastRev = zdo.DataRevision;
        SignName = HubRegistry.NameOf(zdo, Number);
        var problems = new List<string>();
        Style = SignStyle.Parse(zdo.GetString(HubRegistry.StyleKey), problems);
        if (problems.Count > 0)
        {
            ModLog.VerboseWarn("HubSign '" + SignName + "': style read with problems: " + string.Join("; ", problems));
        }

        if (_previewStyle == null)
        {
            Draw(SignName, Style);
        }
    }

    private void Draw(string name, SignStyle style)
    {
        if (_text == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Draw:156", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubSign.Draw:156", RuleLog.StatusSeconds,
                    $"HubSign.Draw: returns - inputs (name={name}, style={style})");
            }

            return;
        }

        string how = SignFonts.Apply(_text, style, _defFont, ModSettings.HubSignFontSize.Value);
        // user 2026-11-27 (the sign and its text grew with the number of letters): the sign and the letters have ONE
        // size, whatever is written. The board is sized once per look (font, bold, italic ...) for a reference line of
        // MaxName letters, never from the name itself; a short name just sits centred on the same board
        _text.text = style.Render(ReferenceLine, SignFonts.EmojiFont);
        _text.ForceMeshUpdate();
        float need = _text.preferredWidth;
        float have = _text.rectTransform.rect.width;
        float k = have > 0.001f ? Mathf.Clamp(need / (have * 0.95f), 1f, 40f) : 1f;
        transform.localScale = _baseScale * k;
        _text.text = style.Render(name, SignFonts.EmojiFont);
        _text.ForceMeshUpdate();
        ModLog.Verbose("HubSign: drawn '" + name + "' (" + how + "), reference line " + need.ToString("0.0", CultureInfo.InvariantCulture) + " of " +
                       have.ToString("0.0", CultureInfo.InvariantCulture) + " -> sign x" + k.ToString("0.00", CultureInfo.InvariantCulture) +
                       " (the same for every name), this name " + _text.preferredWidth.ToString("0.0", CultureInfo.InvariantCulture));
    }

    internal void Preview(string name, SignStyle style)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Preview", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Preview", RuleLog.StatusSeconds, $"HubSign.Preview(name={name}, style={style})");
        }

        _previewName = name;
        _previewStyle = style.Clone();
        Draw(_previewName, _previewStyle);
    }

    internal void EndPreview()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.EndPreview", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.EndPreview", RuleLog.StatusSeconds, $"HubSign.EndPreview: entered (tick {Environment.TickCount})");
        }

        if (_previewStyle == null)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSign.EndPreview:183", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubSign.EndPreview:183", RuleLog.StatusSeconds,
                    $"HubSign.EndPreview: returns (tick {Environment.TickCount})");
            }

            return;
        }

        _previewName = null;
        _previewStyle = null;
        Draw(SignName, Style);
    }

    /// Saves name + style into the hub (everyone sees it). Expected outcome: the stored name.
    internal string Save(string name, SignStyle style)
    {
        name = Clean(name);
        if (_nview == null || !_nview.IsValid())
        {
            ModLog.Warn($"HubSign: save refused, the hub has no network object (tick {Environment.TickCount})");
            return SignName;
        }

        _nview.ClaimOwnership();
        ZDO zdo = _nview.GetZDO();
        zdo.Set(HubRegistry.NameKey, name);
        zdo.Set(HubRegistry.StyleKey, style.Serialize());
        _previewName = null;
        _previewStyle = null;
        _lastRev = uint.MaxValue;
        Refresh();
        ModLog.Info("HubSign: saved '" + name + "' for hub " + Number + " at " + transform.position.ToString("0.0", CultureInfo.InvariantCulture));
        return SignName;
    }

    internal static string Clean(string name)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Clean", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Clean", RuleLog.StatusSeconds, $"HubSign.Clean(name={name})");
        }

        if (string.IsNullOrEmpty(name))
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Clean:218", RuleLog.StatusSeconds))
            {
                ModLog.Every("HubSign.Clean:218", RuleLog.StatusSeconds,
                    $"HubSign.Clean: returns \"\" - inputs (name={name})");
            }

            return "";
        }

        var sb = new StringBuilder();
        foreach (char ch in name)
        {
            if (!char.IsControl(ch))
            {
                sb.Append(ch);
            }
        }

        List<string> letters = SignStyle.SplitLetters(sb.ToString().Trim());
        if (letters.Count > MaxName)
        {
            letters.RemoveRange(MaxName, letters.Count - MaxName);
        }

        string concat = string.Concat(letters);
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Clean:236", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Clean:236", RuleLog.StatusSeconds, $"HubSign.Clean: returns {concat}");
        }

        return concat;
    }

    /// The loaded sign of hub (owner, number), or null (the hub is not near).
    internal static HubSign Of(long owner, int number)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Of", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Of", RuleLog.StatusSeconds, $"HubSign.Of(owner={owner}, number={number})");
        }

        foreach (HubSign s in Loaded)
        {
            if (s != null && s.OwnerId == owner && s.Number == number)
            {
                HubSign ofResult = s;
                if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Of:247", RuleLog.StatusSeconds))
                {
                    ModLog.Every("HubSign.Of:247", RuleLog.StatusSeconds, $"HubSign.Of: returns {ofResult}");
                }

                return ofResult;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Of:251", RuleLog.StatusSeconds))
        {
            ModLog.Every("HubSign.Of:251", RuleLog.StatusSeconds,
                $"HubSign.Of: returns null - inputs (owner={owner}, number={number})");
        }

        return null;
    }
}
