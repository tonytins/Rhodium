using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views;

/// <summary>What an interface's elements hold now, as far as it changes how much room they take.</summary>
internal interface ILayoutContents
{
    string TextOf(LabelledElement element);

    /// <summary>How tall a control is at a width, when its document doesn't say.</summary>
    int HeightOf(InterfaceElement control, int width);

    bool IsShown(PaneElement pane);
}

/// <summary>
/// Works out where everything in an interface goes. Widths come from the outside in, and heights from the inside out, so a
/// stack is as tall as what it holds.
/// </summary>
/// <remarks>
/// It's all measured from the top left of the window's content. The title bar is above that, so a toolbar has a place less
/// than 0 down, and a sidebar has one less than 0 across. Neither moves what's in the content.
/// </remarks>
internal sealed class InterfaceLayout
{
    /// <summary>The room at each side of text that has a background.</summary>
    public const int FormattedPadding = 10;

    /// <summary>The room above and below text that has a background.</summary>
    public const int FormattedEnds = 6;

    /// <summary>How wide a button in a toolbar is when it only has a symbol.</summary>
    public const int SymbolButtonWidth = 30;

    /// <summary>The room between a form's names and its controls.</summary>
    public const int FormGap = 12;

    /// <summary>The room at each end of a toolbar, and around a label in one.</summary>
    public const int ToolbarPadding = 8;

    private readonly ILayoutContents contents;
    private readonly ITypeface typeface;
    private readonly Rect?[] areas;

    private InterfaceLayout(InterfaceDocument document, ILayoutContents contents, ITypeface typeface)
    {
        this.contents = contents;
        this.typeface = typeface;
        areas = new Rect?[document.Elements.Count];
    }

    /// <summary>How tall a window's title bar is. What isn't a window has none.</summary>
    public static int TitleBarHeight(InterfaceDocument document) =>
        document.Window.Kind != DocumentKind.Window ? 0 : document.Toolbar is null ? DesktopLook.TitleBarHeight : DesktopLook.ToolbarHeight;

    /// <summary>Where each element goes, by its index, or <see langword="null"/> while it isn't shown.</summary>
    /// <param name="contents">What the elements hold now, since that can change.</param>
    public static Rect?[] Arrange(
        InterfaceDocument document, int width, int height, ILayoutContents contents, ITypeface typeface)
    {
        InterfaceLayout layout = new(document, contents, typeface);
        if (document.Sidebar is { Width: { } sidebarWidth } sidebar)
            layout.PlaceSidebar(sidebar, sidebarWidth, TitleBarHeight(document), height);
        if (document.Toolbar is { } toolbar)
            layout.PlaceToolbar(toolbar, document.Sidebar is null ? DesktopLook.WindowButtonsWidth : ToolbarPadding, width - ToolbarPadding);
        layout.PlaceRoots(document.Roots, width, height);
        return layout.areas;
    }

    private void PlaceRoots(IReadOnlyList<InterfaceElement> roots, int width, int height)
    {
        foreach (var element in roots)
        {
            if (element is ShelfElement)
            {
                areas[element.Index] = new Rect(0, 0, width, height);
            }
            else if (element is not PaneElement pane)
            {
                PlaceRoot(element, width, height);
            }
            else if (contents.IsShown(pane))
            {
                areas[pane.Index] = new Rect(0, 0, width, height);
                PlaceRoots(pane.Children, width, height);
            }
        }
    }

    // What it holds starts below the title bar, where the button that closes the window is.
    private void PlaceSidebar(StackElement sidebar, int width, int barHeight, int height)
    {
        PlaceColumn(sidebar, new Rect(-width + sidebar.Padding, sidebar.Padding / 2, width - (sidebar.Padding * 2), height));
        areas[sidebar.Index] = new Rect(-width, -barHeight, width, barHeight + height);
    }

    // Things in a toolbar are as wide as they need to be. A field takes what's left, and without one they keep to the right.
    private void PlaceToolbar(StackElement toolbar, int left, int right)
    {
        const int Middle = (DesktopLook.ToolbarHeight - 1) / 2;
        areas[toolbar.Index] = new Rect(left, -DesktopLook.ToolbarHeight, Math.Max(0, right - left), DesktopLook.ToolbarHeight);

        var needed = toolbar.Spacing * (toolbar.Children.Count - 1);
        foreach (var child in toolbar.Children)
            needed += NaturalWidth(child);
        var spare = right - left - needed;
        var x = toolbar.Children.Any(child => child is TextFieldElement { Width: null }) ? left : Math.Max(left, right - needed);
        foreach (var child in toolbar.Children)
        {
            var width = child is TextFieldElement { Width: null } ? Math.Max(0, spare) : NaturalWidth(child);
            Place(child, x, -DesktopLook.ToolbarHeight + Middle - (HeightOf(child, width) / 2), width);
            if (child is StackElement joined)
                PlaceJoined(joined, x, areas[child.Index]!.Value.Y);
            x += width + toolbar.Spacing;
        }
    }

    private void PlaceJoined(StackElement row, int x, int y)
    {
        foreach (var button in row.Children)
        {
            var width = NaturalWidth(button);
            Place(button, x, y, width);
            x += width + row.Spacing;
        }
    }

