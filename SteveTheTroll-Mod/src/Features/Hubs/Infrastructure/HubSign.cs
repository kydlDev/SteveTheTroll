using System.Collections.Generic;
using System.Text;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Ui;
using TMPro;
using UnityEngine;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135 (user: "a new sign like the one in WaterAndPools, without the font size change"): the sign on a Troll Hub.
///     Name and look (SignStyle) are
///     stored in the HUB's ZDO (HubRegistry.NameKey / StyleKey), so every player sees the same. Font size is fixed
///     (ModSettings.HubSignFontSize, 50),
///     the name stays on one horizontal line (no wrapping); the sign has one fixed size sized for MaxName letters, whatever name is written.
///     Only the hub's owner edits it.
/// </summary>
internal class HubSign : MonoBehaviour, Hoverable, Interactable
{
    internal const int MaxName = 20;
    // the line the board is sized for: MaxName letters of mixed width (wide and average ones), the same for every name
    private static readonly string ReferenceLine = new string('M', MaxName / 2) + new string('n', MaxName - MaxName / 2);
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
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Awake", 2d)) ModLog.Every("HubSign.Awake", 2d, $"HubSign.Awake: entered (tick {System.Environment.TickCount})");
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
            { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Awake:66", 2d)) ModLog.Every("HubSign.Awake:66", 2d, $"HubSign.Awake: returns (line 66) (tick {System.Environment.TickCount})"); return; } // the build ghost: no ZDO
        }

