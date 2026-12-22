using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using SteveTheTroll.Bootstrap;
using SteveTheTroll.Core;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Hubs.Infrastructure;

/// <summary>
///     D-135: the Troll Hub sign editor (SignMenuView of the Unity project) in a KydlCore window. Opened with E on the
///     sign or with the pen in the Troll Hub tab (F6). Escape / X / Cancel close it without saving. While it is open
///     the sign shows the not-yet-saved look.
/// </summary>
internal sealed class HubSignMenu : ISignMenuHost
{
    private const string WindowId = "hubsign", LockName = "HubSignMenu";

    private readonly HubSign
        _sign; // null while the hub is not loaded (F6 pen from far away): no preview on the sign then

    private readonly ZDO _zdo;
    private SignMenuView _view;
    private KyWindow _window;

    private HubSignMenu(HubSign sign, ZDO zdo)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.HubSignMenu", 2d))
        {
            ModLog.Every("HubSignMenu.HubSignMenu", 2d, $"HubSignMenu.HubSignMenu(sign={sign}, zdo={zdo})");
        }

        _sign = sign;
        _zdo = zdo;
    }

    private static HubSignMenu _open { get; set; }

    internal static bool IsOpen => _open != null;

    private static string PrefPath => Path.Combine(Paths.ConfigPath, "SteveTheTroll.HubSignStyle.txt");

    public string T(string key, params string[] args)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.T", 2d))
        {
            ModLog.Every("HubSignMenu.T", 2d, $"HubSignMenu.T(key={key})");
        }

        {
            string tResult = Loc.T(key, args);
            if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.T:46", 2d))
            {
                ModLog.Every("HubSignMenu.T:46", 2d, $"HubSignMenu.T: returns {tResult} (line 46)");
            }

            return tResult;
        }
    }

    public IList<string> Fonts => SignFonts.All();
    public int MaxLetters => HubSign.MaxName;

    public void Preview(string name, SignStyle style)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Preview", 2d))
        {
            ModLog.Every("HubSignMenu.Preview", 2d, $"HubSignMenu.Preview(name={name}, style={style})");
        }

        if (_sign != null)
        {
            _sign.Preview(name, style);
        }
    }

    public void Save(string name, SignStyle style)
    {
        if (_sign != null)
        {
            _sign.Save(name, style);
        }
        else if (_zdo != null)
        {
            _zdo.SetOwner(ZDOMan.GetSessionID());
            _zdo.Set(HubRegistry.NameKey, HubSign.Clean(name));
            _zdo.Set(HubRegistry.StyleKey, style.Serialize());
            ModLog.Info("HubSignMenu: saved '" + HubSign.Clean(name) + "' on a hub that is not loaded");
            HubRegistry.All(true);
        }

        Close("saved");
    }

    public void Close(string why)
    {
        if (_window != null)
        {
            _window.Close();
        }
        else
        {
            Closed();
        }

        _window = null;
        ModLog.Verbose("HubSignMenu: closed (" + why + ")");
    }

    public int SavePreferred(SignStyle style)
    {
        try
        {
            File.WriteAllText(PrefPath, style.Serialize());
            {
                int savePreferred = style.Serialize().Length;
                if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.SavePreferred:99", 2d))
                {
                    ModLog.Every("HubSignMenu.SavePreferred:99", 2d,
                        $"HubSignMenu.SavePreferred: returns {savePreferred} (line 99)");
                }

                return savePreferred;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn($"HubSignMenu: could not save the preferred style, {e.GetType().FullName}: {e.Message}");
            return 0;
        }
    }

    public SignStyle LoadPreferred()
    {
        try
        {
            {
                SignStyle loadPreferred =
                    File.Exists(PrefPath) ? SignStyle.Parse(File.ReadAllText(PrefPath).Trim()) : null;
                if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.LoadPreferred:112", 2d))
                {
                    ModLog.Every("HubSignMenu.LoadPreferred:112", 2d,
                        $"HubSignMenu.LoadPreferred: returns {loadPreferred} (line 112)");
                }

                return loadPreferred;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn($"HubSignMenu: could not read the preferred style, {e.GetType().FullName}: {e.Message}");
            return null;
        }
    }

    /// Opens the editor for `sign`. Expected outcome: 1 when open, 0 when the UI is not available.
    internal static int Open(HubSign sign)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Open", 2d))
        {
            ModLog.Every("HubSignMenu.Open", 2d, $"HubSignMenu.Open(sign={sign})");
        }

        if (sign == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Open:127", 2d))
                {
                    ModLog.Every("HubSignMenu.Open:127", 2d,
                        $"HubSignMenu.Open: returns 0 (line 127) - inputs (sign={sign})");
                }

                return 0;
            }
        }

        {
            int show = Show(new HubSignMenu(sign, null), sign.SignName, sign.Style);
            if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Open:130", 2d))
            {
                ModLog.Every("HubSignMenu.Open:130", 2d, $"HubSignMenu.Open: returns {show} (line 130)");
            }

            return show;
        }
    }

    /// The F6 pen: works from anywhere (the sign is used for the preview when its hub is loaded). Expected outcome: 1
    /// when open.
    internal static int Open(HubInfo hub)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Open", 2d))
        {
            ModLog.Every("HubSignMenu.Open", 2d, $"HubSignMenu.Open(hub={hub})");
        }

        if (hub == null || hub.Zdo == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Open:139", 2d))
                {
                    ModLog.Every("HubSignMenu.Open:139", 2d,
                        $"HubSignMenu.Open: returns 0 (line 139) - inputs (hub={hub})");
                }

                return 0;
            }
        }

        var sign = HubSign.Of(hub.Owner, hub.Number);
        var style = SignStyle.Parse(hub.Zdo.GetString(HubRegistry.StyleKey));
        {
            int show = Show(new HubSignMenu(sign, hub.Zdo), hub.Name, style);
            if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Open:144", 2d))
            {
                ModLog.Every("HubSignMenu.Open:144", 2d, $"HubSignMenu.Open: returns {show} (line 144)");
            }

            return show;
        }
    }

    private static int Show(HubSignMenu m, string name, SignStyle style)
    {
        if (_open != null)
        {
            _open.Close("another sign opened");
        }

        m._view = new SignMenuView(m, name, style);
        m._window = KyUi.Open(Plugin.ModGuid, WindowId, m._view.Window, () => m.Closed());
        if (m._window == null)
        {
            ModLog.Warn($"HubSignMenu: the window could not be opened (tick {Environment.TickCount})");
            return 0;
        }

        _open = m;
        UiInputLock.Hold(LockName);
        {
            if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Show:164", 2d))
            {
                ModLog.Every("HubSignMenu.Show:164", 2d,
                    $"HubSignMenu.Show: returns 1 (line 164) - inputs (m={m}, name={name}, style={style})");
            }

            return 1;
        }
    }

    /// Plugin.Update: Escape closes, so does the sign being gone.
    internal static void Tick()
    {
        if (_open != null && ModLog.IsDue("HubSignMenu.status", 10d))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HubSignMenu.status", 10d,
                    $"HubSignMenu: the sign menu is open (tick {Environment.TickCount})");
            }
        }

        HubSignMenu m = _open;
        if (m == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Tick:178", 2d))
                {
                    ModLog.Every("HubSignMenu.Tick:178", 2d,
                        $"HubSignMenu.Tick: returns (line 178) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        if (m._sign == null && m._zdo == null)
        {
            m.Close("the hub is gone");
        }
        else if (ZInput.GetKeyDown(KeyCode.Escape))
        {
            m.Close("Escape");
        }
        else if (ZInput.IsGamepadActive() && ZInput.GetButtonDown("JoyButtonB"))
        {
            m.Close("gamepad B");
        }
    }

    private void Closed()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("HubSignMenu.Closed", 2d))
        {
            ModLog.Every("HubSignMenu.Closed", 2d, $"HubSignMenu.Closed: entered (tick {Environment.TickCount})");
        }

        if (_sign != null)
        {
            _sign.EndPreview();
        }

        if (_open == this)
        {
            _open = null;
            UiInputLock.Release(LockName);
        }
    }
}
