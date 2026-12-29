using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views;

/// <summary>
/// Works out where everything in an interface goes. Widths come from the outside in, and heights from the inside out, so a
/// stack is as tall as what it holds.
/// </summary>
internal sealed class InterfaceLayout
{
    /// <summary>The room at each side of text that has a background.</summary>
    public const int FormattedPadding = 10;

    /// <summary>The room above and below text that has a background.</summary>
    public const int FormattedEnds = 6;

    private readonly Func<LabelledElement, string> textOf;
    private readonly ITypeface typeface;
    private readonly Rect[] areas;

    private InterfaceLayout(InterfaceDocument document, Func<LabelledElement, string> textOf, ITypeface typeface)
    {
        this.textOf = textOf;
        this.typeface = typeface;
        areas = new Rect[document.Elements.Count];
    }

    /// <summary>Where each element goes, by its index, from the top left of the window's content.</summary>
    /// <param name="textOf">What an element says now, since code can change it.</param>
    public static Rect[] Arrange(
        InterfaceDocument document, int width, int height, Func<LabelledElement, string> textOf, ITypeface typeface)
    {
        InterfaceLayout layout = new(document, textOf, typeface);
        foreach (var element in document.Roots)
            layout.PlaceRoot(element, width, height);
        return layout.areas;
    }

    // Two of an element's left, right, and width give the third, and the same goes for its top, bottom, and height. The reader
    // has made sure there are two.
    private void PlaceRoot(InterfaceElement element, int windowWidth, int windowHeight)
    {
        var width = element.Width ?? Math.Max(0, windowWidth - (element.X ?? 0) - (element.Right ?? 0));
        var x = element.X ?? windowWidth - (element.Right ?? 0) - width;
        if (element is { Y: { } top, Bottom: { } bottom })
        {
            // Only a stack holds anything, and one can't be stretched this way, so there's nothing more to place.
            areas[element.Index] = new Rect(x, top, width, Math.Max(0, windowHeight - top - bottom));
            return;
        }

        Place(element, x, element.Y ?? windowHeight - (element.Bottom ?? 0) - HeightOf(element, width), width);
    }

    private void Place(InterfaceElement element, int x, int y, int width)
    {
        areas[element.Index] = new Rect(x, y, width, HeightOf(element, width));
        if (element is not StackElement stack)
            return;

        if (stack.IsRow)
            PlaceRow(stack, areas[stack.Index]);
        else
            PlaceColumn(stack, areas[stack.Index]);
    }

    private void PlaceColumn(StackElement stack, Rect area)
    {
        var y = area.Y;
        foreach (var child in stack.Children)
        {
            Place(child, area.X, y, child.Width ?? area.Width);
            y += areas[child.Index].Height + stack.Spacing;
        }
    }

    private void PlaceRow(StackElement stack, Rect area)
    {
        var widths = RowWidths(stack, area.Width);
        var x = area.X;
        for (var index = 0; index < widths.Length; index++)
        {
            var child = stack.Children[index];
            var room = area.Height - HeightOf(child, widths[index]);
            var y = stack.Alignment switch
            {
                RowAlignment.Center => area.Y + (room / 2),
                RowAlignment.Bottom => area.Y + room,
                _ => area.Y,
            };
            Place(child, x, y, widths[index]);
            x += widths[index] + stack.Spacing;
        }
    }

    /// <summary>What a row gives each thing in it: its own width, or an equal share of what's left.</summary>
    private static int[] RowWidths(StackElement stack, int width)
    {
        var left = width - (stack.Spacing * Math.Max(0, stack.Children.Count - 1));
        var sharing = 0;
        foreach (var child in stack.Children)
        {
            if (child.Width is { } own)
                left -= own;
            else
                sharing++;
        }

        left = Math.Max(0, left);
        var widths = new int[stack.Children.Count];
        for (var index = 0; index < widths.Length; index++)
        {
            if (stack.Children[index].Width is { } own)
            {
                widths[index] = own;
                continue;
            }

            // The pixels that don't divide evenly go to the first ones, so the row still reaches its end.
            widths[index] = (left + sharing - 1) / sharing;
            left -= widths[index];
            sharing--;
        }

        return widths;
    }

    private int HeightOf(InterfaceElement element, int width)
    {
        if (element.Height is { } own)
            return own;

        switch (element)
        {
            case TextElement text:
                var size = DesktopLook.Size(text.Style?.FontSize);
                var sides = text.IsFormatted ? FormattedPadding * 2 : 0;
                var ends = text.IsFormatted ? FormattedEnds * 2 : 0;
                var lines = TextLines.Break(textOf(text), width - sides, size, text.Overflow, typeface);
                return (lines.Count * typeface.LineHeight(size)) + ends;
            case StackElement { IsRow: true } row:
                var tallest = 0;
                var widths = RowWidths(row, width);
                for (var index = 0; index < widths.Length; index++)
                    tallest = Math.Max(tallest, HeightOf(row.Children[index], widths[index]));
                return tallest;
            case StackElement column:
                var total = column.Spacing * Math.Max(0, column.Children.Count - 1);
                foreach (var child in column.Children)
                    total += HeightOf(child, child.Width ?? width);
                return total;
            default:
                return DesktopLook.ButtonHeight;
        }
    }
}
