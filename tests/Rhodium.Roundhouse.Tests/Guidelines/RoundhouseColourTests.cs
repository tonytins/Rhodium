using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Rhodium.Roundhouse.Look;

namespace Rhodium.Tests.Guidelines;

/// <summary>Holds the colours in docs/hig/roundhouse.md to the code.</summary>
public sealed class RoundhouseColourTests
{
    // Each row, with the brush it's from and which of its stops, counting from the top.
    private static readonly Dictionary<string, (string Brush, int Stop)> Rows = new()
    {
        ["Element, or a keyword in Lua"] = ("Element", 0),
        ["Value"] = ("Value", 0),
        ["Attribute"] = ("Attribute", 0),
        ["Comment"] = ("Comment", 0),
        ["Top of the bar"] = ("Livery", 0),
        ["Middle of the bar"] = ("Livery", 1),
        ["Bottom of the bar, and the sides"] = ("LiveryLow", 0),
        ["Top of a button"] = ("BarKeyFace", 0),
        ["Middle of a button"] = ("BarKeyFace", 1),
        ["Bottom of a button"] = ("BarKeyFace", 2),
        ["Edge of a button"] = ("BarKeyEdge", 0),
        ["Edge of its letters"] = ("BarKeyLetters", 0),
    };

    [Fact]
    public Task EveryColourIsTheCodes() => OnWindows.Run(() =>
    {
        var skin = Skin.Make();
        var written = File.ReadLines(Path.Combine(Repository.Root, "docs/hig/roundhouse.md"))
            .Where(line => line.StartsWith('|') && line.Contains("`#", StringComparison.Ordinal))
            .Select(line => line.Trim('|').Split('|').Select(cell => cell.Trim(' ', '`')).ToArray())
            .Select(cells => (cells[0], cells[1], cells[2]));
        Assert.Equal(Rows.Select(row => (row.Key, Find(ThemeVariant.Light, row.Value), Find(ThemeVariant.Dark, row.Value))), written);
        return Task.CompletedTask;

        string Find(ThemeVariant theme, (string Brush, int Stop) place)
        {
            var color = ((ResourceDictionary)skin.ThemeDictionaries[theme])[place.Brush] switch
            {
                LinearGradientBrush gradient => gradient.GradientStops[place.Stop].Color,
                SolidColorBrush solid => solid.Color,
                var other => throw new InvalidOperationException($"{place.Brush} is {other}."),
            };
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }
    });
}