        Loaded.Add(this);
        Refresh();
        InvokeRepeating(nameof(Refresh), 1f, 1f);
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubSign.OnDestroy: entered (tick {System.Environment.TickCount})");
        Loaded.Remove(this);
    }

    public string GetHoverName()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverName", 2d)) ModLog.Every("HubSign.GetHoverName", 2d, $"HubSign.GetHoverName: entered (tick {System.Environment.TickCount})");
        { var returnedAt83 = Loc.T("stevethetroll_hub_piece"); if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverName:83", 2d)) ModLog.Every("HubSign.GetHoverName:83", 2d, $"HubSign.GetHoverName: returns {returnedAt83} (line 83)"); return returnedAt83; }
    }

    public float GetHoverOffset()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubSign.GetHoverOffset: entered (tick {System.Environment.TickCount})");
        { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverOffset:89", 2d)) ModLog.Every("HubSign.GetHoverOffset:89", 2d, $"HubSign.GetHoverOffset: returns 0f (line 89) (tick {System.Environment.TickCount})"); return 0f; }
    }

    public string GetHoverText()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"HubSign.GetHoverText: entered (tick {System.Environment.TickCount})");
        string text = "\"" + SignName + "\"";
        text += Mine ? "\n[<color=yellow><b>$KEY_Use</b></color>] " + Loc.T("stevethetroll_hub_hover_edit") : "";
        { var returnedAt97 = Localization.instance != null ? Localization.instance.Localize(text) : text; if (RuleLog.IsOn() && ModLog.IsDue("HubSign.GetHoverText:97", 2d)) ModLog.Every("HubSign.GetHoverText:97", 2d, $"HubSign.GetHoverText: returns {returnedAt97} (line 97)"); return returnedAt97; }
    }

    public bool Interact(Humanoid user, bool hold, bool alt)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Interact", 2d)) ModLog.Every("HubSign.Interact", 2d, $"HubSign.Interact(user={user}, hold={hold}, alt={alt})");
        if (hold || !ModSettings.On || !Mine)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Interact:105", 2d)) ModLog.Every("HubSign.Interact:105", 2d, $"HubSign.Interact: returns false (line 105) - inputs (user={user}, hold={hold}, alt={alt})"); return false; }
        }

        { var returnedAt108 = HubSignMenu.Open(this) == 1; if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Interact:108", 2d)) ModLog.Every("HubSign.Interact:108", 2d, $"HubSign.Interact: returns {returnedAt108} (line 108)"); return returnedAt108; }
    }

    public bool UseItem(Humanoid user, ItemDrop.ItemData item)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.UseItem", 2d)) ModLog.Every("HubSign.UseItem", 2d, $"HubSign.UseItem(user={user}, item={item})");
        { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.UseItem:114", 2d)) ModLog.Every("HubSign.UseItem:114", 2d, $"HubSign.UseItem: returns false (line 114) - inputs (user={user}, item={item})"); return false; }
    }

    private void Refresh()
    {
        if (_nview == null || !_nview.IsValid())
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Refresh:121", 2d)) ModLog.Every("HubSign.Refresh:121", 2d, $"HubSign.Refresh: returns (line 121) (tick {System.Environment.TickCount})"); return; }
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
            { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Refresh:134", 2d)) ModLog.Every("HubSign.Refresh:134", 2d, $"HubSign.Refresh: returns (line 134) (tick {System.Environment.TickCount})"); return; }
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
            { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Draw:156", 2d)) ModLog.Every("HubSign.Draw:156", 2d, $"HubSign.Draw: returns (line 156) - inputs (name={name}, style={style})"); return; }
        }

        string how = SignFonts.Apply(_text, style, _defFont, ModSettings.HubSignFontSize.Value);
        // user 2026-11-27 (the sign and its text grew with the number of letters): the sign and the letters have ONE size, whatever is written. The board is sized once per look
        // (font, bold, italic ...) for a reference line of MaxName letters, never from the name itself; a short name just sits centred on the same board
        _text.text = style.Render(ReferenceLine, SignFonts.EmojiFont);
        _text.ForceMeshUpdate();
        float need = _text.preferredWidth, have = _text.rectTransform.rect.width;
        float k = have > 0.001f ? Mathf.Clamp(need / (have * 0.95f), 1f, 40f) : 1f;
        transform.localScale = _baseScale * k;
        _text.text = style.Render(name, SignFonts.EmojiFont);
        _text.ForceMeshUpdate();
        ModLog.Verbose("HubSign: drawn '" + name + "' (" + how + "), reference line " + need.ToString("0.0") + " of " +
                       have.ToString("0.0") + " -> sign x" + k.ToString("0.00") + " (the same for every name), this name " + _text.preferredWidth.ToString("0.0"));
    }

    internal void Preview(string name, SignStyle style)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Preview", 2d)) ModLog.Every("HubSign.Preview", 2d, $"HubSign.Preview(name={name}, style={style})");
        _previewName = name;
        _previewStyle = style.Clone();
        Draw(_previewName, _previewStyle);
    }

    internal void EndPreview()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.EndPreview", 2d)) ModLog.Every("HubSign.EndPreview", 2d, $"HubSign.EndPreview: entered (tick {System.Environment.TickCount})");
        if (_previewStyle == null)
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.EndPreview:183", 2d)) ModLog.Every("HubSign.EndPreview:183", 2d, $"HubSign.EndPreview: returns (line 183) (tick {System.Environment.TickCount})"); return; }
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
            ModLog.Warn($"HubSign: save refused, the hub has no network object (tick {System.Environment.TickCount})");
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
        ModLog.Info("HubSign: saved '" + name + "' for hub " + Number + " at " + transform.position.ToString("0.0"));
        return SignName;
    }

    internal static string Clean(string name)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Clean", 2d)) ModLog.Every("HubSign.Clean", 2d, $"HubSign.Clean(name={name})");
        if (string.IsNullOrEmpty(name))
        {
            { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Clean:218", 2d)) ModLog.Every("HubSign.Clean:218", 2d, $"HubSign.Clean: returns \"\" (line 218) - inputs (name={name})"); return ""; }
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

        { var returnedAt236 = string.Concat(letters); if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Clean:236", 2d)) ModLog.Every("HubSign.Clean:236", 2d, $"HubSign.Clean: returns {returnedAt236} (line 236)"); return returnedAt236; }
    }

    /// The loaded sign of hub (owner, number), or null (the hub is not near).
    internal static HubSign Of(long owner, int number)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Of", 2d)) ModLog.Every("HubSign.Of", 2d, $"HubSign.Of(owner={owner}, number={number})");
        foreach (HubSign s in Loaded)
        {
            if (s != null && s.OwnerId == owner && s.Number == number)
            {
                { var returnedAt247 = s; if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Of:247", 2d)) ModLog.Every("HubSign.Of:247", 2d, $"HubSign.Of: returns {returnedAt247} (line 247)"); return returnedAt247; }
            }
        }

        { if (RuleLog.IsOn() && ModLog.IsDue("HubSign.Of:251", 2d)) ModLog.Every("HubSign.Of:251", 2d, $"HubSign.Of: returns null (line 251) - inputs (owner={owner}, number={number})"); return null; }
    }
}
