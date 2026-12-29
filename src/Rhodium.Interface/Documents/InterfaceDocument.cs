namespace Rhodium.Interface.Documents;

/// <summary>Why a document couldn't be read, and where.</summary>
public sealed class InterfaceException(string reason, int line) : FormatException($"line {line}: {reason}")
{
    public int Line { get; } = line;

    /// <summary>What's wrong, without the line.</summary>
    public string Reason { get; } = reason;
}

/// <summary>An attribute the reader didn't know and skipped, which may be a typo.</summary>
public sealed record SkippedAttribute(string Element, string Attribute, int Line)
{
    public override string ToString() => $"line {Line}: <{Element}> has no {Attribute}, so it was skipped.";
}

/// <summary>An interface as its document describes it: complete, checked, and never changed after it's read.</summary>
public sealed class InterfaceDocument
{
    internal InterfaceDocument(
        int width, int height, IReadOnlyList<InterfaceElement> roots, IReadOnlyList<InterfaceElement> elements,
        IReadOnlyList<SkippedAttribute> skipped)
    {
        Width = width;
        Height = height;
        Roots = roots;
        Elements = elements;
        Skipped = skipped;
    }

    /// <summary>The window's width, without its frame.</summary>
    public int Width { get; }

    /// <summary>The window's height, without its frame or title bar.</summary>
    public int Height { get; }

    /// <summary>What's in the window directly, in the order it's written.</summary>
    public IReadOnlyList<InterfaceElement> Roots { get; }

    /// <summary>Every element, what stacks hold included. An element's index is its place here.</summary>
    public IReadOnlyList<InterfaceElement> Elements { get; }

    /// <summary>What the reader skipped. Worth showing whoever wrote the document.</summary>
    public IReadOnlyList<SkippedAttribute> Skipped { get; }

    /// <summary>Finds an element by its name.</summary>
    public InterfaceElement? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (var element in Elements)
        {
            if (element.Name == name)
                return element;
        }

        return null;
    }
}
