namespace Rhodium.Desktop.Views;

/// <summary>What someone did with a control.</summary>
public enum ViewEventKind
{
    /// <summary>A button was pressed, a menu item chosen, or the mouse went down in a region.</summary>
    Pressed,

    /// <summary>Text, a value, or whether something is on isn't what it was.</summary>
    Changed,

    /// <summary>Enter was pressed in a field, or in an area that shows output.</summary>
    Submitted,

    /// <summary>A key that edits nothing was pressed in an area that shows output.</summary>
    Key,

    /// <summary>Several lines were pasted in an area that shows output, and nothing has been done with them.</summary>
    Pasted,

    /// <summary>A slider was let go, so its value is meant.</summary>
    Settled,

    /// <summary>A list, or anything else to choose from, has something else chosen, or nothing.</summary>
    Chosen,

    /// <summary>What's chosen was double-clicked, or Enter was pressed on it.</summary>
    Opened,

    /// <summary>The mouse moved in a region with its button down.</summary>
    Moved,

    /// <summary>The mouse button came up again.</summary>
    Released,

    /// <summary>A region has a new size, so what's drawn in it may not fit.</summary>
    Resized,
}

/// <summary>Something that happened in a view, as plain values. Which of them it has depends on its kind.</summary>
/// <param name="Name">What the document calls the control.</param>
public sealed record ViewEvent(string Name, ViewEventKind Kind)
{
    /// <summary>What a field or an area says now, or what was pasted.</summary>
    public string? Text { get; init; }

    /// <summary>Which key it was: <c>Up</c>, <c>Down</c>, <c>Tab</c>, <c>Escape</c>, or <c>Ctrl+C</c>.</summary>
    public string? Key { get; init; }

    /// <summary>What a slider is at.</summary>
    public double? Value { get; init; }

    /// <summary>Whether a checkbox is on.</summary>
    public bool? IsChecked { get; init; }

    /// <summary>Which item is chosen, counting from 0, or <see langword="null"/> for none.</summary>
    public int? Index { get; init; }

    /// <summary>The chosen item's name, when it has one.</summary>
    public string? Item { get; init; }

    /// <summary>Where the mouse is, from a region's top left corner.</summary>
    public (int X, int Y)? Point { get; init; }

    /// <summary>How big a region is.</summary>
    public (int Width, int Height)? Size { get; init; }
}
