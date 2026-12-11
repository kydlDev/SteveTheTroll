using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     T-023 / T-58: the controls of the mod's menus in the FollowPlayer look (UiKit): flat buttons (primary = gold),
///     upper-case section titles, pill switches, thin sliders with a round handle and a typed number box, drop-downs,
///     text fields, a colour editor. Plain VisualElements with inline styles (no theme needed). Nothing shrinks
///     (flexShrink 0): the window scrolls instead.
/// </summary>
public static partial class UiControls
{
    // --- button
    // ---------------------------------------------------------------------------------------------------------
    private const float PressDim = 0.35f; // share of black mixed in while the button is pressed (D-048)

    private const long
        PressFeedbackMs = 120; // the dimmed look stays this long after the release, so a quick click is still seen

    // --- drop-down
    // --------------------------------------------------------------------------------------------------------
    private const float ItemHeight = 40f, ListMax = 400f;

    // --- colour
    // -----------------------------------------------------------------------------------------------------------
    private static readonly string[] Palette =
    {
        "#FFFFFF", "#000000", "#E8D5A9", "#FFB85C", "#C0392B", "#E67E22", "#F1C40F", "#2ECC71", "#1ABC9C", "#00FFFF",
        "#3498DB", "#9B59B6", "#FF33FF", "#7F8C8D"
    };

