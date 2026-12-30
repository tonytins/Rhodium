using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Look;

public sealed class AccentTests
{
    /// <summary>The nine, and a walk around the colour wheel at several strengths, with black, white, and greys.</summary>
    private static IEnumerable<Color> Chosen()
    {
        foreach (var (_, color) in Accent.ReadyMade)
            yield return color;
        for (var red = 0; red <= 255; red += 17)
        {
            for (var green = 0; green <= 255; green += 17)
            {
                for (var blue = 0; blue <= 255; blue += 17)
                    yield return new Color((byte)red, (byte)green, (byte)blue);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextReadsOnEveryPartOfEveryAccent(bool isDark)
    {
        foreach (var color in Chosen())
        {
            var accent = Accent.From(color, isDark);
            for (var row = 0; row < 34; row++)
            {
                var ratio = Contrast.Between(accent.Paint.Row(row, 34), accent.Text);
                Assert.True(ratio >= Contrast.ForText, $"{color} at row {row} is {ratio:0.00} to 1.");
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFocusRingShowsAgainstTheWindowOnEveryAccent(bool isDark)
    {
        foreach (var color in Chosen())
        {
            DesktopLook look = new(new Appearance { IsDark = isDark, Accent = color });
            foreach (var behind in (Color[])[look.Role(ColorRole.Panel), look.Box, look.Sidebar, look.Pane, look.TitleBar.Top, look.Card, .. OnDrawer(look)])
            {
                var ratio = Contrast.Between(look.Accent.Middle, behind);
                Assert.True(ratio >= Contrast.ForShapes, $"{color} on {behind} is {ratio:0.00} to 1.");
            }
        }
    }

    /// <summary>A checked box, a filled slider, and a progress bar have no words, so the accent has to show by itself.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatsFilledWithTheAccentShowsOnEveryAccent(bool isDark)
    {
        List<string> faint = [];
        foreach (var color in Chosen())
        {
            DesktopLook look = new(new Appearance { IsDark = isDark, Accent = color });
            foreach (var behind in (Color[])[look.Role(ColorRole.Panel), look.Box, look.Track])
            {
                // The edge is around it, and the middle is most of it. Either one is enough.
                var ratio = Math.Max(Contrast.Between(look.AccentFace.Edge, behind), Contrast.Between(look.Accent.Middle, behind));
                if (ratio < Contrast.ForShapes)
                    faint.Add($"{color} on {behind} is {ratio:0.00} to 1.");
            }
        }

        Assert.True(faint.Count == 0, $"{faint.Count}: {string.Join(' ', faint.Take(8))}");
    }

    // The lightest and darkest a drawer's glass can come out, over any wallpaper.
    private static IEnumerable<Color> OnDrawer(DesktopLook look) =>
        [Paint.Over(Color.Black, look.DrawerGlass!.Value.Tint), Paint.Over(Color.White, look.DrawerGlass!.Value.Tint)];

    [Fact]
    public void BlueComesOutAsTheMockupHasIt()
    {
        var blue = Accent.ReadyMade[0].Color;

        AssertClose(Accent.From(blue, isDark: false), "#2873D8", "#1B66CE", "#154FA8", "#FFFFFF");
        AssertClose(Accent.From(blue, isDark: true), "#72B5FF", "#5AA8FF", "#4694EC", "#061322");
    }

    private static void AssertClose(Accent accent, params string[] expected)
    {
        Color[] actual = [accent.Top, accent.Middle, accent.Bottom, accent.Text];
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.True(Color.TryParse(expected[index], out var color));
            int[] differences =
            [
                Math.Abs(color.Red - actual[index].Red),
                Math.Abs(color.Green - actual[index].Green),
                Math.Abs(color.Blue - actual[index].Blue),
            ];
            Assert.True(differences.Max() <= 14, $"{actual[index]} should be about {expected[index]}.");
        }
    }
}
