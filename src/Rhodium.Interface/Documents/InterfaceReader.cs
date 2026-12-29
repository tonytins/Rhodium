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

    /// <summary>One document being read.</summary>
    private sealed class Reading(FlatXmlDocument xml, Func<int, string, string?>? findString)
    {
        private readonly Dictionary<string, InterfaceStyle> styles =
            InterfaceStyle.ReadyMade.ToDictionary(style => style.Name, StringComparer.Ordinal);
        private readonly Dictionary<string, string> strings = new(StringComparer.Ordinal);
        private readonly List<string> missingStrings = [];
        private readonly HashSet<Shortcut> shortcuts = [];
        private readonly HashSet<MenuRole> roles = [];
        private readonly List<InterfaceElement?> elements = [];
        private readonly HashSet<string> names = new(StringComparer.Ordinal);
        private readonly Dictionary<ButtonKey, string> keys = [];
        private readonly List<SkippedAttribute> skipped = [];
        private ButtonElement? defaultButton;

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
                    case "Window" when window is not null:
                        throw new InterfaceException("There's more than one <Window>.", element.Line);
                    case "Window":
                        window = ReadWindow(child);
                        break;
                    default:
                        roots.Add(ReadElement(child, isInStack: false));
                        break;
                }
            }

            if (window is null)
                throw new InterfaceException("There's no <Window>.", xml.Root.Line);
            return new InterfaceDocument(
                window, roots, [.. elements.Select(element => element!)], menus, skipped, missingStrings);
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
                attributes.Choice("resizable", false, ("true", true), ("false", false)),
                attributes.Number("minWidth", 1) ?? width,
                attributes.Number("minHeight", 1) ?? height);
            if (window.MinWidth > width || window.MinHeight > height)
                throw attributes.Problem("Its smallest size is bigger than its size.");
            attributes.Finish();
            return window;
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
        private string? Words(AttributeReader attributes, string literal)
        {
            var text = attributes.Text(literal);
            if (attributes.Text("string") is not { } name)
                return text;
            if (text is not null)
                throw attributes.Problem($"It can have {literal} or string, not both.");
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
                    if (shortcut is { } keys && !shortcuts.Add(keys))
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
            };
            styles[name] = styles.TryGetValue(name, out var readyMade) ? style.Over(readyMade) : style;
            attributes.Finish();
        }

        private InterfaceElement ReadElement(int index, bool isInStack)
        {
            // Its place is kept before what it holds is read, so elements stay in the order they're written.
            var place = elements.Count;
            elements.Add(null);

            var source = xml.Children[index];
            AttributeReader attributes = new(source, skipped);
            InterfaceElement element = source.Name switch
            {
                "Text" or "FormattedText" => ReadText(index, place, attributes),
                "Button" => ReadButton(index, place, attributes),
                "VStack" or "HStack" => ReadStack(index, place, attributes),
                "Window" or "Style" or "String" or "Menu" => throw attributes.Problem($"A <{source.Name}> can't be in a stack."),
                _ => throw attributes.Problem($"<{source.Name}> isn't something this can read."),
            };

            element = Place(element with { Name = UniqueName(attributes) }, attributes, isInStack);
            if (element is ButtonElement button)
                CheckButton(button, attributes);
            attributes.Finish();
            elements[place] = element;
            return element;
        }

        private static InterfaceElement Place(InterfaceElement element, AttributeReader attributes, bool isInStack)
        {
            element = element with { Width = attributes.Number("width", 0), Height = attributes.Number("height", 0) };
            if (element is StackElement && element.Height is not null)
                throw attributes.Problem("A stack is as tall as what it holds, so it can't have a height.");

            if (isInStack)
            {
                foreach (var name in (ReadOnlySpan<string>)["x", "y", "right", "bottom"])
                {
                    if (attributes.Text(name) is not null)
                        throw attributes.Problem($"Its stack places it, so it can't have {name}.");
                }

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
                Tone = attributes.Choice("tone", ButtonTone.Standard,
                    ("standard", ButtonTone.Standard), ("alternate", ButtonTone.Alternate)),
                IsDefault = attributes.Choice("default", false, ("true", true), ("false", false)),
                Keys = attributes.Keys("keys"),
            };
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

        private StackElement ReadStack(int index, int place, AttributeReader attributes)
        {
            var isRow = xml.Children[index].Name == "HStack";
            if (!isRow && attributes.Text("align") is not null)
                throw attributes.Problem("Only an <HStack> can have align.");

            return new StackElement
            {
                Line = attributes.Line,
                Index = place,
                IsRow = isRow,
                Spacing = attributes.Number("spacing", 0) ?? StackElement.DefaultSpacing,
                Alignment = attributes.Choice("align", RowAlignment.Top,
                    ("top", RowAlignment.Top), ("center", RowAlignment.Center), ("bottom", RowAlignment.Bottom)),
                Children = [.. xml.ChildrenOf(index).Select(child => ReadElement(child, isInStack: true))],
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
