using System.Globalization;
using System.Text;
using Rhodium.Interface.Xml;

namespace Rhodium.Interface.Documents;

/// <summary>
/// Reads a <c>.uix</c> document, as <c>docs/interface/README.md</c> describes. It gives a complete document, or says what's
/// wrong and where.
/// </summary>
public static class InterfaceReader
{
    /// <summary>The newest version of the format this reads.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The largest number a document may give, far past any screen, so that sums of them can't overflow.</summary>
    public const int LargestNumber = 16384;

    /// <summary>The largest value a slider or a progress bar can have, either side of zero.</summary>
    public const double LargestFraction = 1_000_000_000;

    /// <summary>The most characters a field or an area can be told to take.</summary>
    public const int LongestText = 1_048_576;

    /// <summary>The most a menu can hold, so that all of it fits on a screen.</summary>
    public const int MostMenuEntries = 30;

    /// <summary>The most menus a document can add, so that their titles fit across a screen.</summary>
    public const int MostMenus = 8;

    // What the desktop does with them has to work in every app.
    private static readonly Shortcut[] SystemShortcuts =
    [
        new('q', Control: true, Shift: false, Alt: false),
        new('q', Control: true, Shift: true, Alt: false),
        new('w', Control: true, Shift: false, Alt: false),
        new('m', Control: true, Shift: false, Alt: false),
        new('l', Control: true, Shift: false, Alt: true),
    ];

    // Text that can be typed or copied brings the Edit menu's own.
    private static readonly Shortcut[] EditingShortcuts =
    [
        new('z', Control: true, Shift: false, Alt: false),
        new('z', Control: true, Shift: true, Alt: false),
        new('x', Control: true, Shift: false, Alt: false),
        new('c', Control: true, Shift: false, Alt: false),
        new('v', Control: true, Shift: false, Alt: false),
        new('a', Control: true, Shift: false, Alt: false),
    ];

    /// <summary>Reads the document in a file.</summary>
    /// <param name="findString">
    /// Finds the text a <c>&lt;String&gt;</c> names by its table and key, or gives <see langword="null"/> when there's none.
    /// </param>
    /// <exception cref="InterfaceException">It isn't one this can read.</exception>
    /// <exception cref="IOException">The file couldn't be read.</exception>
    public static InterfaceDocument Load(string path, Func<int, string, string?>? findString = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Parse(File.ReadAllText(path, Encoding.UTF8), findString);
    }

    /// <summary>Reads a document from its text.</summary>
    /// <param name="findString">As for <see cref="Load"/>.</param>
    /// <exception cref="InterfaceException">It isn't one this can read.</exception>
    public static InterfaceDocument Parse(string text, Func<int, string, string?>? findString = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        FlatXmlDocument xml;
        try
        {
            xml = FlatXml.Parse(text, allowNesting: true);
        }
        catch (FlatXmlException exception)
        {
            throw new InterfaceException(exception.Reason, exception.Line);
        }

        return new Reading(xml, findString).Read();
    }

    // What an element is directly in.
    private enum Holder
    {
        Window,
        Stack,
        JoinedRow,
        Toolbar,
        Form,
        Tabs,
    }

    /// <summary>One document being read.</summary>
    private sealed class Reading(FlatXmlDocument xml, Func<int, string, string?>? findString)
    {
        private readonly Dictionary<string, InterfaceStyle> styles =
            InterfaceStyle.ReadyMade.ToDictionary(style => style.Name, StringComparer.Ordinal);
        private readonly Dictionary<string, string> strings = new(StringComparer.Ordinal);
        private readonly List<string> missingStrings = [];
        private readonly Dictionary<Shortcut, int> shortcuts = [];
        private readonly HashSet<MenuRole> roles = [];
        private readonly List<InterfaceElement?> elements = [];
        private readonly List<int> sources = [];
        private readonly HashSet<string> names = new(StringComparer.Ordinal);
        private readonly Dictionary<ButtonKey, string> keys = [];
        private readonly List<SkippedAttribute> skipped = [];
        private ButtonElement? defaultButton;
        private bool isInSidebar;
        private bool isInPane;
        private bool isInTab;
        private bool isInScroll;

        // What chooses the pane, a list, a grid, or a joined row: the line it's on, and the panes it can show.
        private (int Line, IReadOnlyList<string?> Panes)? chooser;

