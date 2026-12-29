namespace Rhodium.Interface.Documents;

/// <summary>Something text is typed into.</summary>
public abstract record TextEntryElement : LabelledElement
{
    /// <summary>What it shows while there's nothing in it.</summary>
    public string Placeholder { get; init; } = "";

    /// <summary>The most characters that can be typed into it. Code can go past it.</summary>
    public required int MaximumLength { get; init; }

    /// <summary>Whether its text can only be read and copied.</summary>
    public bool IsReadOnly { get; init; }
}

/// <summary><c>&lt;TextField&gt;</c>, one line of text.</summary>
public sealed record TextFieldElement : TextEntryElement
{
    public const int DefaultMaximumLength = 256;

    /// <summary>Whether it hides what's in it.</summary>
    public bool IsSecure { get; init; }

    /// <summary>Whether it's in the title bar, where it stands for the title and goes back to it unless Enter is pressed.</summary>
    public bool IsInToolbar { get; init; }
}

/// <summary><c>&lt;TextArea&gt;</c>, any number of lines.</summary>
public sealed record TextAreaElement : TextEntryElement
{
    public const int DefaultMaximumLength = 65536;

    public const int DefaultMaximumLines = 2000;

    /// <summary>Whether it stays at the end as code adds to it.</summary>
    public bool Follows { get; init; }

    public bool HasFrame { get; init; } = true;

    /// <summary>
    /// Whether what code adds to it is output: it can be read and copied, and only what's typed after it can be changed.
    /// </summary>
    public bool ShowsOutput { get; init; }

    /// <summary>How many lines of output it keeps. Past that, the oldest go.</summary>
    public int MaximumLines { get; init; } = DefaultMaximumLines;
}

/// <summary><c>&lt;Item&gt;</c>, a row in a list or a cell in a grid.</summary>
/// <param name="Name">What code hears when it's chosen, or <see langword="null"/> when its place is enough.</param>
/// <param name="Detail">What's at the right of a list's row. A grid has no room for it.</param>
/// <param name="Icon">A picture in the app's resources, or <see langword="null"/>.</param>
/// <param name="Pane">The pane it shows while it's chosen, or <see langword="null"/>.</param>
public sealed record InterfaceItem(string? Name, string Text, string Detail = "", string? Icon = null, string? Pane = null);

/// <summary>Things to choose one of.</summary>
public abstract record ItemsElement : InterfaceElement
{
    /// <summary>What it holds until code changes it.</summary>
    public required IReadOnlyList<InterfaceItem> Items { get; init; }

    public bool HasFrame { get; init; } = true;
}

/// <summary><c>&lt;List&gt;</c>, a row for each thing.</summary>
public sealed record ListElement : ItemsElement
{
    /// <summary>Whether it's in a sidebar, whose colour it takes.</summary>
    public bool IsInSidebar { get; init; }
}

/// <summary><c>&lt;Grid&gt;</c>, an icon for each thing, with its name below.</summary>
public sealed record GridElement : ItemsElement;

/// <summary>A number between two others.</summary>
public abstract record RangeElement : InterfaceElement
{
    public double Minimum { get; init; }

    public double Maximum { get; init; } = 1;

    /// <summary>Where it starts.</summary>
    public double Value { get; init; }
}

/// <summary><c>&lt;Slider&gt;</c>, a number someone can drag.</summary>
public sealed record SliderElement : RangeElement
{
    /// <summary>What it moves by, or <see langword="null"/> to stop anywhere.</summary>
    public double? Step { get; init; }
}

/// <summary><c>&lt;ProgressBar&gt;</c>, how far along something is.</summary>
public sealed record ProgressBarElement : RangeElement;

/// <summary><c>&lt;Region&gt;</c>, which shows what code draws in it.</summary>
public sealed record RegionElement : InterfaceElement
{
    public bool HasFrame { get; init; } = true;
}

/// <summary><c>&lt;Pane&gt;</c>, a page of the window that shows while the item for it is chosen.</summary>
public sealed record PaneElement : InterfaceElement
{
    /// <summary>What's on it. Each has a place of its own, as if it were in the window directly.</summary>
    public required IReadOnlyList<InterfaceElement> Children { get; init; }
}
