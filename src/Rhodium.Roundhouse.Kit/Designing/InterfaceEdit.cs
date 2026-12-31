using Rhodium.Interface.Documents;
using Rhodium.Interface.Xml;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Xml;

namespace Rhodium.Roundhouse.Designing;

/// <summary>What an interface's text would become. Nothing is changed by making one.</summary>
/// <param name="Text">The whole text.</param>
/// <param name="Chosen">The element to choose afterwards, by its place in the new text.</param>
/// <param name="Refusal">Why Rhodium wouldn't read it, so it can't be made, or <see langword="null"/>.</param>
public sealed record InterfaceEdit(string Text, int Chosen, string? Refusal)
{
    // What each of these is called is how the rest of the document finds it.
    private static readonly Dictionary<string, string[]> NamedBy = new(StringComparer.Ordinal)
    {
        ["Style"] = ["style"],
        ["String"] = ["string", "placeholderString"],
        ["Pane"] = ["pane"],
    };

    // Words are written in the document or taken from a table, and never both.
    private static readonly (string Written, string Named)[] EitherOr = [("text", "string"), ("title", "string"), ("placeholder", "placeholderString")];

    /// <summary>Changes an attribute, or leaves it out with <see langword="null"/>. Whatever goes by an old name follows it to the new one.</summary>
    public static InterfaceEdit Set(InterfaceReading reading, int element, string attribute, string? value)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var source = reading.Xml.Children[element];
        List<(int Element, string Attribute, string? Value)> changes = [];
        if (value is not null)
        {
            foreach (var (written, named) in EitherOr)
            {
                if (attribute == written || attribute == named)
                    changes.Add((element, attribute == written ? named : written, null));
            }
        }

        changes.Add((element, attribute, value));
        if (attribute == "name" && value is not null && source["name"] is { } before && NamedBy.TryGetValue(source.Name, out var users))
        {
            for (var index = 0; index < reading.Xml.Children.Count; index++)
                changes.AddRange(users.Where(user => reading.Xml.Children[index][user] == before).Select(user => (index, user, (string?)value)));
        }

