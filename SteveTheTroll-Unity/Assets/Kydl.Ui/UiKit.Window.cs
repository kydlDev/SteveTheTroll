using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     The window frame of the kit (see UiKit): title bar, close button, body scroll, and dragging by the title.
/// </summary>
public static partial class UiKit
{
    // --- window
    // ---------------------------------------------------------------------------------------------------------------
    /// A movable window (drag the title bar): fixed 70% of the screen high (the KydlCore build: 80%, D-048; taller
    /// content scrolls), 760 wide (at most 60%), its right side 5% from the right screen edge (user: so the sign stays
    /// visible while it is edited).
    public static VisualElement Window(string title, string footer, Action onClose, out UiScroll body)
    {
        var w = new VisualElement { name = "kydl-window" };
        w.style.position = Position.Absolute;
        w.style.width = 760;
        w.style.maxWidth = Length.Percent(60);
        w.style.height = Length.Percent(WindowHeight);
        w.style.right = Length.Percent(5);
        w.style.left = StyleKeyword.Auto;
        w.style.top = Length.Percent(WindowTop);
        UiLog.Verbose(
            $"UiKit: window '{title}' opened 5% from the right edge, {WindowTop.ToString("0")}% from the " +
            $"top, {WindowHeight.ToString("0")}% of the screen high");
        w.style.backgroundColor = Panel;
        Radius(w, 8);
        Borders(w, 2, Border);
        w.style.borderTopColor = Gold; // accent
        w.style.flexDirection = FlexDirection.Column;
        w.pickingMode = PickingMode.Position;
        w.RegisterCallback<PointerDownEvent>(e => e.StopPropagation()); // clicks never reach the game

        var head = new VisualElement();
        head.style.flexDirection = FlexDirection.Row;
        head.style.justifyContent = Justify.SpaceBetween;
        head.style.alignItems = Align.Center;
        head.style.flexShrink = 0;
        Pad(head, 12, 18);
        head.style.borderBottomWidth = 1;
        head.style.borderBottomColor = Border;
        Label t = Label(title, TitleSize, TabColor, true); // the mod name as written (PascalCase), red (D-048)
        t.style.letterSpacing = 2f;
        head.Add(t);
        head.Add(UiControls.Button("X", onClose));
        w.Add(head);
        Drag(head, w);

        body = new UiScroll(title);
        Pad(body.Content, 14, 18);
        w.Add(body.Root);

        Label foot = Label(footer ?? "", SmallSize, TextDim);
        foot.style.alignSelf = Align.Center;
        foot.style.marginTop = 4;
        foot.style.marginBottom = 8;
        foot.style.flexShrink = 0;
        w.Add(foot);
        {
            VisualElement windowResult = w;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.Window: returns {UiLog.Shown(windowResult)} (line 350)");
            }

            return windowResult;
        }
    }

    /// Dragging `handle` moves `target` (kept on screen).
    private static void Drag(VisualElement handle, VisualElement target)
    {
        bool dragging = false;
        Vector2 start = Vector2.zero, origin = Vector2.zero;
        handle.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button == 0 && !(e.target is Button))
            {
                dragging = true;
                start = e.position;
                origin = new Vector2(target.layout.x, target.layout.y); // placed by right %: take the laid-out position
                target.style.right = StyleKeyword.Auto; // from now on placed by left / top
                handle.CapturePointer(e.pointerId);
            }
        });
        handle.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (dragging)
            {
                PlaceWindow(target, origin + (Vector2)e.position - start);
            }
        });
        handle.RegisterCallback<PointerUpEvent>(e =>
        {
            if (dragging)
            {
                dragging = false;
                handle.ReleasePointer(e.pointerId);
                UiLog.Verbose(
                    $"UiKit: window moved " +
                    $"to {target.resolvedStyle.left.ToString("0")}, {target.resolvedStyle.top.ToString("0")}");
            }
        });
    }

    // the window follows the pointer but keeps a strip of itself on screen
    private static void PlaceWindow(VisualElement target, Vector2 p)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.PlaceWindow({p})");
        }

        VisualElement parent = target.parent;
        float maxX = parent != null ? parent.resolvedStyle.width - 80f : 2000f,
            maxY = parent != null ? parent.resolvedStyle.height - 40f : 2000f;
        target.style.left = Mathf.Clamp(p.x, -target.resolvedStyle.width + 80f, maxX);
        target.style.top = Mathf.Clamp(p.y, 0f, maxY);
    }
}
