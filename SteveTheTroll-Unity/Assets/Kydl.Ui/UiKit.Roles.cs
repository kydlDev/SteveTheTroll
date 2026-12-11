using UnityEngine;

namespace KydlCore.Ui;

public static partial class UiKit
{
    /// <summary>The text size of a role, in px at the 1080p reference.</summary>
    public static int SizeOf(TextRole role)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.SizeOf(role={UiLog.Shown(role)})");
        }

        switch (role)
        {
            case TextRole.Section:
            case TextRole.SectionMuted:
            {
                int sectionSize = SectionSize;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.SizeOf: returns {UiLog.Shown(sectionSize)} (line 224)");
                }

                return sectionSize;
            }
            case TextRole.Name:
            {
                int nameSize = NameSize;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.SizeOf: returns {UiLog.Shown(nameSize)} (line 225)");
                }

                return nameSize;
            }
            case TextRole.Button:
            {
                int buttonSize = ButtonSize;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.SizeOf: returns {UiLog.Shown(buttonSize)} (line 226)");
                }

                return buttonSize;
            }
            case TextRole.Small:
            case TextRole.SmallNote:
            {
                int smallSize = SmallSize;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.SizeOf: returns {UiLog.Shown(smallSize)} (line 227)");
                }

                return smallSize;
            }
            case TextRole.Chip:
            {
                int chipSize = ChipSize;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.SizeOf: returns {UiLog.Shown(chipSize)} (line 228)");
                }

                return chipSize;
            }
            default:
            {
                int fontSize = FontSize;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.SizeOf: returns {UiLog.Shown(fontSize)} (line 229)");
                }

                return fontSize;
            }
        }
    }

    /// <summary>The text colour of a role.</summary>
    public static Color ColorOf(TextRole role)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.ColorOf(role={UiLog.Shown(role)})");
        }

        switch (role)
        {
            case TextRole.Name:
            {
                Color nameColor = NameColor;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.ColorOf: returns {UiLog.Shown(nameColor)} (line 239)");
                }

                return nameColor;
            }
            case TextRole.Value:
            case TextRole.Section:
            {
                Color valueColor = ValueColor;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.ColorOf: returns {UiLog.Shown(valueColor)} (line 240)");
                }

                return valueColor;
            }
            case TextRole.Note:
            case TextRole.SmallNote:
            case TextRole.SectionMuted:
            {
                Color textDim = TextDim;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.ColorOf: returns {UiLog.Shown(textDim)} (line 241)");
                }

                return textDim;
            }
            case TextRole.Good:
            {
                Color good = Good;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.ColorOf: returns {UiLog.Shown(good)} (line 242)");
                }

                return good;
            }
            case TextRole.Bad:
            {
                Color bad = Bad;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.ColorOf: returns {UiLog.Shown(bad)} (line 243)");
                }

                return bad;
            }
            default:
            {
                Color colorOf = Text;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.ColorOf: returns {UiLog.Shown(colorOf)} (line 244)");
                }

                return colorOf;
            }
        }
    }
}
