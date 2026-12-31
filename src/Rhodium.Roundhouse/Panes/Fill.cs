using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace Rhodium.Roundhouse.Panes;

/// <summary>What panes are held in, and what's between them.</summary>
internal static class Fill
{
    /// <summary>Gives a border one of the skin's colours, with its edges as a line.</summary>
    public static Border With(string color, Border border)
    {
        border[!Border.BackgroundProperty] = new DynamicResourceExtension(color);
        border[!Border.BorderBrushProperty] = new DynamicResourceExtension("Line");
        return border;
    }

    /// <summary>Drags the line between two panes, and takes no room.</summary>
    public static GridSplitter Splitter(GridResizeDirection direction)
    {
        var isColumns = direction == GridResizeDirection.Columns;
        GridSplitter splitter = new()
        {
            ResizeDirection = direction,
            Background = Brushes.Transparent,
            Focusable = false,
            HorizontalAlignment = isColumns ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            VerticalAlignment = isColumns ? VerticalAlignment.Stretch : VerticalAlignment.Bottom,
        };
        if (isColumns)
            splitter.Width = 5;
        else
            (splitter.MinHeight, splitter.Height, splitter.Margin) = (0, 4, new Thickness(0, -4, 0, 0));
        return splitter;
    }
}
