using System.Collections.Generic;
using KydlCore.Ui;
using UnityEngine.UIElements;

namespace SteveTheTroll.Ui;

/// <summary>
///     Detail blocks (DetailGroup / DetailRow) in the shared look (from WhipItUp's WeaponDetailsView, shared through
///     the mod template): a heading per block; where a value changes with quality, a small header names the two columns
///     (e.g. "Quality 1" | "Quality 4").
/// </summary>
internal static class DetailsView
{
    private const float LabelWidth = 210f; // px at the 1080p reference of the shared panel
    private const float ValueWidth = 140f;

    /// Builds the blocks. Expected outcome: an element with one heading per group (empty when there are none).
    internal static VisualElement Build(IList<DetailGroup> groups, string qualityHeader, string maxQualityHeader)
    {
        var box = new VisualElement { name = "kydl-details" };
        box.style.flexShrink = 0;
        int rows = 0;
        if (groups != null)
        {
            foreach (DetailGroup g in groups)
            {
                rows += AddGroup(box, g, qualityHeader, maxQualityHeader);
            }
        }

        UiLog.Verbose("DetailsView: " + (groups != null ? groups.Count : 0) + " group(s), " + rows + " row(s)");
        return box;
    }

    /// A heading, the column header when a row has a max value, then the rows. Returns the number of rows.
    private static int AddGroup(VisualElement box, DetailGroup g, string qualityHeader, string maxQualityHeader)
    {
        box.Add(UiControls.Heading(g.Title));
        bool hasMax = AnyMax(g);
        if (hasMax)
        {
            box.Add(ColumnHeader(qualityHeader, maxQualityHeader));
        }

        foreach (DetailRow r in g.Rows)
        {
            box.Add(StatRow(r, hasMax));
        }

        return g.Rows.Count;
    }

    private static bool AnyMax(DetailGroup g)
    {
        foreach (DetailRow r in g.Rows)
        {
            if (r.HasMax)
            {
                return true;
            }
        }

        return false;
    }

    private static VisualElement ColumnHeader(string q, string max)
    {
        VisualElement r = RowBox();
        r.Add(Cell("", LabelWidth, TextRole.SmallNote));
        r.Add(Cell(q ?? "", ValueWidth, TextRole.SmallNote));
        r.Add(Cell(max ?? "", ValueWidth, TextRole.SmallNote));
        return r;
    }

    /// label | value | (max-quality value). Only a row with a max value gets a fixed-width value cell; other values
    /// take the rest of the line.
    private static VisualElement StatRow(DetailRow row, bool blockHasMax)
    {
        VisualElement r = RowBox();
        r.Add(Cell(row.Label, LabelWidth, TextRole.Note));
        r.Add(Cell(row.Value, blockHasMax && row.HasMax ? ValueWidth : -1f, TextRole.Body));
        if (blockHasMax && row.HasMax)
        {
            r.Add(Cell(row.MaxValue, ValueWidth, TextRole.Value));
        }

        return r;
    }

    private static VisualElement RowBox()
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.alignItems = Align.FlexStart;
        r.style.flexShrink = 0;
        r.style.marginTop = 2;
        r.style.marginBottom = 2;
        return r;
    }

    private static Label Cell(string content, float width, TextRole role)
    {
        Label l = UiKit.TextLabel(content, role);
        l.style.whiteSpace = WhiteSpace.Normal;
        if (width >= 0f)
        {
            l.style.width = width;
            l.style.flexShrink = 0;
        }
        else
        {
            l.style.flexGrow = 1;
            l.style.flexShrink = 1;
        }

        return l;
    }
}
