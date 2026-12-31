using Rhodium.Interface.Documents;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Roundhouse.Designing;

/// <summary>How an attribute is changed.</summary>
public enum FieldKind
{
    /// <summary>It's typed.</summary>
    Text,

    /// <summary>It's typed, and can have more than one line.</summary>
    Lines,

    /// <summary>It's on or off.</summary>
    Flag,

    /// <summary>It's one of a few values.</summary>
    Choice,
}

/// <summary>One attribute of an element, as the inspector shows it.</summary>
/// <param name="Attribute">Its name in the text.</param>
/// <param name="Value">What the text says, or <see langword="null"/> when it's left out.</param>
public sealed record ElementField(string Attribute, FieldKind Kind, string? Value)
{
    /// <summary>What it comes to when it's left out, such as <c>8</c>, or <see langword="null"/> for nothing worth saying.</summary>
    public string? Otherwise { get; init; }

    /// <summary>What it can be, and what each is called. <see langword="null"/> leaves it out.</summary>
    public IReadOnlyList<FieldChoice> Choices { get; init; } = [];

    /// <summary>Whether it's part of the size, which is kept apart from the rest.</summary>
    public bool IsSize => Attribute is "width" or "height" or "minWidth" or "minHeight";

    /// <summary>Whether a flag is on.</summary>
    public bool IsOn => (Value ?? Otherwise) == "true";
}

/// <summary>A value to choose, and what it's called.</summary>
public sealed record FieldChoice(string? Value, string Words);

/// <summary>Which attributes each element has. It has every one Rhodium reads, apart from the edges of one with a place of its own.</summary>
public static class ElementFields
{
    private const string On = "true";
    private const string Off = "false";

    // An attribute, and what it is when it's left out: a flag's "true" or "false", or a choice's first value.
    private static readonly Dictionary<string, string[]> AttributesOf = new(StringComparer.Ordinal)
    {
        ["Window"] = ["width", "height", "resizable", "minWidth", "minHeight"],
        ["Panel"] = [],
        ["Shell"] = ["style"],
        ["Drawer"] = ["edge", "width", "height"],
        ["StatusItem"] = ["name", "title", "string", "image", "width", "height"],
        ["Style"] = ["name", "fontSize", "font", "theme", "textColor", "backgroundColor", "borderColor", "darkTextColor", "darkBackgroundColor", "darkBorderColor"],
        ["String"] = ["name", "table", "key"],
        ["Menu"] = ["name", "role", "title", "string"],
        ["MenuItem"] = ["name", "title", "string", "shortcut"],
        ["MenuSeparator"] = [],
        ["Toolbar"] = ["name", "spacing"],
        ["Sidebar"] = ["name", "spacing", "width"],
        ["Pane"] = ["name"],
        ["VStack"] = ["name", "spacing", "width"],
        ["HStack"] = ["name", "spacing", "align", "joined", "width"],
        ["Box"] = ["name", "spacing", "width"],
        ["Form"] = ["name", "spacing", "width"],
        ["Row"] = ["name", "text", "string"],
        ["Scroll"] = ["name", "spacing", "padding", "width", "height"],
        ["Tabs"] = ["name", "width", "height"],
        ["Tab"] = ["name", "text", "string"],
        ["Text"] = ["name", "text", "string", "style", "alignment", "overflow", "width", "height"],
        ["FormattedText"] = ["name", "text", "string", "style", "alignment", "overflow", "width", "height"],
        ["Button"] = ["name", "text", "string", "style", "tone", "default", "symbol", "keys", "pane", "width", "height"],
        ["Checkbox"] = ["name", "text", "string", "checked", "width", "height"],
        ["TextField"] = ["name", "text", "string", "placeholder", "placeholderString", "style", "maximumLength", "readOnly", "secure", "width", "height"],
        ["TextArea"] = ["name", "text", "string", "placeholder", "placeholderString", "style", "maximumLength", "readOnly", "follows", "frame", "output", "maximumLines", "width", "height"],
        ["List"] = ["name", "frame", "width", "height"],
        ["Grid"] = ["name", "flow", "icons", "frame", "width", "height"],
        ["Item"] = ["name", "text", "string", "detail", "icon", "color", "pane"],
        ["Popup"] = ["name", "width", "height"],
        ["Swatches"] = ["name", "width", "height"],
        ["Slider"] = ["name", "min", "max", "value", "step", "width", "height"],
        ["ProgressBar"] = ["name", "min", "max", "value", "width", "height"],
        ["Region"] = ["name", "frame", "width", "height"],
        ["Shelf"] = ["name"],
    };

    // The first of each is what it is when it's left out. An empty one leaves it out, for what has no word for that.
    private static readonly Dictionary<string, string[]> Choices = new(StringComparer.Ordinal)
    {
        ["edge"] = ["right", "left"],
        ["align"] = ["top", "center", "bottom"],
        ["alignment"] = ["left", "center", "right"],
        ["overflow"] = ["", "wrap", "shorten"],
        ["tone"] = ["standard", "alternate"],
        ["symbol"] = ["", "back", "forward", "up", "icons", "list"],
        ["flow"] = ["across", "down"],
        ["icons"] = ["small", "large"],
        ["font"] = ["", "monospace"],
        ["theme"] = ["", "dark"],
        ["role"] = ["", "file", "edit", "view", "help"],
    };

