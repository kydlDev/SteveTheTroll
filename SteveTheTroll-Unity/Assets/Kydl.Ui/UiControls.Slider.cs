using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

public static partial class UiControls
{
    // --- slider
    // -----------------------------------------------------------------------------------------------------------
    /// A thin slider with a round handle and a number box (type a value, Enter or click elsewhere applies it). `format`
    /// formats the value.
    public static VisualElement Slider(float min, float max, float value, string format, Action<float> changed)
    {
        changed = UiLog.Wrap(changed);
        var box = new VisualElement();
        box.style.flexDirection = FlexDirection.Row;
        box.style.alignItems = Align.Center;
        box.style.flexShrink = 0;
        box.style.minHeight = 34;

        var hit = new VisualElement();
        hit.style.flexGrow = 1;
        hit.style.height = 24;
        hit.style.justifyContent = Justify.Center;
        hit.style.marginRight = 10;
        var track = new VisualElement();
        track.pickingMode = PickingMode.Ignore;
        track.style.height = 6;
        UiKit.Radius(track, 3);
        track.style.backgroundColor = UiKit.Track;
        UiKit.Borders(track, 1, UiKit.Border);
        hit.Add(track);
        var fill = new VisualElement();
        fill.pickingMode = PickingMode.Ignore;
        fill.style.position = Position.Absolute;
        fill.style.left = 0;
        fill.style.top = 0;
        fill.style.bottom = 0;
        fill.style.backgroundColor = UiKit.GoldDim;
        UiKit.Radius(fill, 3);
        track.Add(fill);
        var handle = new VisualElement();
        handle.pickingMode = PickingMode.Ignore;
        handle.style.position = Position.Absolute;
        handle.style.top = 4;
        handle.style.width = 16;
        handle.style.height = 16;
        handle.style.marginLeft = -8;
        UiKit.Radius(handle, 8);
        handle.style.backgroundColor = UiKit.Gold;
        UiKit.Borders(handle, 1, UiKit.OnDark);
        hit.Add(handle);
        box.Add(hit);

        var input = new TextField { maxLength = 8 };
        input.style.width = 80;
        input.style.flexShrink = 0;
        input.style.marginLeft = 0;
        input.style.marginRight = 0;
        input.style.marginTop = 0;
        input.style.marginBottom = 0;
        StyleInput(input, UiKit.SmallSize + 1);
        box.Add(input);

        float v = Mathf.Clamp(value, min, max);
        bool editing = false;

        void Show()
        {
            UiLog.Verbose("UiControls.Show");
            SliderLook(fill, handle, input, min, max, v, editing ? null : v.ToString(format));
        }

        void Set(float nv)
        {
            UiLog.Verbose("UiControls.Set");
            v = Mathf.Clamp(nv, min, max);
            Show();
            changed?.Invoke(v);
        }

        void FromX(float x)
        {
            UiLog.Verbose("UiControls.FromX");
            float w = hit.resolvedStyle.width;
            if (w > 1f)
            {
                Set(Mathf.Lerp(min, max, Mathf.Clamp01(x / w)));
            }
        }

        void Commit()
        {
            UiLog.Verbose("UiControls.Commit");
            CommitTyped(input, () => v, format, Set, Show);
        }

        hit.RegisterCallback<PointerDownEvent>(e =>
        {
            hit.CapturePointer(e.pointerId);
            FromX(e.localPosition.x);
            e.StopPropagation();
        });
        hit.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (hit.HasPointerCapture(e.pointerId))
            {
                FromX(e.localPosition.x);
            }
        });
        hit.RegisterCallback(Owned<PointerUpEvent>(e => ReleaseHit(hit, e.pointerId, v.ToString(format))));
        input.RegisterCallback<FocusInEvent>(e => editing = true);
        input.RegisterCallback(Owned<FocusOutEvent>(e =>
        {
            editing = false;
            Commit();
        }));
        input.RegisterCallback(Owned<KeyDownEvent>(e =>
        {
            if (IsEnter(e.keyCode))
            {
                e.StopPropagation();
                editing = false;
                Commit();
                input.Blur();
            }
        }));
        float step = PadStep(min, max, format);
        string padOwner = UiLog.Owner;
        UiPad.Mark(box, () => input.Focus(), // D-176: A types a value, left / right step it
            d => UiLog.Within(padOwner, () =>
            {
                Set(v + d * step);
                UiLog.Verbose($"Ui: slider set to {v.ToString(format)} (gamepad)");
                return v;
            }),
            () => $"Slider {v.ToString(format)}");
        Show();
        {
            VisualElement sliderResult = box;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Slider: returns {UiLog.Shown(sliderResult)} (line 238)");
            }

            return sliderResult;
        }
    }

    private static bool IsEnter(KeyCode k)
    {
        UiLog.Verbose("UiControls.IsEnter returns");
        return k == KeyCode.Return || k == KeyCode.KeypadEnter;
    }

    private static void SliderLook(VisualElement fill, VisualElement handle, TextField input, float min, float max,
        float v, string text)
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiControls.SliderLook()");
        }

        float t = max > min ? Mathf.InverseLerp(min, max, v) : 0f;
        fill.style.width = Length.Percent(t * 100f);
        handle.style.left = Length.Percent(t * 100f);
        if (text != null)
        {
            input.SetValueWithoutNotify(text);
        }
    }

    // what was typed into the box: a number is taken, anything else is thrown away
    private static void CommitTyped(TextField input, Func<float> now, string format, Action<float> set, Action show)
    {
        float typed;
        string t = (input.value ?? "").Trim().Replace(',', '.');
        if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out typed))
        {
            set(typed);
            UiLog.Verbose($"Ui: slider typed {now().ToString(format)}");
        }
        else
        {
            UiLog.Verbose($"Ui: slider input '{input.value}' is not a number, kept {now().ToString(format)}");
            show();
        }
    }

    private static void ReleaseHit(VisualElement hit, int pointerId, string shown)
    {
        if (hit.HasPointerCapture(pointerId))
        {
            hit.ReleasePointer(pointerId);
            UiLog.Verbose($"Ui: slider set to {shown}");
        }
        else
        {
            UiLog.Verbose("Ui: slider release without capture ignored");
        }
    }

    /// <summary>
    ///     D-176: one gamepad left / right step of a slider: a 20th of its range, at least 1 for a whole-number format
    ///     ("0").
    /// </summary>
    internal static float PadStep(float min, float max, string format)
    {
        float range = Mathf.Abs(max - min), step = range / 20f;
        bool whole = format == "0" || format == "F0" || format == "N0";
        float fine = step > 0f ? step : 1f;
        float result = whole ? Mathf.Max(1f, Mathf.Round(step)) : fine;
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.PadStep(min={min}, max={max}, format={format}): returns {result}");
        }

        return result;
    }
}
