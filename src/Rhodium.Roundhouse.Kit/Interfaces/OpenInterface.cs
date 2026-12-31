using Rhodium.Roundhouse.Designing;
using Rhodium.Interface.Xml;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Files;

namespace Rhodium.Roundhouse.Interfaces;

/// <summary>
/// The interface someone is working on. Its outline is its elements, and choosing one there, in its text, or on the canvas is the same.
/// </summary>
public sealed class OpenInterface : OpenDocument
{
    private readonly SystemFiles system;

    private OpenInterface(OpenFile file, SystemFiles system)
        : base(file)
    {
        this.system = system;
        Home = InterfaceHome.Of(file.Path, system);
        Read();
        Chosen = Reading?.KindElement;
    }

    public InterfaceHome Home { get; }

    /// <summary>What the text says, or the last thing it said. It's <see langword="null"/> when nothing could be read since it was opened.</summary>
    public InterfaceReading? Reading { get; private set; }

    public override IReadOnlyList<string> Notes => Reading?.Notes ?? [];

    public override IReadOnlyList<TextPiece>? Pieces => Reading?.Text == File.Text ? TextPiece.In(Reading.Text, Reading.Xml) : null;

    public override IReadOnlyList<OutlineRow> Outline => Reading is null ? [] : OutlineRow.For(Reading);

    /// <summary>The whole of the chosen element's opening tag, which can be on several lines.</summary>
    public override FlatXmlSpan? ChosenText
    {
        get
        {
            if (Reading is null || Chosen is not { } chosen)
                return null;
            var source = Reading.Xml.Children[chosen].Source!;
            var end = source.Attributes.Count > 0 ? source.Attributes[^1].Span.End : source.NameEnd;
            return new FlatXmlSpan(source.Span.Start, end - source.Span.Start);
        }
    }

    /// <exception cref="OpenFileException">The file can't be worked on.</exception>
    public static OpenInterface Open(string path, SystemFiles system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return new OpenInterface(OpenFile.Open(path), system);
    }

    /// <summary>Makes an edit someone chose rather than typed, as one step to undo. One that was refused isn't made.</summary>
    /// <returns>Whether it was made.</returns>
    public bool Make(InterfaceEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (Mistake is not null || edit.Refusal is not null)
            return false;
        File.Change(edit.Text);
        Choose(edit.Chosen);
        return true;
    }

    public override void Read()
    {
        (var reading, Mistake) = InterfaceReading.Read(File.Text, Home.OpenStrings());
        if (reading is null)
            return;
        Reading = reading;
        if (Chosen >= reading.Xml.Children.Count)
            Chosen = reading.KindElement;
    }

    public override void Choose(int element)
    {
        if (Mistake is not null || Reading is null)
            return;
        ArgumentOutOfRangeException.ThrowIfNegative(element);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(element, Reading.Xml.Children.Count);
        Chosen = element;
    }

    // Just inside the opening tag, so the caret is in the element and not in what's before it.
    public override int PlaceOf(int row) => Reading!.SpanOf(row).Start + 1;

    /// <summary>Whether its words, its pictures, or whose it is may have changed.</summary>
    public override bool HasChangedAround() => Home.HasChanged();

    public override void ChooseAt(int offset)
    {
        if (Mistake is null && Reading?.ElementAt(offset) is { } element)
            Chosen = element;
    }

    /// <summary>Draws it, as it was last read.</summary>
    /// <returns>The canvas, or why there can't be one.</returns>
    public (InterfaceCanvas? Canvas, string? Problem) Draw(CanvasOptions options)
    {
        if (Reading is null)
            return (null, null);
        var (canvas, problem) = InterfaceCanvas.Make(Reading, Home, system, options);
        if (canvas is not null && Chosen is { } chosen && canvas.PlaceOf(chosen).IsEmpty)
            canvas.Reveal(chosen);
        return (canvas, problem);
    }
}
