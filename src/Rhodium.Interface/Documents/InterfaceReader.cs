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

    /// <summary>Reads the document in a file.</summary>
    /// <exception cref="InterfaceException">It isn't one this can read.</exception>
    /// <exception cref="IOException">The file couldn't be read.</exception>
    public static InterfaceDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Parse(File.ReadAllText(path, Encoding.UTF8));
    }

    /// <summary>Reads a document from its text.</summary>
    /// <exception cref="InterfaceException">It isn't one this can read.</exception>
    public static InterfaceDocument Parse(string text)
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

        return new Reading(xml).Read();
    }

    /// <summary>One document being read.</summary>
    private sealed class Reading(FlatXmlDocument xml)
    {
        private readonly Dictionary<string, InterfaceStyle> styles =
            InterfaceStyle.ReadyMade.ToDictionary(style => style.Name, StringComparer.Ordinal);
        private readonly List<InterfaceElement?> elements = [];
        private readonly HashSet<string> names = new(StringComparer.Ordinal);
        private readonly Dictionary<ButtonKey, string> keys = [];
        private readonly List<SkippedAttribute> skipped = [];
        private ButtonElement? defaultButton;

        public InterfaceDocument Read()
        {
            CheckRoot();

            // Styles first, since a control can come before the style it names.
            HashSet<string> defined = new(StringComparer.Ordinal);
            var children = xml.ChildrenOf(FlatXmlDocument.RootIndex);
            foreach (var child in children)
            {
                if (xml.Children[child].Name == "Style")
                    ReadStyle(child, defined);
            }

            (int Width, int Height)? window = null;
            List<InterfaceElement> roots = [];
            foreach (var child in children)
            {
                var element = xml.Children[child];
                switch (element.Name)
                {
                    case "Style":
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

            if (window is not { } size)
                throw new InterfaceException("There's no <Window>.", xml.Root.Line);
            return new InterfaceDocument(size.Width, size.Height, roots, [.. elements.Select(element => element!)], skipped);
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

        private (int Width, int Height) ReadWindow(int index)
        {
            AttributeReader attributes = new(xml.Children[index], skipped);
            RefuseContents(index);
            var size = (attributes.RequiredNumber("width", minimum: 1), attributes.RequiredNumber("height", minimum: 1));
            attributes.Finish();
            return size;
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
                "Window" or "Style" => throw attributes.Problem($"A <{source.Name}> can't be in a stack."),
                _ => throw attributes.Problem($"<{source.Name}> isn't something this can read."),
            };

            element = Place(element with { Name = attributes.Name() }, attributes, isInStack);
            if (element.Name is { } name && !names.Add(name))
                throw attributes.Problem($"There's more than one element called \"{name}\".");
            if (element is ButtonElement button)
                CheckButton(button, attributes);
            attributes.Finish();
            elements[place] = element;
            return element;
        }

        private static InterfaceElement Place(InterfaceElement element, AttributeReader attributes, bool isInStack)
        {
            if (isInStack)
            {
                foreach (var name in (ReadOnlySpan<string>)["x", "y"])
                {
                    if (attributes.Text(name) is not null)
                        throw attributes.Problem($"Its stack places it, so it can't have {name}.");
                }

                return element with { Width = attributes.Number("width", 0), Height = Height() };
            }

            return element with
            {
                X = attributes.RequiredNumber("x", -LargestNumber),
                Y = attributes.RequiredNumber("y", -LargestNumber),
                Width = attributes.RequiredNumber("width", 0),
                Height = Height(),
            };

            int? Height() => element is not StackElement || attributes.Text("height") is null
                ? attributes.Number("height", 0)
                : throw attributes.Problem("A stack is as tall as what it holds, so it can't have a height.");
        }

        private TextElement ReadText(int index, int place, AttributeReader attributes)
        {
            RefuseContents(index);
            return new TextElement
            {
                Line = attributes.Line,
                Index = place,
                IsFormatted = xml.Children[index].Name == "FormattedText",
                Text = attributes.Text("text") ?? "",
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
                Text = attributes.Text("text") ?? "",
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
