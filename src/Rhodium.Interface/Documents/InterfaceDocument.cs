namespace Rhodium.Interface.Documents;

/// <summary>Why a document couldn't be read, and where.</summary>
public sealed class InterfaceException(string reason, int line) : FormatException($"line {line}: {reason}")
{
    public int Line { get; } = line;

    /// <summary>What's wrong, without the line.</summary>
    public string Reason { get; } = reason;
}

/// <summary>An attribute the reader didn't know and skipped, which may be a typo.</summary>
public sealed record SkippedAttribute(string Element, string Attribute, int Line)
{
    public override string ToString() => $"line {Line}: <{Element}> has no {Attribute}, so it was skipped.";
}

/// <summary>What an interface opens as.</summary>
public enum DocumentKind
{
    /// <summary><c>&lt;Window&gt;</c>.</summary>
    Window,

    /// <summary><c>&lt;Panel&gt;</c>, a strip at the bottom of the screen that's as big as the shelf on it.</summary>
    Panel,

    /// <summary><c>&lt;Drawer&gt;</c>, which slides in from a side of the screen and is as tall as there's room for.</summary>
    Drawer,

    /// <summary><c>&lt;Shell&gt;</c>, which has the whole screen and no frame.</summary>
    Shell,

    /// <summary><c>&lt;StatusItem&gt;</c>, at the right of the menu bar. What's in the document opens under it.</summary>
    StatusItem,
}

/// <summary>Which side of the screen a drawer comes from.</summary>
public enum DrawerEdge
{
    Right,
    Left,
}

/// <summary>What a status item is in the menu bar, before anything opens under it.</summary>
/// <param name="Name">What code hears when it's clicked, for one that opens nothing itself.</param>
/// <param name="Image">A picture in the app's resources, or <see langword="null"/>.</param>
public sealed record StatusFace(string? Name, string Title, string? Image);

/// <summary>The window an interface is for. Its size is what's inside it, without the title bar.</summary>
/// <param name="MinWidth">The narrowest it can be made.</param>
/// <param name="MinHeight">The shortest it can be made.</param>
public sealed record DocumentWindow(int Width, int Height, bool IsResizable, int MinWidth, int MinHeight)
{
    /// <summary>What it is, since not everything with a size is a window.</summary>
    public DocumentKind Kind { get; init; }

    /// <summary>Where a drawer comes from.</summary>
    public DrawerEdge Edge { get; init; }

    /// <summary>What a shell screen looks like behind its controls, or <see langword="null"/> for the system's own look.</summary>
    public InterfaceStyle? Style { get; init; }

    /// <summary>What a status item shows in the menu bar, or <see langword="null"/> for anything else.</summary>
    public StatusFace? Status { get; init; }
}

/// <summary>An interface as its document describes it: complete, checked, and never changed after it's read.</summary>
public sealed class InterfaceDocument
{
    private readonly IReadOnlyList<int> sources;

    internal InterfaceDocument(
        DocumentWindow window, IReadOnlyList<InterfaceElement> roots, IReadOnlyList<InterfaceElement> elements,
        IReadOnlyList<InterfaceMenu> menus, IReadOnlyList<SkippedAttribute> skipped, IReadOnlyList<string> missingStrings,
        IReadOnlyList<int> sources)
    {
        this.sources = sources;
        Window = window;
        Menus = menus;
        MissingStrings = missingStrings;
        Roots = [.. roots.Where(root => root is not StackElement { Kind: StackKind.Toolbar or StackKind.Sidebar })];
        Toolbar = roots.OfType<StackElement>().FirstOrDefault(root => root.Kind == StackKind.Toolbar);
        Sidebar = roots.OfType<StackElement>().FirstOrDefault(root => root.Kind == StackKind.Sidebar);
        Elements = elements;
        Skipped = skipped;
    }

    /// <summary>The window it's for.</summary>
    public DocumentWindow Window { get; }

    /// <summary>The menus it adds to the menu bar, in the order they're written.</summary>
    public IReadOnlyList<InterfaceMenu> Menus { get; }

    /// <summary>What's in its title bar, or <see langword="null"/> for the title alone.</summary>
    public StackElement? Toolbar { get; }

    /// <summary>What's down its left, or <see langword="null"/>.</summary>
    public StackElement? Sidebar { get; }

    /// <summary>What's in the window directly, in the order it's written. Its toolbar and sidebar aren't.</summary>
    public IReadOnlyList<InterfaceElement> Roots { get; }

    /// <summary>Every element, what stacks and panes hold included. An element's index is its place here.</summary>
    public IReadOnlyList<InterfaceElement> Elements { get; }

    /// <summary>
    /// Which of the text's elements one was read from: its index in <see cref="Xml.FlatXmlDocument.Children"/>, for whatever edits the text.
    /// A row and the words beside it are read from the same one.
    /// </summary>
    public int SourceOf(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return sources[element.Index];
    }

    /// <summary>What the reader skipped. Worth showing whoever wrote the document.</summary>
    public IReadOnlyList<SkippedAttribute> Skipped { get; }

    /// <summary>The strings it names that no table has, as <c>table:key</c>, which is also what's shown in their place.</summary>
    public IReadOnlyList<string> MissingStrings { get; }

    /// <summary>Finds a menu item, or a submenu, by its name, however deep it is.</summary>
    public MenuEntry? FindMenuEntry(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Find(Menus);

        MenuEntry? Find(IReadOnlyList<MenuEntry> entries)
        {
            foreach (var entry in entries)
            {
                var found = entry switch
                {
                    MenuItem item when item.Name == name => entry,
                    InterfaceMenu menu when menu.Name == name => entry,
                    InterfaceMenu menu => Find(menu.Entries),
                    _ => null,
                };
                if (found is not null)
                    return found;
            }

            return null;
        }
    }

    /// <summary>Finds an element by its name.</summary>
    public InterfaceElement? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (var element in Elements)
        {
            if (element.Name == name)
                return element;
        }

        return null;
    }
}