    private static readonly Dictionary<string, string> Flags = new(StringComparer.Ordinal)
    {
        ["resizable"] = Off,
        ["joined"] = Off,
        ["default"] = Off,
        ["checked"] = Off,
        ["readOnly"] = Off,
        ["secure"] = Off,
        ["follows"] = Off,
        ["output"] = Off,
        ["frame"] = On,
    };

    // The system gives these words their meaning, and a document can use them without a <Style>.
    private static readonly string[] ReadyMade = [.. InterfaceStyle.ReadyMade.Select(style => style.Name)];

    /// <summary>The elements there are fields for.</summary>
    public static IReadOnlyCollection<string> Elements => AttributesOf.Keys;

    /// <summary>Every attribute there's a field for.</summary>
    internal static IEnumerable<string> Attributes => AttributesOf.Values.SelectMany(attributes => attributes).Distinct(StringComparer.Ordinal);

    /// <summary>Every value there's a word for.</summary>
    internal static IEnumerable<string> Values => Choices.Values.SelectMany(values => values).Where(value => value.Length > 0);

    /// <summary>An element's fields, in the order they're shown.</summary>
    /// <param name="height">How tall it came out, or <see langword="null"/> when it isn't on the canvas.</param>
    public static IReadOnlyList<ElementField> For(InterfaceReading reading, int element, int? height = null)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var source = reading.Xml.Children[element];
        var isPlaced = reading.HasPlace(element);
        List<ElementField> fields = [];
        foreach (var attribute in AttributesOf[source.Name])
        {
            var value = source[attribute];

            // One with a place of its own has its size among its edges.
            if (isPlaced && attribute is "width" or "height")
                continue;

            // A sidebar's lists never have an edge.
            if (attribute == "frame" && IsInSidebar(reading, element))
                continue;
            if (Flags.TryGetValue(attribute, out var otherwise))
            {
                fields.Add(new ElementField(attribute, FieldKind.Flag, value) { Otherwise = otherwise });
            }
            else if (ChoicesFor(reading, attribute) is { } choices)
            {
                // With nothing to choose, there's nothing to show.
                if (choices.Count > 1 || value is not null)
                    fields.Add(new ElementField(attribute, FieldKind.Choice, value) { Choices = choices });
            }
            else
            {
                var kind = attribute == "text" && source.Name is "Text" or "FormattedText" or "TextArea" ? FieldKind.Lines : FieldKind.Text;
                fields.Add(new ElementField(attribute, kind, value) { Otherwise = Otherwise(reading, element, attribute, height) });
            }
        }

        return fields;
    }

    private static bool IsInSidebar(InterfaceReading reading, int element)
    {
        for (var at = element; at >= 0; at = reading.Xml.Children[at].Parent)
        {
            if (reading.Xml.Children[at].Name == "Sidebar")
                return true;
        }

        return false;
    }

    private static List<FieldChoice>? ChoicesFor(InterfaceReading reading, string attribute)
    {
        if (Choices.TryGetValue(attribute, out var values))
            return [.. values.Select((value, index) => new FieldChoice(index == 0 ? null : value, value.Length == 0 ? Words.Of("leftOut") : Words.ForChoice(value)))];

        IEnumerable<string>? names = attribute switch
        {
            "style" => Named("Style").Concat(ReadyMade).Distinct(StringComparer.Ordinal),
            "string" or "placeholderString" => Named("String"),
            "pane" => Named("Pane"),
            _ => null,
        };

        // These are what the document calls them, so they're shown as they're written.
        return names is null ? null : [new FieldChoice(null, Words.Of("leftOut")), .. names.Select(name => new FieldChoice(name, name))];

        IEnumerable<string> Named(string element) =>
            reading.Xml.Children.Where(child => child.Name == element).Select(child => child["name"]).OfType<string>();
    }

    private static string? Otherwise(InterfaceReading reading, int element, string attribute, int? height)
    {
        var source = reading.Xml.Children[element];
        var holder = source.Parent < 0 ? null : reading.Xml.Children[source.Parent].Name;
        return attribute switch
        {
            // Words from a table are what it says, though they aren't written here.
            "text" or "title" when source["string"] is not null => reading.SaysOf(element),
            "text" when source is { Name: "Text" or "FormattedText" } && source["name"] is not null => Words.Of("filledByCode"),
            "spacing" when source["joined"] != On => $"{(source.Name == "Form" ? FormElement.DefaultSpacing : StackElement.DefaultSpacing)}",
            "padding" => $"{ScrollElement.DefaultPadding}",
            "min" => "0",
            "max" => "1",
            "value" => source["min"] ?? "0",
            "maximumLength" => $"{(source.Name == "TextArea" ? TextAreaElement.DefaultMaximumLength : TextFieldElement.DefaultMaximumLength)}",
            "maximumLines" when source["output"] == On => $"{TextAreaElement.DefaultMaximumLines}",
            "fontSize" => "body",
            "minWidth" => source["width"],
            "minHeight" => source["height"],
            "width" when holder == "HStack" => Words.Of("equalShare"),
            "width" when holder is "VStack" or "Box" or "Scroll" or "Row" or "Sidebar" => Words.Of("allOfTheWidth"),
            "width" when holder == "Toolbar" => Words.Of("asWideAsItNeeds"),
            "height" when source.Name == "Drawer" => Words.Of("asTallAsTheScreen"),
            "height" when height > 0 => $"{height}",
            _ => null,
        };
    }
}
