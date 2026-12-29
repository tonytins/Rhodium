using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views;

/// <summary>Breaks text into the lines it's drawn as, so layout and drawing agree on how many there are.</summary>
internal static class TextLines
{
    private const string Ellipsis = "…";

    public static IReadOnlyList<string> Break(string text, int width, int size, TextOverflow overflow, ITypeface typeface)
    {
        List<string> lines = [];
        foreach (var line in text.Split('\n'))
        {
            switch (overflow)
            {
                case TextOverflow.Wrap:
                    Wrap(line, width, size, typeface, lines);
                    break;
                case TextOverflow.Shorten:
                    lines.Add(Shorten(line, width, size, typeface));
                    break;
                default:
                    lines.Add(line);
                    break;
            }
        }

        return lines;
    }

    private static void Wrap(string text, int width, int size, ITypeface typeface, List<string> lines)
    {
        var current = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = current.Length == 0 ? word : $"{current} {word}";
            if (typeface.Measure(longer, size) <= width)
            {
                current = longer;
                continue;
            }

            if (current.Length > 0)
                lines.Add(current);

            // A word wider than the line is broken wherever it has to be.
            current = word;
            while (typeface.Measure(current, size) > width)
            {
                var fits = Math.Max(1, Fitting(current, width, size, typeface));
                if (fits >= current.Length)
                    break;
                lines.Add(current[..fits]);
                current = current[fits..];
            }
        }

        lines.Add(current);
    }

    private static string Shorten(string text, int width, int size, ITypeface typeface)
    {
        if (typeface.Measure(text, size) <= width)
            return text;

        var room = width - typeface.Measure(Ellipsis, size);
        return text[..Fitting(text, room, size, typeface)].TrimEnd() + Ellipsis;
    }

    /// <summary>How many characters from the start fit, never splitting a pair that makes one character.</summary>
    private static int Fitting(string text, int width, int size, ITypeface typeface)
    {
        int fits = 0, over = text.Length + 1;
        while (over - fits > 1)
        {
            var middle = (fits + over) / 2;
            if (typeface.Measure(text[..middle], size) <= width)
                fits = middle;
            else
                over = middle;
        }

        return fits > 0 && fits < text.Length && char.IsHighSurrogate(text[fits - 1]) ? fits - 1 : fits;
    }
}
