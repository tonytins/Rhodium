using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Rhodium.Desktop.Drawing;

namespace Rhodium.Kernel.Desktop;

/// <summary>
/// A font whose letters all take the same room. Each letter is drawn by Cosmos once and kept, and a line is put together from
/// them, so a screen full of new text doesn't have to be drawn letter by letter, and columns always line up.
/// </summary>
/// <param name="heightPerEm">See <see cref="FontUnits"/>.</param>
internal sealed class FixedWidthTypeface(TrueTypeFont font, double heightPerEm) : ITypeface
{
    // Room beside a letter for one that leans past its cell.
    private const int Overhang = 2;

    // ASCII in a few sizes. Text in many scripts starts over rather than filling the memory.
    private const int MostLetters = 1024;

    private const int TabLetters = 4;

    private readonly Dictionary<(char Letter, int Size), byte[]> letters = [];
    private readonly Dictionary<int, (int Cell, int Height)> sizes = [];

    public ITypeface Monospace => this;

    public int LineHeight(int size) => Room(size).Height;

    public int Measure(string text, int size) =>
        (text.Length + (text.AsSpan().Count('\t') * (TabLetters - 1))) * Room(size).Cell;

    public TextMask Render(string text, int size)
    {
        var (cell, height) = Room(size);
        var width = Measure(text, size) + (Overhang * 2);
        var coverage = new byte[width * height];
        var x = 0;
        foreach (var letter in text)
        {
            if (letter == '\t')
            {
                x += cell * TabLetters;
                continue;
            }

            if (letter != ' ')
                Add(Letter(letter, size), cell + (Overhang * 2), coverage, width, x);
            x += cell;
        }

        return new TextMask(coverage, width, height, Overhang);
    }

    // Letters that lean into each other's room both show.
    private static void Add(byte[] letter, int letterWidth, byte[] line, int lineWidth, int x)
    {
        for (int from = 0, to = x; from < letter.Length; from += letterWidth, to += lineWidth)
        {
            for (var column = 0; column < letterWidth; column++)
                line[to + column] = Math.Max(line[to + column], letter[from + column]);
        }
    }

    private byte[] Letter(char letter, int size)
    {
        if (letters.TryGetValue((letter, size), out var kept))
            return kept;
        if (letters.Count == MostLetters)
            letters.Clear();
        var (cell, height) = Room(size);
        return letters[(letter, size)] = CosmosTypeface.Cover(font, letter.ToString(), Pixels(size), cell + (Overhang * 2), height, Overhang);
    }

    private (int Cell, int Height) Room(int size)
    {
        if (!sizes.TryGetValue(size, out var room))
            sizes[size] = room = (Math.Max(1, font.GetAdvance('0', Pixels(size))), font.GetLineHeight(Pixels(size)));
        return room;
    }

    private int Pixels(int size) => CosmosTypeface.Pixels(size, heightPerEm);
}
