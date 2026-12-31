using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Files;

namespace Rhodium.Roundhouse.Interfaces;

/// <summary>
/// The interface someone is working on: its file, what the text says, and which element is chosen. The text is the only copy. While it has a
/// mistake in it, what it last said is still here.
/// </summary>
public sealed class OpenInterface
{
    private readonly SystemFiles system;

    private OpenInterface(OpenFile file, SystemFiles system)
    {
        (File, this.system) = (file, system);
        Home = InterfaceHome.Of(file.Path, system);
        Read();
        Chosen = Reading?.KindElement;
        file.Edited += _ => Read();
    }

    public OpenFile File { get; }

    public InterfaceHome Home { get; }

    /// <summary>What the text says, or the last thing it said. It's <see langword="null"/> when nothing could be read since it was opened.</summary>
    public InterfaceReading? Reading { get; private set; }

    /// <summary>What's wrong with the text as it is now, or <see langword="null"/>.</summary>
    public InterfaceMistake? Mistake { get; private set; }

    /// <summary>The element that's chosen, by its place in the text of <see cref="Reading"/>.</summary>
    public int? Chosen { get; private set; }

    /// <exception cref="OpenFileException">The file can't be worked on.</exception>
    public static OpenInterface Open(string path, SystemFiles system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return new OpenInterface(OpenFile.Open(path), system);
    }

    /// <summary>Takes the text as it is after someone typed.</summary>
    /// <param name="caret">Where they're typing, which is in what's chosen from then on.</param>
    public void Type(string text, int caret, TimeSpan now)
    {
        if (text == File.Text)
            return;
        File.Type(text, now);
        Read();
        ChooseAt(caret);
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

    /// <summary>Reads the text again, such as when the words or the pictures it names may have changed.</summary>
    public void Read()
    {
        (var reading, Mistake) = InterfaceReading.Read(File.Text, Home.OpenStrings());
        if (reading is null)
            return;
        Reading = reading;
        if (Chosen >= reading.Xml.Children.Count)
            Chosen = reading.KindElement;
    }

    /// <summary>Chooses an element. While there's a mistake, nothing can be.</summary>
    public void Choose(int element)
    {
        if (Mistake is not null || Reading is null)
            return;
        ArgumentOutOfRangeException.ThrowIfNegative(element);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(element, Reading.Xml.Children.Count);
        Chosen = element;
    }

    /// <summary>Chooses what's written at a place in the text.</summary>
    public void ChooseAt(int offset)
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