    /// A gold (primary) or dark push button; logs every press. The KydlCore build also dims it while it is pressed and
    /// draws a thin red border while the pointer is over it (D-048).
    public static Button Button(string text, Action onClick, bool primary = false)
    {
        Action click = UiLog.Wrap(() =>
        {
            UiLog.Verbose($"Ui: button '{text}' pressed");
            onClick?.Invoke();
        });
        var b = new Button(click) { text = text };
        UiPad.Mark(b, click, null, () => $"Button '{b.text}'"); // D-176: A on a gamepad presses it
        Color bg = primary ? UiKit.GoldDim : UiKit.PanelLight, hot = primary ? UiKit.Gold : UiKit.PanelHover;
        b.style.backgroundColor = bg;
        b.style.color = primary ? UiKit.OnDark : UiKit.Text;
        b.style.fontSize = UiKit.ButtonSize;
        UiKit.Borders(b, 1, UiKit.Border);
        UiKit.Radius(b, 4);
        UiKit.Pad(b, 6, 14);
        b.style.flexShrink = 0;
        b.style.marginLeft = 3;
        b.style.marginRight = 3;
        b.style.marginTop = 3;
        b.style.marginBottom = 3;
        UiKit.Fade(b, "background-color");
        bool hovered = false, pressed = false;
        Action show = () =>
        {
            Color idle = hovered ? hot : bg;
            b.style.backgroundColor = pressed ? Color.Lerp(hot, Color.black, PressDim) : idle;
            UiKit.Borders(b, 1, hovered ? UiKit.TabColor : UiKit.Border);
        };
        b.RegisterCallback<PointerEnterEvent>(e =>
        {
            hovered = true;
            show();
        });
        b.RegisterCallback<PointerLeaveEvent>(e =>
        {
            hovered = false;
            pressed = false;
            show();
        });
        b.RegisterCallback<PointerDownEvent>(e =>
        {
            pressed = true;
            show();
            UiLog.Verbose(
                $"Ui: button '{text}' down, dimmed {(PressDim * 100f).ToString("0")}% for at least {PressFeedbackMs} " +
                $"ms");
        });
        b.RegisterCallback<PointerUpEvent>(e => b.schedule.Execute(() =>
        {
            pressed = false;
            show();
        }).StartingIn(PressFeedbackMs));
        {
            Button returnedAt43 = b;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Button: returns {UiLog.Shown(returnedAt43)} (line 43)");
            }

            return returnedAt43;
        }
    }

    /// A button that looks like an input field (dark, text on the left): the closed drop-down.
    public static Button Field(string text, Action onClick)
    {
        Action open = UiLog.Wrap(() =>
        {
            UiLog.Verbose($"Ui: field '{text}' opened");
            onClick?.Invoke();
        });
        var b = new Button(open) { text = text };
        UiPad.Mark(b, open, null, () => $"Field '{b.text}'"); // D-176: A on a gamepad opens it
        b.style.backgroundColor = UiKit.Track;
        b.style.color = UiKit.ValueColor;
        b.style.fontSize = UiKit.FontSize;
        UiKit.Borders(b, 1, UiKit.Border);
        UiKit.Radius(b, 4);
        UiKit.Pad(b, 5, 10);
        b.style.unityTextAlign = TextAnchor.MiddleLeft;
        b.style.flexShrink = 0;
        b.style.marginLeft = 0;
        b.style.marginRight = 0;
        UiKit.Fade(b, "border-top-color", "border-bottom-color", "border-left-color", "border-right-color");
        b.RegisterCallback<PointerEnterEvent>(e => UiKit.Borders(b, 1, UiKit.Gold));
        b.RegisterCallback<PointerLeaveEvent>(e => UiKit.Borders(b, 1, UiKit.Border));
        {
            Button returnedAt57 = b;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Field: returns {UiLog.Shown(returnedAt57)} (line 57)");
            }

            return returnedAt57;
        }
    }

    // --- text
    // -------------------------------------------------------------------------------------------------------------
    /// A section title with a line under it (FollowPlayer's Section). Other mods: upper-case, NameColor. KydlCore
    /// build: the text as written (PascalCase) in TabColor, because a section is a settings tab (D-049).
    public static VisualElement Heading(string text)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Heading(text={UiLog.Shown(text)})");
        }

        var s = new VisualElement();
        s.style.flexShrink = 0;
        s.style.marginTop = 16;
        s.style.marginBottom = 6;
        Label head = UiKit.Label(text, UiKit.SectionSize, UiKit.TabColor, true);
        head.style.letterSpacing = 1.5f;
        s.Add(head);
        var line = new VisualElement();
        line.style.height = 1;
        line.style.backgroundColor = UiKit.Border;
        line.style.marginTop = 4;
        s.Add(line);
        {
            VisualElement returnedAt71 = s;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Heading: returns {UiLog.Shown(returnedAt71)} (line 71)");
            }

            return returnedAt71;
        }
    }

    /// A small dim wrapping text line (hints, explanations).
    public static Label Note(string text)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Note(text={UiLog.Shown(text)})");
        }

        Label l = UiKit.Label(text, UiKit.SmallSize, UiKit.TextDim);
        l.style.whiteSpace = WhiteSpace.Normal;
        l.style.flexShrink = 0;
        l.style.marginTop = 2;
        l.style.marginBottom = 2;
        {
            Label returnedAt80 = l;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Note: returns {UiLog.Shown(returnedAt80)} (line 80)");
            }

            return returnedAt80;
        }
    }

    /// A row: label on the left (fixed width), control on the right.
    public static VisualElement Row(string label, VisualElement control)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Row(label={UiLog.Shown(label)}, control={UiLog.Shown(control)})");
        }

        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.alignItems = Align.Center;
        r.style.flexShrink = 0;
        r.style.marginTop = 4;
        r.style.marginBottom = 4;
        Label l = UiKit.Label(label, UiKit.NameSize, UiKit.NameColor);
        l.style.width = 170;
        l.style.flexShrink = 0;
        r.Add(l);
        control.style.flexGrow = 1;
        control.style.flexShrink = 1;
        r.Add(control);
        {
            VisualElement returnedAt94 = r;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Row: returns {UiLog.Shown(returnedAt94)} (line 94)");
            }

            return returnedAt94;
        }
    }

    /// Puts the items side by side in one wrapping line.
    public static VisualElement Line(params VisualElement[] items)
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiControls.Line()");
        }

        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.flexWrap = Wrap.Wrap;
        r.style.alignItems = Align.Center;
        r.style.flexShrink = 0;
        foreach (VisualElement i in items)
        {
            r.Add(i);
        }

        {
            VisualElement returnedAt104 = r;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Line: returns {UiLog.Shown(returnedAt104)} (line 104)");
            }

            return returnedAt104;
        }
    }

    // --- text field
    // -----------------------------------------------------------------------------------------------------
    /// A dark single-line text input; `changed` gets the new text on every edit.
    public static TextField TextField(string value, int maxLength, Action<string> changed)
    {
        changed = UiLog
            .Wrap(changed); // log lines of the callback belong to the mod whose tab built this control (UiLog.Owner)
        var f = new TextField { value = value ?? "", maxLength = maxLength };
        f.style.marginLeft = 0;
        f.style.marginRight = 0;
        f.style.marginTop = 0;
        f.style.marginBottom = 0;
        f.style.flexShrink = 0;
        StyleInput(f, UiKit.FontSize);
        f.RegisterValueChangedCallback(e => changed?.Invoke(e.newValue));
        UiPad.Mark(f, () => f.Focus(), null,
            () => $"TextField '{f.value}'"); // D-176: A on a gamepad puts the typing focus in it
        {
            TextField returnedAt116 = f;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.TextField: returns {UiLog.Shown(returnedAt116)} (line 116)");
            }

            return returnedAt116;
        }
    }

    private static void StyleInput(TextField f, int size)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.StyleInput(f={UiLog.Shown(f)}, size={UiLog.Shown(size)})");
        }

        VisualElement input = f.Q(className: UnityEngine.UIElements.TextField.inputUssClassName) ?? f;
        input.style.backgroundColor = UiKit.Track;
        input.style.color = UiKit.ValueColor;
        input.style.fontSize = size;
        UiKit.Borders(input, 1, UiKit.Border);
        UiKit.Radius(input, 4);
        UiKit.Pad(input, 5, 8);
        input.style.unityTextAlign = TextAnchor.MiddleLeft;
        f.RegisterCallback<FocusInEvent>(e => UiKit.Borders(input, 1, UiKit.Gold));
        f.RegisterCallback<FocusOutEvent>(e => UiKit.Borders(input, 1, UiKit.Border));
    }

    /// A pointer / key / panel handler that runs as the mod whose tab or window built the control (UiLog.Owner, D-071 /
    /// KydlCore D-086): the "Ui: ..." lines it writes carry that mod's tag and follow its debug switch, and controls it
    /// rebuilds (colour sliders) keep the owner.
    private static EventCallback<T> Owned<T>(EventCallback<T> handler) where T : EventBase<T>, new()
    {
        string owner = UiLog.Owner;
        // Stryker disable once Boolean : the bool is only the type argument of Within, nobody reads the result
        return e => UiLog.Within(owner, () =>
        {
            handler(e);
            UiLog.Verbose("UiControls.Owned returns");
            return true;
        });
    }

    // --- switch
    // -----------------------------------------------------------------------------------------------------------
    /// A pill switch with its label (FollowPlayer's toggle); click anywhere on it.
    public static VisualElement Toggle(string text, bool on, Action<bool> changed)
    {
        changed = UiLog.Wrap(changed);
        bool state = on;
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.flexShrink = 0;
        UiKit.Pad(row, 5, 8);
        UiKit.Radius(row, 4);
        row.style.marginRight = 6;
        UiKit.Fade(row, "background-color");

        var sw = new VisualElement();
        sw.pickingMode = PickingMode.Ignore;
        sw.style.width = 44;
        sw.style.height = 22;
        sw.style.flexShrink = 0;
        sw.style.marginRight = 8;
        UiKit.Radius(sw, 11);
        UiKit.Borders(sw, 1, UiKit.Border);
        UiKit.Fade(sw, "background-color");
        var knob = new VisualElement();
        knob.pickingMode = PickingMode.Ignore;
        knob.style.position = Position.Absolute;
        knob.style.top = 2;
        knob.style.width = 16;
        knob.style.height = 16;
        UiKit.Radius(knob, 8);
        UiKit.Fade(knob, "left", "background-color");
        sw.Add(knob);
        row.Add(sw);
        row.Add(UiKit.Label(text, UiKit.NameSize, UiKit.NameColor));

        void Show()
        {
            UiLog.Verbose("UiControls.Show");
            ToggleLook(sw, knob, state);
        }

        row.RegisterCallback<PointerEnterEvent>(e => row.style.backgroundColor = UiKit.PanelLight);
        row.RegisterCallback<PointerLeaveEvent>(e => row.style.backgroundColor = Color.clear);

        void Flip()
        {
            state = !state;
            Show();
            UiLog.Verbose($"Ui: switch '{text}' {(state ? "on" : "off")}");
            changed?.Invoke(state);
        }

        row.RegisterCallback(Owned<PointerDownEvent>(e =>
        {
            if (e.button == 0)
            {
                Flip();
            }
        }));
        string owner = UiLog.Owner;
        UiPad.Mark(row, () => UiLog.Within(owner, () =>
        {
            Flip();
            UiLog.Verbose("UiControls.Toggle returns");
            return state;
        }), null, () => $"Toggle '{text}' {(state ? "on" : "off")}"); // D-176
        Show();
        {
            VisualElement returnedAt177 = row;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Toggle: returns {UiLog.Shown(returnedAt177)} (line 177)");
            }

            return returnedAt177;
        }
    }

    private static void ToggleLook(VisualElement sw, VisualElement knob, bool state)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.ToggleLook(state={state})");
        }

        sw.style.backgroundColor = state ? UiKit.GoldDim : UiKit.Track;
        knob.style.left = state ? 24 : 2;
        knob.style.backgroundColor = state ? UiKit.Gold : UiKit.TextDim;
    }
}
