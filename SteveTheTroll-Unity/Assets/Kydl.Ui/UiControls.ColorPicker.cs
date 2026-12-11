using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

public static partial class UiControls
{
    /// FollowPlayer's colour editor: preview bar, preset swatches, Red / Green / Blue sliders, hex box. `changed` gets
    /// "#RRGGBB".
    public static VisualElement ColorPicker(string hex, Action<string> changed, out Action<string> set)
    {
        changed = UiLog.Wrap(changed);
        var box = new VisualElement();
        box.style.flexShrink = 0;
        Color c = ParsedOrWhite(hex ?? "#FFFFFF");
        var preview = new VisualElement();
        preview.style.height = 26;
        UiKit.Radius(preview, 4);
        UiKit.Borders(preview, 1, UiKit.Border);
        box.Add(preview);

        var pal = new VisualElement();
        pal.style.flexDirection = FlexDirection.Row;
        pal.style.flexWrap = Wrap.Wrap;
        pal.style.flexShrink = 0;
        pal.style.marginTop = 8;
        pal.style.marginBottom = 4;
        box.Add(pal);
        var sliders = new VisualElement();
        sliders.style.flexShrink = 0;
        box.Add(sliders);
        TextField field = null;

        void Apply(bool fromField)
        {
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Apply(fromField={UiLog.Shown(fromField)})");
            }

            string h = $"#{ColorUtility.ToHtmlStringRGB(c)}";
            preview.style.backgroundColor = c;
            // T-65 (user: the Red / Green / Blue sliders did not slide like the spacing one): `field.value = h` inside
            // a drag sends its change event LATER (UI Toolkit queues events sent while one is handled), so the hex box
            // rebuilt the sliders and the slider being dragged was thrown away after the first step.
            // SetValueWithoutNotify sends nothing.
            MirrorHex(field, fromField, h);
            changed?.Invoke(h);
        }

        void RebuildSliders()
        {
            if (UiLog.On)
            {
                UiLog.Verbose("UiControls.RebuildSliders()");
            }

            sliders.Clear();
            sliders.Add(Row("Red", Slider(0, 255, c.r * 255f, "0", v =>
            {
                c.r = v / 255f;
                Apply(false);
            })));
            sliders.Add(Row("Green", Slider(0, 255, c.g * 255f, "0", v =>
            {
                c.g = v / 255f;
                Apply(false);
            })));
            sliders.Add(Row("Blue", Slider(0, 255, c.b * 255f, "0", v =>
            {
                c.b = v / 255f;
                Apply(false);
            })));
        }

        foreach (string p in Palette)
        {
            pal.Add(Swatch(p, pc =>
            {
                c = pc;
                RebuildSliders();
                Apply(false);
            }));
        }

        field = TextField($"#{ColorUtility.ToHtmlStringRGB(c)}", 7, v =>
        {
            Color p;
            if (HexChanged(v, c, out p))
            {
                c = p;
                RebuildSliders();
                Apply(true);
                UiLog.Verbose($"Ui: colour typed {v}, sliders set");
            }
        });
        field.style.width = 130;
        field.style.flexGrow = 0;
        VisualElement hexRow = Row("Hex", field);
        field.style.flexGrow = 0;
        box.Add(hexRow);
        RebuildSliders();
        preview.style.backgroundColor = c;
        set = h =>
        {
            Color p;
            if (ColorUtility.TryParseHtmlString(h, out p))
            {
                c = p;
                RebuildSliders();
                field.SetValueWithoutNotify(h);
                preview.style.backgroundColor = c;
            }
        };
        {
            VisualElement colorPicker = box;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.ColorPicker: returns {UiLog.Shown(colorPicker)} (line 371)");
            }

            return colorPicker;
        }
    }

    private static Color ParsedOrWhite(string hex)
    {
        Color c;
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.ParsedOrWhite({hex})");
        }

        return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.white;
    }

    // the hex box shows the colour the sliders made; a colour typed in it is not written back (T-65)
    private static void MirrorHex(TextField field, bool fromField, string h)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.MirrorHex({h})");
        }

        if (!fromField && field != null)
        {
            field.SetValueWithoutNotify(h);
        }
    }

    // a typed hex that is a usable colour and not the one already shown
    private static bool HexChanged(string v, Color current, out Color p)
    {
        bool changed = HexColor(v, out p) && ColorUtility.ToHtmlStringRGB(p) != ColorUtility.ToHtmlStringRGB(current);
        UiLog.Verbose(
            $"Ui: colour " +
            $"hex {v} {(changed ? "is a new colour" : "is not usable or the current colour, sliders kept")}");
        return changed;
    }

    // six hex digits, with or without the hash
    private static bool HexColor(string v, out Color p)
    {
        p = Color.white;
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.HexColor({v})");
        }

        return v.TrimStart('#').Length == 6 && ColorUtility.TryParseHtmlString(v.StartsWith("#") ? v : $"#{v}", out p);
    }

    private static VisualElement Swatch(string p, Action<Color> pick)
    {
        Color pc;
        ColorUtility.TryParseHtmlString(p, out pc);
        var s = new VisualElement();
        s.style.width = 28;
        s.style.height = 28;
        s.style.marginRight = 6;
        s.style.marginTop = 4;
        s.style.backgroundColor = pc;
        UiKit.Radius(s, 4);
        UiKit.Borders(s, 1, UiKit.Border);
        s.RegisterCallback<PointerEnterEvent>(e => UiKit.Borders(s, 2, UiKit.Gold));
        s.RegisterCallback<PointerLeaveEvent>(e => UiKit.Borders(s, 1, UiKit.Border));
        s.RegisterCallback(Owned<PointerDownEvent>(e => pick(pc)));
        string swatchOwner = UiLog.Owner;
        UiPad.Mark(s, () => UiLog.Within(swatchOwner, () =>
        {
            pick(pc);
            UiLog.Verbose("UiControls.Swatch returns");
            return p;
        }), null, () => $"Colour {p}"); // D-176
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Swatch({p})");
        }

        return s;
    }
}