        public InterfaceDocument Read()
        {
            CheckRoot();

            // Styles and strings first, since a control can come before the one it names.
            HashSet<string> defined = new(StringComparer.Ordinal);
            var children = xml.ChildrenOf(FlatXmlDocument.RootIndex);
            foreach (var child in children)
            {
                if (xml.Children[child].Name == "Style")
                    ReadStyle(child, defined);
                else if (xml.Children[child].Name == "String")
                    ReadString(child);
            }

            DocumentWindow? window = null;
            List<InterfaceElement> roots = [];
            HashSet<StackKind> bars = [];
            List<InterfaceMenu> menus = [];
            foreach (var child in children)
            {
                var element = xml.Children[child];
                switch (element.Name)
                {
                    case "Style" or "String":
                        break;
                    case "Menu":
                        menus.Add(ReadMenu(child, isInMenu: false));
                        if (menus.Count > MostMenus)
                            throw new InterfaceException($"A document can have {MostMenus} menus.", menus[^1].Line);
                        break;
                    case "Window" or "Panel" or "Drawer" or "Shell" or "StatusItem" when window is not null:
                        throw new InterfaceException($"A document is for one thing, so it can't have a <{element.Name}> too.", element.Line);
                    case "Window":
                        window = ReadWindow(child);
                        break;
                    case "Panel":
                        window = ReadPanel(child);
                        break;
                    case "Drawer":
                        window = ReadDrawer(child);
                        break;
                    case "Shell":
                        window = ReadShell(child);
                        break;
                    case "StatusItem":
                        window = ReadStatusItem(child);
                        break;
                    case "Toolbar" or "Sidebar":
                        var bar = ReadBar(child);
                        if (!bars.Add(bar.Kind))
                            throw new InterfaceException($"There's more than one <{element.Name}>.", element.Line);
                        roots.Add(bar);
                        break;
                    case "Pane":
                        roots.Add(ReadPane(child));
                        break;
                    default:
                        roots.Add(ReadElement(child, Holder.Window));
                        break;
                }
            }

            CheckPanes(roots);
            CheckEditingShortcuts();

            if (window is null)
                throw new InterfaceException("There's no <Window>, <Panel>, <Drawer>, <Shell>, or <StatusItem>.", xml.Root.Line);
            CheckShelf(window.Kind, roots, menus);
            if (window.Kind is DocumentKind.Drawer or DocumentKind.StatusItem)
                CheckOpening(window, roots, menus);
            if (window.Kind == DocumentKind.Shell && roots.Find(root => root is StackElement { Kind: StackKind.Toolbar or StackKind.Sidebar }) is { } framed)
                throw new InterfaceException("A <Shell> has no frame, so it can't have a <Toolbar> or a <Sidebar>.", framed.Line);
            return new InterfaceDocument(
                window, roots, [.. elements.Select(element => element!)], menus, skipped, missingStrings, sources);
        }

        private void CheckRoot()
        {
            var root = xml.Root;
            if (root.Name != "Interface")
                throw new InterfaceException($"The document has to start with <Interface>, not <{root.Name}>.", root.Line);

            AttributeReader attributes = new(root, skipped);
            if (attributes.Text("version") is { } version)
            {
                if (!int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
                    throw attributes.Problem($"version=\"{version}\" isn't a version, such as 1.");
                if (number > SupportedVersion)
                    throw attributes.Problem($"It's version {number} of the format, and this reads up to {SupportedVersion}.");
            }

            attributes.Finish();
        }

        private DocumentWindow ReadWindow(int index)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            var width = attributes.RequiredNumber("width", minimum: 1);
            var height = attributes.RequiredNumber("height", minimum: 1);
            DocumentWindow window = new(
                width,
                height,
                attributes.Flag("resizable"),
                attributes.Number("minWidth", 1) ?? width,
                attributes.Number("minHeight", 1) ?? height);
            if (window.MinWidth > width || window.MinHeight > height)
                throw attributes.Problem("Its smallest size is bigger than its size.");
            attributes.Finish();
            return window;
        }

        // It's as big as its shelf, so it has nothing to say about itself.
        private DocumentWindow ReadPanel(int index)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            RefusePlace(attributes, "It's as big as its <Shelf>", "width", "height");
            attributes.Finish();
            return new DocumentWindow(0, 0, IsResizable: false, 0, 0) { Kind = DocumentKind.Panel };
        }