    private int NaturalWidth(InterfaceElement element) => element switch
    {
        { Width: { } own } => own,
        ButtonElement { Symbol: not null } => SymbolButtonWidth,
        ButtonElement button => WidthOf(button) + (ToolbarPadding * 2) + 1,
        TextElement text => WidthOf(text) + 1,
        StackElement row => row.Children.Sum(NaturalWidth) + (row.Spacing * Math.Max(0, row.Children.Count - 1)),
        _ => 0,
    };

    private int WidthOf(LabelledElement element) =>
        DesktopLook.Font(element.Style, typeface).Measure(contents.TextOf(element), DesktopLook.Size(element.Style?.FontSize));

    // Two of an element's left, right, and width give the third, and the same goes for its top, bottom, and height. The reader
    // has made sure there are two.
    private void PlaceRoot(InterfaceElement element, int windowWidth, int windowHeight)
    {
        var width = element.Width ?? Math.Max(0, windowWidth - (element.X ?? 0) - (element.Right ?? 0));
        var x = element.X ?? windowWidth - (element.Right ?? 0) - width;
        if (element is { Y: { } top, Bottom: { } bottom })
        {
            // A stack can't be stretched this way, so there's nothing in it to place.
            areas[element.Index] = new Rect(x, top, width, Math.Max(0, windowHeight - top - bottom));
            return;
        }

        Place(element, x, element.Y ?? windowHeight - (element.Bottom ?? 0) - HeightOf(element, width), width);
    }

    private void Place(InterfaceElement element, int x, int y, int width)
    {
        Rect area = new(x, y, width, HeightOf(element, width));
        areas[element.Index] = area;
        if (element is FormElement form)
            PlaceForm(form, area);
        if (element is not StackElement stack)
            return;

        if (stack.IsRow)
            PlaceRow(stack, area);
        else
            PlaceColumn(stack, area.Inset(stack.Padding));
    }

    private void PlaceColumn(StackElement stack, Rect area)
    {
        var y = area.Y;
        foreach (var child in stack.Children)
        {
            Place(child, area.X, y, child.Width ?? area.Width);
            y += areas[child.Index]!.Value.Height + stack.Spacing;
        }
    }

    // What's in a row starts level with its name, or is centred beside it when it isn't as tall.
    private void PlaceForm(FormElement form, Rect area)
    {
        var names = NamesWidth(form);
        var y = area.Y;
        foreach (var row in form.Rows)
        {
            var width = Math.Max(0, area.Width - names);
            var height = HeightOf(row, width);
            areas[row.Index] = new Rect(area.X, y, area.Width, height);
            var line = row.Label is null ? 0 : HeightOf(row.Label, names);
            var first = row.Children.Count == 0 ? 0 : HeightOf(row.Children[0], WidthIn(row.Children[0], width));
            if (row.Label is { } label)
                areas[label.Index] = new Rect(area.X, y + Math.Max(0, (Math.Min(first, DesktopLook.ButtonHeight) - line) / 2), names - FormGap, line);

            var top = y + Math.Max(0, (line - first) / 2);
            foreach (var child in row.Children)
            {
                Place(child, area.X + names, top, WidthIn(child, width));
                top += areas[child.Index]!.Value.Height + RowElement.Spacing;
            }

            y += height + form.Spacing;
        }
    }

    private static int WidthIn(InterfaceElement child, int width) => child.Width ?? width;

    // The gap after them is part of it. With no names at all, there's no column.
    private int NamesWidth(FormElement form)
    {
        var longest = 0;
        foreach (var row in form.Rows)
            longest = row.Label is { } label ? Math.Max(longest, WidthOf(label) + 1) : longest;
        return longest == 0 ? 0 : longest + FormGap;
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
                var font = DesktopLook.Font(text.Style, typeface);
                var lines = TextLines.Break(contents.TextOf(text), width - sides, size, text.Overflow, font);
                return (lines.Count * font.LineHeight(size)) + ends;
            case StackElement { IsRow: true } row:
                var tallest = 0;
                var widths = RowWidths(row, width);
                for (var index = 0; index < widths.Length; index++)
                    tallest = Math.Max(tallest, HeightOf(row.Children[index], widths[index]));
                return tallest;
            case StackElement column:
                var total = (column.Spacing * Math.Max(0, column.Children.Count - 1)) + (column.Padding * 2);
                foreach (var child in column.Children)
                    total += HeightOf(child, child.Width ?? (width - (column.Padding * 2)));
                return total;
            case FormElement form:
                var inside = Math.Max(0, width - NamesWidth(form));
                return form.Rows.Sum(row => HeightOf(row, inside)) + (form.Spacing * Math.Max(0, form.Rows.Count - 1));
            case RowElement { Children: var held } row:
                var name = row.Label is null ? 0 : HeightOf(row.Label, width);
                return Math.Max(name, held.Sum(child => HeightOf(child, WidthIn(child, width))) + (RowElement.Spacing * Math.Max(0, held.Count - 1)));
            default:
                return contents.HeightOf(element, width);
        }
    }
}
