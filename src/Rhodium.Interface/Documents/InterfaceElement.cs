namespace Rhodium.Interface.Documents;

/// <summary>Which side of its room text keeps to.</summary>
public enum TextAlignment
{
    Left,
    Center,
    Right,
}

/// <summary>What happens to text that's wider than its room.</summary>
public enum TextOverflow
{
    /// <summary>It runs past the edge.</summary>
    None,

    /// <summary>It goes onto another line.</summary>
    Wrap,

    /// <summary>It's cut, and ends with an ellipsis.</summary>
    Shorten,
}

/// <summary>How the shorter things in a row sit beside its tallest.</summary>
public enum RowAlignment
{
    Top,
    Center,
    Bottom,
}

/// <summary>How a button stands among the others.</summary>
public enum ButtonTone
{
    Standard,

    /// <summary>One of a group set apart from the rest.</summary>
    Alternate,
}

/// <summary>A small drawing a button can show in place of its label.</summary>
public enum Symbol
{
    Back,
    Forward,
    Up,
    Icons,
    List,
}

/// <summary>A key a document can name because it types nothing.</summary>
public enum NamedKey
{
    Escape,
    Backspace,
    Delete,
}

/// <summary>A key that presses a button: a character, whatever its case, or a named key.</summary>
public readonly record struct ButtonKey
{
    /// <summary>A key that types <paramref name="character"/>, whatever its case.</summary>
    public ButtonKey(char character) => Character = char.ToUpperInvariant(character);

    /// <summary>A key that types nothing.</summary>
    public ButtonKey(NamedKey name) => Name = name;

    /// <summary>What the key types, in upper case, or <c>\0</c> for a named key.</summary>
    public char Character { get; }

    /// <summary>Which key it is, when it types nothing.</summary>
    public NamedKey? Name { get; }

    public override string ToString() => Name?.ToString() ?? Character.ToString();
}

/// <summary>Something in an interface.</summary>
public abstract record InterfaceElement
{
    /// <summary>What code calls it, or <see langword="null"/> when nothing needs to.</summary>
    public string? Name { get; init; }

    /// <summary>Where the document says it.</summary>
    public required int Line { get; init; }

    /// <summary>Its place among the document's elements, counting from 0, in the order they're written.</summary>
    public required int Index { get; init; }

    /// <summary>How far its left edge is from the window's, or <see langword="null"/> when its right edge or a stack places it.</summary>
    public int? X { get; init; }

    /// <summary>How far its top edge is from the window's, or <see langword="null"/> when its bottom edge or a stack places it.</summary>
    public int? Y { get; init; }

    /// <summary>How far its right edge is from the window's, which it keeps as the window is resized.</summary>
    public int? Right { get; init; }

    /// <summary>How far its bottom edge is from the window's, which it keeps as the window is resized.</summary>
    public int? Bottom { get; init; }

    /// <summary>How wide it is, or <see langword="null"/> to take what its stack gives.</summary>
    public int? Width { get; init; }

    /// <summary>How tall it is, or <see langword="null"/> to be as tall as it needs.</summary>
    public int? Height { get; init; }
}

/// <summary>An element that shows words in a style.</summary>
public abstract record LabelledElement : InterfaceElement
{
    /// <summary>What it says until code changes it.</summary>
    public string Text { get; init; } = "";

    /// <summary>How it looks, or <see langword="null"/> for the system's own.</summary>
    public InterfaceStyle? Style { get; init; }
}

/// <summary><c>&lt;Text&gt;</c>, or <c>&lt;FormattedText&gt;</c>, which has a background and an edge.</summary>
public sealed record TextElement : LabelledElement
{
    /// <summary>Whether it's a <c>&lt;FormattedText&gt;</c>.</summary>
    public bool IsFormatted { get; init; }

    public TextAlignment Alignment { get; init; }

    public TextOverflow Overflow { get; init; }
}

/// <summary><c>&lt;Button&gt;</c>. It always has a name, since pressing it reports one.</summary>
public sealed record ButtonElement : LabelledElement
{
    public ButtonTone Tone { get; init; }

    /// <summary>Whether Enter presses it, which the accent shows.</summary>
    public bool IsDefault { get; init; }

    /// <summary>What it shows in place of its label, or <see langword="null"/> for the label.</summary>
    public Symbol? Symbol { get; init; }

    /// <summary>Which of its ends join another button, so they're drawn as one piece.</summary>
    public (bool Left, bool Right) Joins { get; init; }

    /// <summary>The pane it shows while it's the one checked in its row, or <see langword="null"/>.</summary>
    public string? Pane { get; init; }

    /// <summary>The keys that press it.</summary>
    public IReadOnlyList<ButtonKey> Keys { get; init; } = [];
}

/// <summary>Which way a stack goes, and what it's for.</summary>
public enum StackKind
{
    /// <summary><c>&lt;VStack&gt;</c>.</summary>
    Column,

    /// <summary><c>&lt;HStack&gt;</c>.</summary>
    Row,

    /// <summary><c>&lt;Box&gt;</c>, a column with a background that shows what belongs together.</summary>
    Box,

    /// <summary><c>&lt;Toolbar&gt;</c>, a row in the window's title bar.</summary>
    Toolbar,

    /// <summary><c>&lt;Sidebar&gt;</c>, a column down the window's left.</summary>
    Sidebar,
}

/// <summary>What places the things in it one after another.</summary>
public sealed record StackElement : InterfaceElement
{
    /// <summary>The room between things when a stack doesn't say.</summary>
    public const int DefaultSpacing = 8;

    /// <summary>The room between a box's edge, or a sidebar's, and what's in it.</summary>
    public const int BoxPadding = 12;

    /// <inheritdoc cref="BoxPadding"/>
    public const int SidebarPadding = 7;

    public required StackKind Kind { get; init; }

    /// <summary>Whether it's a row rather than a column.</summary>
    public bool IsRow => Kind is StackKind.Row or StackKind.Toolbar;

    /// <summary>The room it keeps around what's in it.</summary>
    public int Padding => Kind switch
    {
        StackKind.Box => BoxPadding,
        StackKind.Sidebar => SidebarPadding,
        _ => 0,
    };

    public int Spacing { get; init; } = DefaultSpacing;

    /// <summary>How a row's shorter contents sit beside its tallest.</summary>
    public RowAlignment Alignment { get; init; }

    public required IReadOnlyList<InterfaceElement> Children { get; init; }
}

/// <summary><c>&lt;Shelf&gt;</c>, a row of icons to open things with. Code says what's on it.</summary>
public sealed record ShelfElement : InterfaceElement;