        // It's always as tall as the room it has, so a height is only the one it was drawn at.
        private DocumentWindow ReadDrawer(int index)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            var width = attributes.RequiredNumber("width", minimum: 1);
            var height = attributes.Number("height", minimum: 1) ?? 1;
            var edge = attributes.Choice("edge", DrawerEdge.Right, ("right", DrawerEdge.Right), ("left", DrawerEdge.Left));
            attributes.Finish();
            return new DocumentWindow(width, height, IsResizable: false, width, 1) { Kind = DocumentKind.Drawer, Edge = edge };
        }

        // It's as big as the screen it's on, whatever that is.
        private DocumentWindow ReadShell(int index)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            RefusePlace(attributes, "It's as big as the screen", "width", "height");
            var style = Style(attributes);
            attributes.Finish();
            return new DocumentWindow(0, 0, IsResizable: false, 0, 0) { Kind = DocumentKind.Shell, Style = style };
        }

        private DocumentWindow ReadStatusItem(int index)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            StatusFace face = new(UniqueName(attributes), Words(attributes, "title") ?? "", attributes.Text("image"));
            if (string.IsNullOrWhiteSpace(face.Title) && string.IsNullOrWhiteSpace(face.Image))
                throw attributes.Problem("A <StatusItem> needs a title or an image, or there'd be nothing to click.");
            var width = attributes.Number("width", minimum: 1);
            var height = attributes.Number("height", minimum: 1);
            attributes.Finish();
            return new DocumentWindow(width ?? 0, height ?? 0, IsResizable: false, 0, 0) { Kind = DocumentKind.StatusItem, Status = face };
        }

        // What opens at the side is over someone's work and gone with a click, so it has no frame, no menus of a window's, and no
        // button that answers a key nobody meant for it.
        private void CheckOpening(DocumentWindow window, List<InterfaceElement> roots, List<InterfaceMenu> menus)
        {
            var isDrawer = window.Kind == DocumentKind.Drawer;
            var what = isDrawer ? "<Drawer>" : "<StatusItem>";
            if (roots.Find(root => root is PaneElement or StackElement { Kind: StackKind.Toolbar or StackKind.Sidebar }) is { } frame)
                throw new InterfaceException($"A {what} can't have a <Toolbar>, a <Sidebar>, or a <Pane>.", frame.Line);
            if (elements.Find(element => element is ButtonElement button && (button.IsDefault || button.Keys.Contains(new ButtonKey(NamedKey.Escape)))) is { } answer)
                throw new InterfaceException($"A button in a {what} can't have default or the Escape key, since Escape closes it.", answer.Line);
            if (isDrawer && menus is [var menu, ..])
                throw new InterfaceException("A <Drawer> has no menus. They belong to its app's windows.", menu.Line);
            if (isDrawer)
                return;

            if (menus is [var first, ..] && roots is [var root, ..])
                throw new InterfaceException("A <StatusItem> can open menus or controls, not both.", Math.Max(first.Line, root.Line));
            if (menus.Find(menu => menu.Role is not null) is { } standard)
                throw new InterfaceException("A <StatusItem>'s menus can't have a role.", standard.Line);
            if (shortcuts.Count > 0)
                throw new InterfaceException("A <StatusItem>'s menu items can't have a shortcut, since only the window in front has those.", shortcuts.Values.First());
            if (roots.Count > 0 && window is not { Width: > 0, Height: > 0 })
                throw new InterfaceException("A <StatusItem> that opens controls needs a width and a height.", xml.Root.Line);
            if (roots.Count == 0 && (window.Width > 0 || window.Height > 0))
                throw new InterfaceException("A <StatusItem> only has a size when it opens controls.", xml.Root.Line);
            if (roots.Count == 0 && menus.Count == 0 && window.Status?.Name is null)
                throw new InterfaceException("A <StatusItem> that opens nothing needs a name, which is how code hears it's clicked.", xml.Root.Line);
        }

        // A panel is never in front, so its menus could never be seen, and nothing else would have a place on it.
        private void CheckShelf(DocumentKind kind, List<InterfaceElement> roots, List<InterfaceMenu> menus)
        {
            if (kind != DocumentKind.Panel)
            {
                if (roots.Find(root => root is ShelfElement) is { } stray)
                    throw new InterfaceException("A <Shelf> can only be on a <Panel>.", stray.Line);
                return;
            }

            if (roots.Find(root => root is not ShelfElement) is { } other)
                throw new InterfaceException("A <Panel> only has a <Shelf> on it.", other.Line);
            if (menus is [var menu, ..])
                throw new InterfaceException("A <Panel> has no menus, since it's never in front.", menu.Line);
            if (roots.Count != 1)
                throw new InterfaceException("A <Panel> needs one <Shelf>.", roots.Count > 1 ? roots[1].Line : xml.Root.Line);
        }

        private void ReadString(int index)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            var name = attributes.Name() ?? throw attributes.Problem("A <String> needs a name.");
            var table = attributes.RequiredNumber("table", 0);
            var key = attributes.Text("key") ?? throw attributes.Problem("<String> needs a key.");
            attributes.Finish();

            var text = findString?.Invoke(table, key);
            if (text is null)
                missingStrings.Add($"{table}:{key}");
            if (!strings.TryAdd(name, text ?? $"{table}:{key}"))
                throw attributes.Problem($"There's more than one string called \"{name}\".");
        }

        /// <summary>Words written in the document, or taken from a table, or <see langword="null"/> with neither.</summary>
        private string? Words(AttributeReader attributes, string literal, string table = "string")
        {
            var text = attributes.Text(literal);
            if (attributes.Text(table) is not { } name)
                return text;
            if (text is not null)
                throw attributes.Problem($"It can have {literal} or {table}, not both.");
            return strings.TryGetValue(name, out var found) ? found : throw attributes.Problem($"There's no string called \"{name}\".");
        }

        private InterfaceMenu ReadMenu(int index, bool isInMenu)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            var name = UniqueName(attributes);
            var role = attributes.Choice<MenuRole?>("role", null,
                ("file", MenuRole.File), ("edit", MenuRole.Edit), ("view", MenuRole.View), ("help", MenuRole.Help));
            var title = Words(attributes, "title");
            if (role is { } known)
            {
                if (isInMenu)
                    throw attributes.Problem("Only a menu in the menu bar can have a role.");
                if (title is not null)
                    throw attributes.Problem("Its role gives it a title, so it can't have one of its own.");
                if (!roles.Add(known))
                    throw attributes.Problem("There's already a menu with that role.");
            }
            else if (string.IsNullOrWhiteSpace(title))
            {
                throw attributes.Problem(isInMenu ? "A submenu needs a title." : "A <Menu> needs a title or a role.");
            }

            attributes.Finish();
            var contents = xml.ChildrenOf(index);
            if (contents.Length == 0)
                throw attributes.Problem("A <Menu> needs something in it.");
            if (contents.Length > MostMenuEntries)
                throw attributes.Problem($"It holds {contents.Length} things, and a menu can hold {MostMenuEntries}.");
            return new InterfaceMenu(name, title ?? "", role, [.. contents.Select(ReadMenuEntry)], attributes.Line);
        }

        private MenuEntry ReadMenuEntry(int index)
        {
            var source = xml.Children[index];
            if (source.Name == "Menu")
                return ReadMenu(index, isInMenu: true);

            AttributeReader attributes = new(source, skipped);
            RefuseContents(index);
            switch (source.Name)
            {
                case "MenuSeparator":
                    attributes.Finish();
                    return new MenuSeparator(attributes.Line);
                case "MenuItem":
                    var name = UniqueName(attributes)
                        ?? throw attributes.Problem("A <MenuItem> needs a name, which is how code hears it's chosen.");
                    var title = Words(attributes, "title");
                    if (string.IsNullOrWhiteSpace(title))
                        throw attributes.Problem("A <MenuItem> needs a title.");
                    var shortcut = attributes.Shortcut("shortcut");
                    if (shortcut is { } own && SystemShortcuts.Contains(own))
                        throw attributes.Problem($"{own} is the system's.");
                    if (shortcut is { } keys && !shortcuts.TryAdd(keys, attributes.Line))
                        throw attributes.Problem($"{keys} already chooses something else.");
                    attributes.Finish();
                    return new MenuItem(name, title, shortcut, attributes.Line);
                default:
                    throw attributes.Problem($"A <{source.Name}> can't be in a menu.");
            }
        }

        private string? UniqueName(AttributeReader attributes)
        {
            var name = attributes.Name();
            return name is null || names.Add(name) ? name : throw attributes.Problem($"There's more than one thing called \"{name}\".");
        }

        private void ReadStyle(int index, HashSet<string> defined)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            var name = attributes.Name() ?? throw attributes.Problem("A <Style> needs a name.");
            if (!defined.Add(name))
                throw attributes.Problem($"There's more than one style called \"{name}\".");

            InterfaceStyle style = new(name)
            {
                TextColor = attributes.Color("textColor"),
                BackgroundColor = attributes.Color("backgroundColor"),
                BorderColor = attributes.Color("borderColor"),
                DarkTextColor = attributes.Color("darkTextColor"),
                DarkBackgroundColor = attributes.Color("darkBackgroundColor"),
                DarkBorderColor = attributes.Color("darkBorderColor"),
                FontSize = attributes.Size("fontSize"),
                IsMonospace = attributes.Choice("font", false, ("monospace", true)),
                IsDark = attributes.Choice("theme", false, ("dark", true)),
            };
            styles[name] = styles.TryGetValue(name, out var readyMade) ? style.Over(readyMade) : style;
            attributes.Finish();
        }

        // Keeps the next element's place, for the one at an index in the XML.
        private int KeepPlace(int source)
        {
            elements.Add(null);
            sources.Add(source);
            return elements.Count - 1;
        }

        // What's in the title bar, or down the side. The window places it, so it has no place of its own.
        private StackElement ReadBar(int index)
        {
            var place = KeepPlace(index);
            AttributeReader attributes = new(xml.Children[index], skipped);
            var isSidebar = xml.Children[index].Name == "Sidebar";
            RefusePlace(attributes, "The window places it", isSidebar ? ["height"] : ["width", "height"]);
            isInSidebar = isSidebar;
            StackElement bar = new()
            {
                Line = attributes.Line,
                Index = place,
                Kind = isSidebar ? StackKind.Sidebar : StackKind.Toolbar,
                Name = UniqueName(attributes),
                Width = isSidebar ? attributes.RequiredNumber("width", (StackElement.SidebarPadding * 2) + 1) : null,
                Spacing = attributes.Number("spacing", 0) ?? StackElement.DefaultSpacing,
                Alignment = isSidebar ? RowAlignment.Top : RowAlignment.Center,
                Children = [.. xml.ChildrenOf(index).Select(child => ReadElement(child, isSidebar ? Holder.Stack : Holder.Toolbar))],
            };
            isInSidebar = false;
            if (bar.Children.Count == 0)
                throw attributes.Problem($"A <{xml.Children[index].Name}> needs something in it.");
            if (!isSidebar && bar.Children.OfType<TextFieldElement>().Count() > 1)
                throw attributes.Problem("A <Toolbar> can have one <TextField>.");
            attributes.Finish();
            elements[place] = bar;
            return bar;
        }

        private PaneElement ReadPane(int index)
        {
            var place = KeepPlace(index);
            AttributeReader attributes = new(xml.Children[index], skipped);
            isInPane = true;
            PaneElement pane = new()
            {
                Line = attributes.Line,
                Index = place,
                Name = UniqueName(attributes) ?? throw attributes.Problem("A <Pane> needs a name, which is how an <Item> or a <Button> shows it."),
                Children = [.. xml.ChildrenOf(index).Select(child => ReadElement(child, Holder.Window))],
            };
            isInPane = false;
            attributes.Finish();
            elements[place] = pane;
            return pane;
        }

        // A pane that nothing shows could never be seen, and choosing one that isn't there would show an empty window.
        private void CheckPanes(List<InterfaceElement> roots)
        {
            var panes = roots.OfType<PaneElement>().ToList();
            var (line, chosen) = chooser ?? (0, []);
            foreach (var pane in panes)
            {
                if (!chosen.Contains(pane.Name))
                    throw new InterfaceException($"No <Item> or <Button> shows the pane \"{pane.Name}\".", pane.Line);
            }

            foreach (var name in chosen)
            {
                if (!panes.Exists(pane => pane.Name == name))
                    throw new InterfaceException($"There's no pane called \"{name}\".", line);
            }
        }

        private void CheckEditingShortcuts()
        {
            if (!elements.Exists(element => element is TextEntryElement))
                return;
            foreach (var (shortcut, line) in shortcuts)
            {
                if (EditingShortcuts.Contains(shortcut))
                    throw new InterfaceException($"{shortcut} is the Edit menu's, in a window with a text field or area.", line);
            }
        }

        private InterfaceElement ReadElement(int index, Holder holder)
        {
            // Its place is kept before what it holds is read, so elements stay in the order they're written.
            var place = KeepPlace(index);

            var source = xml.Children[index];
            AttributeReader attributes = new(source, skipped);
            if (holder == Holder.JoinedRow && source.Name != "Button")
                throw attributes.Problem("Only a <Button> can be in a joined row.");
            if (holder == Holder.Toolbar && source.Name is not ("Button" or "TextField" or "Text" or "HStack"))
                throw attributes.Problem($"A <{source.Name}> can't be in a <Toolbar>.");

            if (holder == Holder.Form && source.Name != "Row")
                throw attributes.Problem($"A <Form> holds <Row>s, not a <{source.Name}>.");

            if (holder == Holder.Tabs && source.Name != "Tab")
                throw attributes.Problem($"A <Tabs> holds <Tab>s, not a <{source.Name}>.");

            InterfaceElement element = source.Name switch
            {
                "Text" or "FormattedText" => ReadText(index, place, attributes),
                "Button" => ReadButton(index, place, attributes),
                "TextField" => ReadTextField(index, place, attributes, holder == Holder.Toolbar),
                "TextArea" => ReadTextArea(index, place, attributes),
                "List" or "Grid" => ReadItems(index, place, attributes),
                "Popup" => new PopupElement { Line = attributes.Line, Index = place, Items = ReadContents(index) },
                "Swatches" => ReadSwatches(index, place, attributes),
                "Checkbox" => ReadCheckbox(index, place, attributes),
                "Form" => ReadForm(index, place, attributes),
                "Row" when holder == Holder.Form => ReadRow(index, place, attributes),
                "Row" => throw attributes.Problem("A <Row> can only be in a <Form>."),
                "Scroll" => ReadScroll(index, place, attributes),
                "Tabs" => ReadTabs(index, place, attributes),
                "Tab" when holder == Holder.Tabs => ReadTab(index, place, attributes),
                "Tab" => throw attributes.Problem("A <Tab> can only be in <Tabs>."),
                "Slider" or "ProgressBar" => ReadRange(index, place, attributes),
                "Region" => ReadRegion(index, place, attributes),
                "Shelf" when holder == Holder.Window && !isInPane && !isInTab => ReadShelf(index, place, attributes),
                "Shelf" => throw attributes.Problem("A <Shelf> can only be directly in <Interface>."),
                "VStack" or "HStack" or "Box" => ReadStack(index, place, attributes, holder),
                "Window" or "Panel" or "Drawer" or "StatusItem" or "Style" or "String" or "Menu" or "Toolbar" or "Sidebar" or "Pane" =>
                    throw attributes.Problem($"A <{source.Name}> can only be directly in <Interface>."),
                "Item" => throw attributes.Problem("An <Item> can only be in a <List>, a <Grid>, a <Popup>, or <Swatches>."),
                _ => throw attributes.Problem($"<{source.Name}> isn't something this can read."),
            };

            element = Place(element is TabElement ? element : element with { Name = UniqueName(attributes) }, attributes, holder);
            if (element is TextEntryElement or ChoiceElement or CheckboxElement or SliderElement or RegionElement or ShelfElement && element.Name is null)
                throw attributes.Problem($"A <{source.Name}> needs a name, which is how code uses it.");
            if (element is (RegionElement or ScrollElement or TabsElement or GridElement { FlowsDown: true }) and { Height: null } and not { Y: not null, Bottom: not null })
                throw attributes.Problem($"A <{source.Name}> needs a height, since {WhyNoHeight(element)}.");
            if (element is ButtonElement button)
            {
                if (button.Pane is not null && holder != Holder.JoinedRow)
                    throw attributes.Problem("Only a <Button> in a joined row can show a pane.");
                CheckButton(button, attributes);
            }

            attributes.Finish();
            elements[place] = element;
            return element;
        }

        private static string WhyNoHeight(InterfaceElement element) => element switch
        {
            ScrollElement => "what it holds can be longer than it is",
            TabsElement => "it stays the same size whichever tab shows",
            GridElement => "it fills one before it starts another column",
            _ => "what's drawn in it doesn't give it one",
        };

        private static void RefusePlace(AttributeReader attributes, string who, params ReadOnlySpan<string> others)
        {
            foreach (var name in (string[])["x", "y", "right", "bottom", .. others])
            {
                if (attributes.Text(name) is not null)
                    throw attributes.Problem($"{who}, so it can't have {name}.");
            }
        }

        private static InterfaceElement Place(InterfaceElement element, AttributeReader attributes, Holder holder)
        {
            if (element is ShelfElement)
            {
                RefusePlace(attributes, "Its panel places it", "width", "height");
                return element;
            }

            if (element is RowElement)
            {
                RefusePlace(attributes, "Its form places it", "width", "height");
                return element;
            }

            if (element is TabElement)
            {
                RefusePlace(attributes, "It fills its <Tabs>", "width", "height");
                return element;
            }

            element = element with { Width = attributes.Number("width", 0), Height = attributes.Number("height", 0) };
            if (element is FormElement && element.Height is not null)
                throw attributes.Problem("A form is as tall as what it holds, so it can't have a height.");
            if (element is StackElement && element.Height is not null)
                throw attributes.Problem("A stack is as tall as what it holds, so it can't have a height.");

            if (holder != Holder.Window)
            {
                RefusePlace(attributes, "Its stack places it");
                return element;
            }

            element = element with
            {
                X = attributes.Number("x", -LargestNumber),
                Y = attributes.Number("y", -LargestNumber),
                Right = attributes.Number("right", -LargestNumber),
                Bottom = attributes.Number("bottom", -LargestNumber),
            };
            var across = (element.X is null ? 0 : 1) + (element.Right is null ? 0 : 1) + (element.Width is null ? 0 : 1);
            if (across != 2)
                throw attributes.Problem("It needs two of x, right, and width.");
            if (element.Y is null && element.Bottom is null)
                throw attributes.Problem("It needs a y or a bottom.");
            if (element is { Y: not null, Bottom: not null, Height: not null })
                throw attributes.Problem("Its y and bottom give it a height, so it can't have one of its own.");
            if (element is FormElement { Y: not null, Bottom: not null })
                throw attributes.Problem("A form is as tall as what it holds, so it can't have a y and a bottom.");
            if (element is StackElement { Y: not null, Bottom: not null })
                throw attributes.Problem("A stack is as tall as what it holds, so it can't have a y and a bottom.");
            return element;
        }

        private TextElement ReadText(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            return new TextElement
            {
                Line = attributes.Line,
                Index = place,
                IsFormatted = xml.Children[index].Name == "FormattedText",
                Text = Words(attributes, "text") ?? "",
                Style = Style(attributes),
                Alignment = attributes.Choice("alignment", TextAlignment.Left,
                    ("left", TextAlignment.Left), ("center", TextAlignment.Center), ("right", TextAlignment.Right)),
                Overflow = attributes.Choice("overflow", TextOverflow.None,
                    ("wrap", TextOverflow.Wrap), ("shorten", TextOverflow.Shorten)),
            };
        }

        private ButtonElement ReadButton(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            return new ButtonElement
            {
                Line = attributes.Line,
                Index = place,
                Text = Words(attributes, "text") ?? "",
                Style = Style(attributes),
                Pane = attributes.Text("pane"),
                Tone = attributes.Choice("tone", ButtonTone.Standard,
                    ("standard", ButtonTone.Standard), ("alternate", ButtonTone.Alternate)),
                IsDefault = attributes.Flag("default"),
                Keys = attributes.Keys("keys"),
                Symbol = attributes.Choice<Symbol?>("symbol", null,
                    ("back", Symbol.Back), ("forward", Symbol.Forward), ("up", Symbol.Up), ("icons", Symbol.Icons), ("list", Symbol.List)),
            };
        }

        private TextFieldElement ReadTextField(int index, int place, AttributeReader attributes, bool isInToolbar)
        {
            RefuseContents(index);
            TextFieldElement field = new()
            {
                Line = attributes.Line,
                Index = place,
                Text = Words(attributes, "text") ?? "",
                Style = Style(attributes),
                Placeholder = Words(attributes, "placeholder", "placeholderString") ?? "",
                MaximumLength = MaximumLength(attributes, TextFieldElement.DefaultMaximumLength),
                IsReadOnly = attributes.Flag("readOnly"),
                IsSecure = attributes.Flag("secure"),
                IsInToolbar = isInToolbar,
            };
            return field.Text.Contains('\n') ? throw attributes.Problem("A <TextField> has one line.") : field;
        }

        private TextAreaElement ReadTextArea(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            var showsOutput = attributes.Flag("output");
            var maximumLines = attributes.Number("maximumLines", 1);
            if (maximumLines is not null && !showsOutput)
                throw attributes.Problem("maximumLines is for a <TextArea> with output=\"true\".");
            return new TextAreaElement
            {
                ShowsOutput = showsOutput,
                MaximumLines = maximumLines ?? TextAreaElement.DefaultMaximumLines,
                Line = attributes.Line,
                Index = place,
                Text = Words(attributes, "text") ?? "",
                Style = Style(attributes),
                Placeholder = Words(attributes, "placeholder", "placeholderString") ?? "",
                MaximumLength = MaximumLength(attributes, TextAreaElement.DefaultMaximumLength),
                IsReadOnly = attributes.Flag("readOnly"),
                Follows = attributes.Flag("follows"),
                HasFrame = attributes.Flag("frame", otherwise: true),
            };
        }

        private static int MaximumLength(AttributeReader attributes, int otherwise)
        {
            if (attributes.Text("maximumLength") is not { } text)
                return otherwise;
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var length) && length is > 0 and <= LongestText
                ? length
                : throw attributes.Problem($"maximumLength=\"{text}\" has to be from 1 to {LongestText}.");
        }

        private ItemsElement ReadItems(int index, int place, AttributeReader attributes)
        {
            var items = ReadContents(index);
            var hasFrame = !isInSidebar && attributes.Flag("frame", otherwise: true);
            ItemsElement element = xml.Children[index].Name == "List"
                ? new ListElement { Line = attributes.Line, Index = place, Items = items, HasFrame = hasFrame, IsInSidebar = isInSidebar }
                : new GridElement
                {
                    Line = attributes.Line,
                    Index = place,
                    Items = items,
                    HasFrame = hasFrame,
                    IsLarge = attributes.Choice("icons", false, ("small", false), ("large", true)),
                    FlowsDown = attributes.Choice("flow", false, ("across", false), ("down", true)),
                };

            ChoosePanes([.. items.Select(item => item.Pane)], "<Item>", attributes);
            return element;
        }

        private List<InterfaceItem> ReadContents(int index)
        {
            HashSet<string> known = new(StringComparer.Ordinal);
            List<InterfaceItem> items = [];
            foreach (var child in xml.ChildrenOf(index))
            {
                items.Add(ReadItem(child, known));
                if (items[^1].Pane is not null && xml.Children[index].Name is not ("List" or "Grid"))
                    throw new InterfaceException("Only an <Item> in a <List> or a <Grid> can show a pane.", xml.Children[child].Line);
            }

            return items;
        }

        private SwatchesElement ReadSwatches(int index, int place, AttributeReader attributes)
        {
            var items = ReadContents(index);
            return items.TrueForAll(item => item.Color is not null)
                ? new SwatchesElement { Line = attributes.Line, Index = place, Items = items }
                : throw attributes.Problem("Every <Item> in <Swatches> needs a color.");
        }

        private CheckboxElement ReadCheckbox(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            CheckboxElement checkbox = new()
            {
                Line = attributes.Line,
                Index = place,
                Text = Words(attributes, "text") ?? "",
                IsChecked = attributes.Flag("checked"),
            };
            return string.IsNullOrWhiteSpace(checkbox.Text) ? throw attributes.Problem("A <Checkbox> needs text, which is what it turns on.") : checkbox;
        }

        private FormElement ReadForm(int index, int place, AttributeReader attributes) => new()
        {
            Line = attributes.Line,
            Index = place,
            Spacing = attributes.Number("spacing", 0) ?? FormElement.DefaultSpacing,
            Rows = [.. xml.ChildrenOf(index).Select(child => (RowElement)ReadElement(child, Holder.Form))],
        };

        // Its name is text like any other, so whatever draws or reads out text has it already.
        private RowElement ReadRow(int index, int place, AttributeReader attributes)
        {
            TextElement? label = null;
            if (Words(attributes, "text") is { } words)
            {
                label = new TextElement { Line = attributes.Line, Index = KeepPlace(index), Text = words, Alignment = TextAlignment.Right };
                elements[label.Index] = label;
            }

            return new RowElement
            {
                Line = attributes.Line,
                Index = place,
                Label = label,
                Children = [.. xml.ChildrenOf(index).Select(child => ReadElement(child, Holder.Stack))],
            };
        }

        private ScrollElement ReadScroll(int index, int place, AttributeReader attributes)
        {
            if (isInScroll)
                throw attributes.Problem("A <Scroll> can't be in another, since the wheel could only turn one of them.");
            isInScroll = true;
            ScrollElement scroll = new()
            {
                Line = attributes.Line,
                Index = place,
                Spacing = attributes.Number("spacing", 0) ?? StackElement.DefaultSpacing,
                Padding = attributes.Number("padding", 0) ?? ScrollElement.DefaultPadding,
                Children = [.. xml.ChildrenOf(index).Select(child => ReadElement(child, Holder.Stack))],
            };
            isInScroll = false;
            return scroll.Children.Count > 0 ? scroll : throw attributes.Problem("A <Scroll> needs something in it.");
        }

        private TabsElement ReadTabs(int index, int place, AttributeReader attributes)
        {
            if (isInTab)
                throw attributes.Problem("There can't be <Tabs> in a tab.");
            List<TabElement> tabs = [.. xml.ChildrenOf(index).Select(child => (TabElement)ReadElement(child, Holder.Tabs))];
            var keys = tabs.Where(tab => tab.Key is not null).GroupBy(tab => tab.Key).FirstOrDefault(same => same.Count() > 1);
            if (keys is not null)
                throw new InterfaceException($"There's already a tab called \"{keys.Key}\" here.", keys.Last().Line);
            return tabs.Count == 0
                ? throw attributes.Problem("A <Tabs> needs a <Tab>.")
                : new TabsElement
                {
                    Line = attributes.Line,
                    Index = place,
                    Tabs = tabs,
                    Items = [.. tabs.Select(tab => new InterfaceItem(tab.Key, tab.Text))],
                };
        }

        private TabElement ReadTab(int index, int place, AttributeReader attributes)
        {
            var text = Words(attributes, "text");
            if (string.IsNullOrWhiteSpace(text))
                throw attributes.Problem("A <Tab> needs text, which is what its button says.");
            isInTab = true;
            TabElement tab = new()
            {
                Line = attributes.Line,
                Index = place,
                Key = attributes.Name(),
                Text = text,
                Children = [.. xml.ChildrenOf(index).Select(child => ReadElement(child, Holder.Window))],
            };
            isInTab = false;
            return tab;
        }

        // One thing chooses the pane, and it's always in sight, so every pane can be got to and got out of.
        private void ChoosePanes(IReadOnlyList<string?> panes, string of, AttributeReader attributes)
        {
            var shown = panes.Count(pane => pane is not null);
            if (shown == 0)
                return;
            if (shown < panes.Count)
                throw attributes.Problem($"Either every {of} in it shows a pane, or none does.");
            if (isInPane)
                throw attributes.Problem("It's in a pane, so choosing another could hide it for good.");
            if (isInTab)
                throw attributes.Problem("It's in a tab, so it could be out of sight. A pane is chosen from outside of them.");
            if (chooser is { } other)
                throw attributes.Problem($"What's on line {other.Line} already chooses the pane.");
            chooser = (attributes.Line, panes);
        }

        private InterfaceItem ReadItem(int index, HashSet<string> known)
        {
            var source = xml.Children[index];
            AttributeReader attributes = new(source, skipped);
            if (source.Name != "Item")
                throw attributes.Problem($"It holds <Item>s, not a <{source.Name}>.");
            RefuseContents(index);
            var name = attributes.Name();
            if (name is not null && !known.Add(name))
                throw attributes.Problem($"There's already an item called \"{name}\" here.");
            var text = Words(attributes, "text");
            if (string.IsNullOrWhiteSpace(text))
                throw attributes.Problem("An <Item> needs text.");
            InterfaceItem item = new(name, text, attributes.Text("detail") ?? "", attributes.Text("icon"), attributes.Text("pane"), attributes.Color("color"));
            attributes.Finish();
            return item;
        }

        private RangeElement ReadRange(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            var minimum = attributes.Fraction("min") ?? 0;
            var maximum = attributes.Fraction("max") ?? 1;
            if (minimum >= maximum)
                throw attributes.Problem("Its min has to be below its max.");
            var value = attributes.Fraction("value") ?? minimum;
            if (value < minimum || value > maximum)
                throw attributes.Problem("Its value has to be from its min to its max.");
            if (xml.Children[index].Name == "ProgressBar")
                return new ProgressBarElement { Line = attributes.Line, Index = place, Minimum = minimum, Maximum = maximum, Value = value };

            var step = attributes.Fraction("step");
            if (step is { } given && (given <= 0 || given > maximum - minimum))
                throw attributes.Problem("Its step has to be above 0, and no bigger than from its min to its max.");
            return new SliderElement { Line = attributes.Line, Index = place, Minimum = minimum, Maximum = maximum, Value = value, Step = step };
        }

        private RegionElement ReadRegion(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            return new RegionElement { Line = attributes.Line, Index = place, HasFrame = attributes.Flag("frame", otherwise: true) };
        }

        private ShelfElement ReadShelf(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            return new ShelfElement { Line = attributes.Line, Index = place };
        }

        private void CheckButton(ButtonElement button, AttributeReader attributes)
        {
            if (button.Name is not { } name)
                throw attributes.Problem("A <Button> needs a name, which is how code hears it's pressed.");

            if (button.IsDefault && defaultButton is not null)
                throw attributes.Problem($"\"{defaultButton.Name}\" is already the default button.");
            if (button.IsDefault)
                defaultButton = button;

            foreach (var key in button.Keys)
            {
                if (!keys.TryAdd(key, name))
                    throw attributes.Problem($"The key {key} already presses \"{keys[key]}\".");
            }
        }

        private StackElement ReadStack(int index, int place, AttributeReader attributes, Holder holder)
        {
            var kind = xml.Children[index].Name switch
            {
                "HStack" => StackKind.Row,
                "Box" => StackKind.Box,
                _ => StackKind.Column,
            };
            foreach (var name in (ReadOnlySpan<string>)["align", "joined"])
            {
                if (kind != StackKind.Row && attributes.Text(name) is not null)
                    throw attributes.Problem($"Only an <HStack> can have {name}.");
            }

            var isJoined = attributes.Flag("joined");
            if (isJoined && attributes.Text("spacing") is not null)
                throw attributes.Problem("Joined buttons touch, so it can't have spacing.");
            if (holder == Holder.Toolbar && !isJoined)
                throw attributes.Problem("An <HStack> in a <Toolbar> has to be joined.");

            List<InterfaceElement> children =
                [.. xml.ChildrenOf(index).Select(child => ReadElement(child, isJoined ? Holder.JoinedRow : Holder.Stack))];
            for (var child = 0; isJoined && child < children.Count; child++)
            {
                var button = (ButtonElement)children[child] with { Joins = (child > 0, child < children.Count - 1) };
                elements[button.Index] = children[child] = button;
                if (button.IsDefault)
                    defaultButton = button;
            }

            if (isJoined)
                ChoosePanes([.. children.Select(child => ((ButtonElement)child).Pane)], "<Button>", attributes);

            return new StackElement
            {
                Line = attributes.Line,
                Index = place,
                Kind = kind,

                // They share the edge between them.
                Spacing = isJoined ? -1 : attributes.Number("spacing", 0) ?? StackElement.DefaultSpacing,
                Alignment = attributes.Choice("align", RowAlignment.Top,
                    ("top", RowAlignment.Top), ("center", RowAlignment.Center), ("bottom", RowAlignment.Bottom)),
                Children = children,
            };
        }

        private InterfaceStyle? Style(AttributeReader attributes)
        {
            if (attributes.Text("style") is not { } name)
                return null;
            return styles.TryGetValue(name, out var style) ? style : throw attributes.Problem($"There's no style called \"{name}\".");
        }

        private void RefuseContents(int index)
        {
            var contents = xml.ChildrenOf(index);
            if (contents.Length > 0)
                throw new InterfaceException($"<{xml.Children[index].Name}> can't hold anything.", xml.Children[contents[0]].Line);
        }
    }
}
