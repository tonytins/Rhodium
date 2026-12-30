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
/// <param name="Color">What a swatch shows, and a large grid in place of an icon. <see langword="null"/> for neither.</param>
public sealed record InterfaceItem(
    string? Name, string Text, string Detail = "", string? Icon = null, string? Pane = null, ColorValue? Color = null);

/// <summary>Things to choose one of.</summary>
public abstract record ChoiceElement : InterfaceElement
{
    /// <summary>What it holds until code changes it.</summary>
    public required IReadOnlyList<InterfaceItem> Items { get; init; }
}

/// <summary><c>&lt;Popup&gt;</c>, a button that says what's chosen, and opens the rest as a menu.</summary>
public sealed record PopupElement : ChoiceElement;

/// <summary><c>&lt;Swatches&gt;</c>, a row of colours.</summary>
public sealed record SwatchesElement : ChoiceElement;

/// <summary>Things to choose one of that are all in sight, with a name each.</summary>
public abstract record ItemsElement : ChoiceElement
{
    public bool HasFrame { get; init; } = true;
}

/// <summary><c>&lt;List&gt;</c>, a row for each thing.</summary>
public sealed record ListElement : ItemsElement
{
    /// <summary>Whether it's in a sidebar, whose colour it takes.</summary>
    public bool IsInSidebar { get; init; }
}

/// <summary><c>&lt;Grid&gt;</c>, an icon for each thing, with its name below.</summary>
public sealed record GridElement : ItemsElement
{
    /// <summary>Whether its icons are big enough to show pictures.</summary>
    public bool IsLarge { get; init; }

    /// <summary>Whether it fills a column before the next. It never scrolls then, so what holds more than fits is up to code.</summary>
    public bool FlowsDown { get; init; }
}

/// <summary><c>&lt;Checkbox&gt;</c>, something that's on or off, with what it is beside it.</summary>
public sealed record CheckboxElement : LabelledElement
{
    /// <summary>Whether it starts on.</summary>
    public bool IsChecked { get; init; }
}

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

/// <summary><c>&lt;Form&gt;</c>, rows of a name and its controls. The names share a column, as wide as the longest.</summary>
public sealed record FormElement : InterfaceElement
{
    public const int DefaultSpacing = 10;

    public int Spacing { get; init; } = DefaultSpacing;

    public required IReadOnlyList<RowElement> Rows { get; init; }
}

/// <summary><c>&lt;Row&gt;</c>, a line of a form.</summary>
public sealed record RowElement : InterfaceElement
{
    /// <summary>The room between things in one row, which belong together.</summary>
    public const int Spacing = 4;

    /// <summary>What its controls are for, or <see langword="null"/> when they say so themselves.</summary>
    public TextElement? Label { get; init; }

    public required IReadOnlyList<InterfaceElement> Children { get; init; }
}

/// <summary><c>&lt;Scroll&gt;</c>, a column that can be longer than its room.</summary>
public sealed record ScrollElement : InterfaceElement
{
    /// <summary>The room around what it holds, unless it says.</summary>
    public const int DefaultPadding = 12;

    public int Spacing { get; init; } = StackElement.DefaultSpacing;

    public int Padding { get; init; } = DefaultPadding;

    public required IReadOnlyList<InterfaceElement> Children { get; init; }
}

/// <summary><c>&lt;Tabs&gt;</c>, a box that shows one of its tabs at a time, with a button for each on its top edge.</summary>
/// <remarks>Its items are its tabs' names and labels, so it's chosen from as anything else is.</remarks>
public sealed record TabsElement : ChoiceElement
{
    public required IReadOnlyList<TabElement> Tabs { get; init; }
}

/// <summary><c>&lt;Tab&gt;</c>, what a <c>&lt;Tabs&gt;</c> shows while it's chosen.</summary>
public sealed record TabElement : InterfaceElement
{
    /// <summary>What code hears when it's chosen, or <see langword="null"/>. As with an item, it's only told from its neighbours'.</summary>
    public string? Key { get; init; }

    public required string Text { get; init; }

    /// <summary>What's in it. Each has a place of its own, measured from the room inside the box.</summary>
    public required IReadOnlyList<InterfaceElement> Children { get; init; }
}

/// <summary><c>&lt;Pane&gt;</c>, a page of the window that shows while the item for it is chosen.</summary>
public sealed record PaneElement : InterfaceElement
{
    /// <summary>What's on it. Each has a place of its own, as if it were in the window directly.</summary>
    public required IReadOnlyList<InterfaceElement> Children { get; init; }
}