        return Changed(reading, element, changes);
    }

    /// <summary>Changes which edges hold an element across, and leaves it where it is.</summary>
    /// <param name="place">Where it is now.</param>
    public static InterfaceEdit HoldAcross(InterfaceReading reading, int element, ElementPlace place, Hold hold)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var source = reading.Xml.Children[element];
        return ElementPlace.Across(source) == hold
            ? new InterfaceEdit(reading.Text, element, null)
            : Changed(reading, element,
            [
                (element, "x", hold == Hold.Far ? null : $"{place["x"]}"),
                (element, "right", hold == Hold.Near ? null : $"{place["right"]}"),
                (element, "width", hold == Hold.Both ? null : source["width"] ?? $"{place["width"]}"),
            ]);
    }

    /// <summary>Changes which edges hold an element down the page, and leaves it where it is.</summary>
    /// <param name="place">Where it is now.</param>
    public static InterfaceEdit HoldDown(InterfaceReading reading, int element, ElementPlace place, Hold hold)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var source = reading.Xml.Children[element];
        var before = ElementPlace.Down(source);
        if (before == hold)
            return new InterfaceEdit(reading.Text, element, null);

        // Both edges gave it a height, so it keeps that one. Otherwise it's as tall as it was going to be.
        var height = hold == Hold.Both ? null : before == Hold.Both ? $"{place["height"]}" : source["height"];
        return Changed(reading, element,
        [
            (element, "y", hold == Hold.Far ? null : $"{place["y"]}"),
            (element, "bottom", hold == Hold.Near ? null : $"{place["bottom"]}"),
            (element, "height", height),
        ]);
    }

    /// <summary>
    /// Adds something from the palette: into what's chosen, if it holds things, or else after it. Outside every stack, it starts near the
    /// corner, with a place of its own.
    /// </summary>
    public static InterfaceEdit Add(InterfaceReading reading, int chosen, PaletteItem item)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(item);
        if (reading.Document.Window.Kind == DocumentKind.Panel)
            return new InterfaceEdit(reading.Text, chosen, Words.Of("panelIsFull"));
        var xml = reading.Xml;
        var (parent, index) = PlaceBy(xml, chosen);
        var isPlaced = parent == FlatXmlEditor.Root || xml.Children[parent].Name is "Pane" or "Tab";
        var written = item.For(xml, isPlaced ? [.. xml.ChildrenOf(parent).Select(child => xml.Children[child])] : null);
        var text = FlatXmlEditor.InsertElement(reading.Text, xml, index, written, parent);

        // A status item has a size only when it opens controls, so its first control brings one.
        if (reading.Document.Window is { Kind: DocumentKind.StatusItem, Width: 0, Height: 0 } && reading.Document.Menus.Count == 0)
        {
            var kind = reading.KindElement;
            text = With(text, kind + (index <= kind ? 1 : 0), "width", "260");
            text = With(text, kind + (index <= kind ? 1 : 0), "height", "120");
        }

        return Checked(reading, text, index);
    }

    /// <summary>Removes an element, with everything in it.</summary>
    public static InterfaceEdit Remove(InterfaceReading reading, int element)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var xml = reading.Xml;
        var parent = xml.Children[element].Parent;
        var kind = reading.KindElement;
        kind = kind > element ? kind - (xml.End(element) - element) : kind;
        var text = FlatXmlEditor.RemoveElement(reading.Text, xml, element);

        // Its size goes with the last control it opens.
        if (reading.Document.Window.Kind == DocumentKind.StatusItem && reading.Document.Roots is [var last] && reading.Document.SourceOf(last) == element)
            text = With(With(text, kind, "width", null), kind, "height", null);
        return Checked(reading, text, parent >= 0 ? parent : kind);
    }

    /// <summary>Moves an element one place among those beside it: 1 is later, and -1 is earlier.</summary>
    /// <returns>The edit, or <see langword="null"/> when there's nothing on that side.</returns>
    public static InterfaceEdit? Move(InterfaceReading reading, int element, int by)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var xml = reading.Xml;
        var row = xml.ChildrenOf(xml.Children[element].Parent);
        var to = Array.IndexOf(row, element) + by;
        if (to < 0 || to >= row.Length)
            return null;
        var chosen = by < 0 ? row[to] : element + (xml.End(row[to]) - row[to]);
        return Checked(reading, FlatXmlEditor.MoveElement(reading.Text, xml, element, row[to]), chosen);
    }

    // An element inside something that isn't a stack, such as an item in a list, has nowhere beside it. Its list does.
    private static (int Parent, int Index) PlaceBy(FlatXmlDocument xml, int chosen)
    {
        for (var at = chosen; at >= 0; at = xml.Children[at].Parent)
        {
            if (Holds(xml.Children[at].Name))
                return (at, xml.End(at));
            if (xml.Children[at].Parent is >= 0 and var parent && Holds(xml.Children[parent].Name))
                return (parent, xml.End(at));
        }

        return (FlatXmlEditor.Root, xml.Children.Count);
    }

    private static bool Holds(string name) => name is "HStack" or "VStack" or "Box" or "Scroll" or "Row" or "Tab" or "Pane" or "Toolbar" or "Sidebar";

    // None of these moves an element, so each is still where it was in the list for the next.
    private static InterfaceEdit Changed(InterfaceReading reading, int element, IEnumerable<(int Element, string Attribute, string? Value)> changes)
    {
        var text = changes.Aggregate(reading.Text, (text, change) => With(text, change.Element, change.Attribute, change.Value));
        return Checked(reading, text, element);
    }

    private static string With(string text, int element, string attribute, string? value)
    {
        var xml = FlatXml.Parse(text, allowNesting: true);
        return value is null
            ? FlatXmlEditor.RemoveAttribute(text, xml, element, attribute)
            : FlatXmlEditor.SetAttribute(text, xml, element, attribute, value);
    }

    private static InterfaceEdit Checked(InterfaceReading reading, string text, int chosen) => new(text, chosen, reading.WhyNot(text));
}
