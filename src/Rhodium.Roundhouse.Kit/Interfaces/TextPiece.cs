using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Interfaces;

/// <summary>What a piece of an interface's text is, which decides its colour.</summary>
public enum TextPieceKind
{
    Element,
    Attribute,
    Value,
    Comment,
}

/// <summary>A piece of an interface's text with a colour of its own.</summary>
public readonly record struct TextPiece(TextPieceKind Kind, FlatXmlSpan Span)
{
    /// <summary>
    /// The pieces of a text, in order. They come from the reader that read it, so nothing else has to agree with it about what's what.
    /// </summary>
    public static IReadOnlyList<TextPiece> In(InterfaceReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        List<TextPiece> pieces = [];
        foreach (var element in reading.Xml.Children.Prepend(reading.Xml.Root))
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
        for (var start = 0; (start = reading.Text.IndexOf("<!--", start, StringComparison.Ordinal)) >= 0;)
        {
            var end = reading.Text.IndexOf("-->", start + 4, StringComparison.Ordinal) + 3;
            pieces.Add(new(TextPieceKind.Comment, Between(start, end)));
            start = end;
        }

        return [.. pieces.OrderBy(piece => piece.Span.Start)];
    }

    private static FlatXmlSpan Between(int start, int end) => new(start, end - start);
}
