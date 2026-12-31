using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Interfaces;

/// <summary>An element in the outline.</summary>
/// <param name="Element">Its place in the text.</param>
/// <param name="Depth">How many elements it's inside.</param>
/// <param name="Kind">What it is, in words.</param>
/// <param name="Detail">What tells it from the others like it, or empty.</param>
public sealed record OutlineRow(int Element, int Depth, string Kind, string Detail)
{
    public static IReadOnlyList<OutlineRow> For(InterfaceReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        return [.. reading.Xml.Children.Select((element, index) => new OutlineRow(index, element.Depth, Words.ForElement(element.Name), DetailOf(element)))];
    }

    private static string DetailOf(FlatXmlElement element) =>
        element["name"] ?? element["text"] ?? element["title"] ?? element["string"] ?? element["role"] ?? "";
}
