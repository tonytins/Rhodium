using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Look;

public sealed class DesktopLookTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextReadsWhereverItGoes(bool isDark)
    {
        DesktopLook look = new(new Appearance { IsDark = isDark });
        (ColorRole Text, ColorRole Behind)[] pairs =
        [
            (ColorRole.Text, ColorRole.Panel),
            (ColorRole.SecondaryText, ColorRole.Panel),
            (ColorRole.DisabledText, ColorRole.Panel),
            (ColorRole.Good, ColorRole.Panel),
            (ColorRole.Warning, ColorRole.Panel),
            (ColorRole.Text, ColorRole.InputBackground),
            (ColorRole.Good, ColorRole.InputBackground),
            (ColorRole.Folder, ColorRole.InputBackground),
            (ColorRole.Folder, ColorRole.Panel),
            (ColorRole.SecondaryText, ColorRole.InputBackground),
            (ColorRole.Warning, ColorRole.InputBackground),
            (ColorRole.ReadoutText, ColorRole.Readout),
            (ColorRole.Text, ColorRole.Selection),
        ];

        foreach (var (text, behind) in pairs)
            Assert.True(Contrast.Between(look.Role(text), look.Role(behind)) >= Contrast.ForText, $"{text} on {behind}");

        AssertReads(look.Standard, Contrast.ForText);
        AssertReads(look.Alternate, Contrast.ForText);
        AssertReads(look.Checked, Contrast.ForText);

        // What's turned off only has to be made out.
        AssertReads(look.Disabled, Contrast.ForShapes);
    }

    /// <summary>Whatever is behind glass, its blur is no darker than black and no lighter than white.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatsOnGlassReadsOverAnyWallpaper(bool isDark)
    {
        DesktopLook look = new(new Appearance { IsDark = isDark, HasGlassMenuBar = true });
        foreach (var behind in (Color[])[Color.Black, Color.White])
        {
            AssertOn(look.MenuBarGlass!.Value, look.Role(ColorRole.Text), Contrast.ForText);
            AssertOn(look.PanelGlass!.Value, look.OpenMark, Contrast.ForShapes);
            foreach (var role in (ColorRole[])[ColorRole.Text, ColorRole.SecondaryText, ColorRole.Good, ColorRole.Warning])
                AssertOn(look.DrawerGlass!.Value, look.Role(role), Contrast.ForText);

            void AssertOn(Glass glass, Color ink, double least)
            {
                var tinted = Paint.Over(behind, glass.Tint);
                foreach (var under in (Color[])[tinted, Paint.Over(tinted, glass.Sheen)])
                    Assert.True(Contrast.Between(ink, under) >= least, $"{ink} on {under}, over {behind}");
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANotificationReads(bool isDark)
    {
        DesktopLook look = new(new Appearance { IsDark = isDark });
        foreach (var role in (ColorRole[])[ColorRole.Text, ColorRole.SecondaryText])
            Assert.True(Contrast.Between(look.Role(role), look.Card) >= Contrast.ForText, $"{role}");
    }

    [Fact]
    public void SolidMeansSolidAndSquareMeansSquare()
    {
        DesktopLook look = new(new Appearance { HasGlassMenuBar = true, HasTransparency = false, HasSquareCorners = true });

        Assert.Null(look.MenuBarGlass);
        Assert.Null(look.PanelGlass);
        Assert.Null(look.DrawerGlass);
        foreach (var corners in (Corners[])[look.WindowCorners, look.MenuCorners, look.ControlCorners, look.PanelCorners, look.ReadoutCorners, look.CardCorners])
            Assert.Equal(Corners.Square, corners.Outset(3));
    }

    [Fact]
    public void AStyleCanKeepToDark()
    {
        DesktopLook light = new(new Appearance());
        DesktopLook dark = new(new Appearance { IsDark = true });
        InterfaceStyle style = new("screen") { IsDark = true };

        Assert.Equal(dark.Role(ColorRole.Text), light.For(style).Role(ColorRole.Text));
        Assert.Same(light, light.For(null));
        Assert.Same(dark, dark.For(style));
    }

    private static void AssertReads(Face face, double least)
    {
        Assert.True(Contrast.Between(face.Paint.Top, face.Text) >= least, $"{face.Text} on {face.Paint.Top}");
        Assert.True(Contrast.Between(face.Paint.Bottom, face.Text) >= least, $"{face.Text} on {face.Paint.Bottom}");
    }

    [Fact]
    public void EveryRoleHasAColourInBothThemes()
    {
        foreach (var isDark in (bool[])[false, true])
        {
            DesktopLook look = new(new Appearance { IsDark = isDark });
            foreach (var role in Enum.GetValues<ColorRole>())
                Assert.Equal(255, look.Role(role).Alpha);
        }
    }

    [Fact]
    public void AStylesDarkColourIsUsedOnlyInDark()
    {
        InterfaceStyle style = new("a") { TextColor = Color.Black, DarkTextColor = Color.White, BackgroundColor = Color.Black };
        DesktopLook light = new(new Appearance());
        DesktopLook dark = new(new Appearance { IsDark = true });

        Assert.Equal((Color.Black, Color.White), (light.Text(style), dark.Text(style)));
        Assert.Equal((Color.Black, Color.Black), (light.Background(style), dark.Background(style)));
        Assert.Null(light.Border(style));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListsBoxesAndBarsCanBeMadeOut(bool isDark)
    {
        DesktopLook look = new(new Appearance { IsDark = isDark });
        foreach (var behind in (Color[])[look.Pane, look.AlternateRow, look.Sidebar, look.Box])
        {
            Assert.True(Contrast.Between(look.Role(ColorRole.Text), behind) >= Contrast.ForText, $"Text on {behind}");
            Assert.True(Contrast.Between(look.Role(ColorRole.SecondaryText), behind) >= Contrast.ForText, $"SecondaryText on {behind}");
        }

        // A field's hint is the quiet text, on the field.
        Assert.True(Contrast.Between(look.Role(ColorRole.DisabledText), look.Role(ColorRole.InputBackground)) >= Contrast.ForText, "A hint in a field");
        AssertReads(look.SelectionBehind, Contrast.ForText);
        var thumb = Math.Max(Contrast.Between(look.Thumb.Edge, look.Track), Contrast.Between(look.Thumb.Right, look.Track));
        Assert.True(thumb >= Contrast.ForShapes, $"The thumb is {thumb:0.00} to 1 on its track.");
    }

    /// <summary>An empty checkbox, a slider's knob, and a swatch have no words, so their edges have to show.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AControlWithoutWordsHasAnEdgeThatShows(bool isDark)
    {
        DesktopLook look = new(new Appearance { IsDark = isDark });
        foreach (var behind in (Color[])[look.Role(ColorRole.Panel), look.Box, look.Sidebar, look.Pane, look.Drawer])
        {
            var ratio = Contrast.Between(look.ShapeEdge, behind);
            Assert.True(ratio >= Contrast.ForShapes, $"The edge on {behind} is {ratio:0.00} to 1.");
        }
    }

    [Fact]
    public void TheMarkOnASwatchReadsOnEveryColour()
    {
        for (var step = 0; step < 4096; step++)
        {
            Color color = new((byte)((step >> 8) * 17), (byte)(((step >> 4) & 15) * 17), (byte)((step & 15) * 17));
            Assert.True(Contrast.Between(ControlPainter.InkOn(color), color) >= Contrast.ForShapes, $"On {color}");
        }
    }
}
