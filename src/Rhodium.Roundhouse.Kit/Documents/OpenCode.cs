using Rhodium.Roundhouse.Files;

namespace Rhodium.Roundhouse.Documents;

/// <summary>A Lua file. Its outline is its functions, or its tests.</summary>
public sealed class OpenCode : OpenDocument
{
    private CodeReading reading;

    private OpenCode(OpenFile file)
        : base(file)
    {
        reading = CodeReading.Of(file.Text);
        Mistake = LuaCheck.WhatsWrong(file.Text);
    }

    public override IReadOnlyList<TextPiece> Pieces => reading.Pieces;

    public override IReadOnlyList<OutlineRow> Outline => reading.Outline;

    /// <exception cref="OpenFileException">The file can't be worked on.</exception>
    public static OpenCode Open(string path) => new(OpenFile.Open(path));

    // Its words can be told apart even when they make no sense together, so it's never without colours or an outline.
    public override void Read()
    {
        reading = CodeReading.Of(File.Text);
        Mistake = LuaCheck.WhatsWrong(File.Text);
        if (Chosen >= Outline.Count)
            Chosen = null;
    }

    public override void Choose(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Outline.Count);
        Chosen = row;
    }

    public override void ChooseAt(int offset)
    {
        var row = reading.Places.Count(place => place <= offset) - 1;
        Chosen = row < 0 ? null : row;
    }

    public override int PlaceOf(int row) => reading.Places[row];
}
