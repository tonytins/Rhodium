using System.Text;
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
        return [.. reading.Xml.Children.Select((element, index) => new OutlineRow(index, element.Depth, WordsFor(element.Name), DetailOf(element)))];
    }

    /// <summary>An element's name in words, such as <c>Text Field</c>.</summary>
    public static string WordsFor(string name)
    {
        switch (name)
        {
            case "HStack":
                return "Horizontal Stack";
            case "VStack":
                return "Vertical Stack";
        }

        StringBuilder words = new();
        foreach (var letter in name)
        {
            if (words.Length > 0 && char.IsUpper(letter))
                words.Append(' ');
            words.Append(letter);
        }

        return words.ToString();
    }

    private static string DetailOf(FlatXmlElement element) =>
        element["name"] ?? element["text"] ?? element["title"] ?? element["string"] ?? element["role"] ?? "";
}
