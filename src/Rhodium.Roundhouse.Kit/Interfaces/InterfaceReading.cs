using Rhodium.Interface.Documents;
using Rhodium.Interface.Strings;
using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Interfaces;

/// <summary>What's wrong with an interface's text, and where.</summary>
public sealed record InterfaceMistake(string Reason, int Line);

/// <summary>An interface's text as Rhodium's own reader has it, with where each element is written.</summary>
/// <remarks>Elements go by their place in the text, counting from 0, with those that aren't on the screen counted too, such as a style.</remarks>
public sealed class InterfaceReading
{
    private readonly InterfaceElement?[] shown;

    private InterfaceReading(string text, FlatXmlDocument xml, InterfaceDocument document, IReadOnlyList<string> tableProblems)
    {
        (Text, Xml, Document) = (text, xml, document);
        shown = new InterfaceElement?[xml.Children.Count];

        // A row comes before the words beside it, which are read from the same place.
        foreach (var element in document.Elements)
            shown[document.SourceOf(element)] ??= element;
        Notes =
        [
            .. document.Skipped.Select(skipped => Sentence(skipped.ToString())),
            .. document.MissingStrings.Select(missing => $"There's no text for {missing}."),
            .. tableProblems.Select(problem => Sentence(problem)),
        ];
    }

    public string Text { get; }

    public FlatXmlDocument Xml { get; }

    public InterfaceDocument Document { get; }

    /// <summary>What the reader made do with, such as an attribute it skipped.</summary>
    public IReadOnlyList<string> Notes { get; }

    /// <summary>Reads a text.</summary>
    /// <param name="strings">The words its strings name.</param>
    /// <returns>What it says, or what's wrong with it.</returns>
    public static (InterfaceReading? Reading, InterfaceMistake? Mistake) Read(string text, StringTables strings)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(strings);
        try
        {
            var document = InterfaceReader.Parse(text, strings.Find);
            return (new InterfaceReading(text, FlatXml.Parse(text, allowNesting: true), document, strings.Problems), null);
        }
        catch (InterfaceException exception)
        {
            return (null, new InterfaceMistake(exception.Reason, exception.Line));
        }
    }

    /// <summary>What an element is on the screen, or <see langword="null"/> for one that's never there.</summary>
    public InterfaceElement? ShownAs(int element) => shown[element];

    /// <summary>The element that says what kind of interface it is, such as <c>&lt;Window&gt;</c>.</summary>
    public int KindElement
    {
        get
        {
            for (var index = 0; index < Xml.Children.Count; index++)
            {
                if (Xml.Children[index] is { Depth: 0, Name: "Window" or "Panel" or "Drawer" or "Shell" or "StatusItem" })
                    return index;
            }

            throw new InvalidOperationException("The reader accepted an interface with no kind.");
        }
    }

    /// <summary>Where an element is written, with what's in it.</summary>
    public FlatXmlSpan SpanOf(int element) => Xml.Children[element].Source!.Span;

    /// <summary>The innermost element written around a place in the text, or <see langword="null"/>.</summary>
    public int? ElementAt(int offset)
    {
        for (var index = Xml.Children.Count - 1; index >= 0; index--)
        {
            var span = SpanOf(index);
            if (offset >= span.Start && offset <= span.End)
                return index;
        }

        return null;
    }

    private static string Sentence(string words) => char.ToUpperInvariant(words[0]) + words[1..];
}
