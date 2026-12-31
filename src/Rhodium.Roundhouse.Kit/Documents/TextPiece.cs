using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Documents;

/// <summary>What a piece of a text is, which decides its colour. The names are an element's, and Lua's words share the colours.</summary>
public enum TextPieceKind
{
    Element,
    Attribute,
    Value,
    Comment,
}

/// <summary>A piece of a text with a colour of its own.</summary>
public readonly record struct TextPiece(TextPieceKind Kind, FlatXmlSpan Span)
{
    /// <summary>
    /// The pieces of an XML text, in order. They come from the reader that read it, so nothing else has to agree with it about what's what.
    /// </summary>
    public static IReadOnlyList<TextPiece> In(string text, FlatXmlDocument xml)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(xml);
        List<TextPiece> pieces = [];
        foreach (var element in xml.Children.Prepend(xml.Root))
        {
            var source = element.Source!;
            pieces.Add(new(TextPieceKind.Element, Between(source.Span.Start + 1, source.NameEnd)));
            foreach (var attribute in source.Attributes)
            {
                pieces.Add(new(TextPieceKind.Attribute, new(attribute.Span.Start, attribute.Name.Length)));

                // The quotes go with what's in them.
                pieces.Add(new(TextPieceKind.Value, Between(attribute.Value.Start - 1, attribute.Value.End + 1)));
            }

            if (source.CloseStart is { } close)
                pieces.Add(new(TextPieceKind.Element, new(close + 2, element.Name.Length)));
        }

        // The reader refuses a < in a value, so this only ever begins a comment.
        for (var start = 0; (start = text.IndexOf("<!--", start, StringComparison.Ordinal)) >= 0;)
        {
            var end = text.IndexOf("-->", start + 4, StringComparison.Ordinal) + 3;
            pieces.Add(new(TextPieceKind.Comment, Between(start, end)));
            start = end;
        }

        return [.. pieces.OrderBy(piece => piece.Span.Start)];
    }

    private static FlatXmlSpan Between(int start, int end) => new(start, end - start);
}
