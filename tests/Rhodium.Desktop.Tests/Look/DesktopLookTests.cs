using Rhodium.Desktop.Look;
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
}
