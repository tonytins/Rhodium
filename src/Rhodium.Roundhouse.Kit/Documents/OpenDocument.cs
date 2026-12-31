using Rhodium.Interface.Xml;
using Rhodium.Roundhouse.Files;

namespace Rhodium.Roundhouse.Documents;

/// <summary>What's wrong with a text, and where.</summary>
public sealed record TextMistake(string Reason, int Line);

/// <summary>
/// A file someone is working on, and what its text says. The text is the only copy. While it has a mistake in it, what it last said is still
/// here. This much is a plain text, which can't have one.
/// </summary>
public class OpenDocument
{
    protected OpenDocument(OpenFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        File = file;
        file.Edited += _ => Read();
    }

    public OpenFile File { get; }

    /// <summary>What's wrong with the text as it is now, or <see langword="null"/>.</summary>
    public TextMistake? Mistake { get; protected set; }

    /// <summary>What's worth knowing about it, and is no reason to stop anything.</summary>
    public virtual IReadOnlyList<string> Notes => [];

    /// <summary>
    /// The parts of the text with a colour of their own, or <see langword="null"/> while they can't be told apart, so what has a colour keeps it.
    /// </summary>
    public virtual IReadOnlyList<TextPiece>? Pieces => [];

    /// <summary>What's in it, or <see langword="null"/> for something with no parts.</summary>
    public virtual IReadOnlyList<OutlineRow>? Outline => null;

    /// <summary>The row of the outline that's chosen, or <see langword="null"/>.</summary>
    public int? Chosen { get; protected set; }

    /// <summary>The part of the text that's marked because it's chosen, or <see langword="null"/>.</summary>
    public virtual FlatXmlSpan? ChosenText => null;

    /// <exception cref="OpenFileException">The file can't be worked on.</exception>
    public static OpenDocument OpenText(string path) => new(OpenFile.Open(path));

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

    /// <summary>Reads the text again, such as when something it names may have changed.</summary>
    public virtual void Read()
    {
    }

    /// <summary>Chooses a row of the outline. While there's a mistake, nothing can be.</summary>
    public virtual void Choose(int row)
    {
    }

    /// <summary>Chooses what's written at a place in the text.</summary>
    public virtual void ChooseAt(int offset)
    {
    }

    /// <summary>Where a row of the outline is written.</summary>
    public virtual int PlaceOf(int row) => 0;

    /// <summary>Whether something it depends on has changed on the disk since this was last asked, so it should be read again.</summary>
    public virtual bool HasChangedAround() => false;
}
