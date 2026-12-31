using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Look;

/// <summary>What's drawn on the system's bar and over the wallpaper can be read, in both shells, with every accent.</summary>
public sealed class ShellContrastTests
{
    // Whatever a wallpaper has, it's somewhere between these. A name over the middle of it is no worse than over one end.
    private static readonly Color[] Wallpapers = [Color.Black, Color.White, new(128, 128, 128)];

    private static IEnumerable<DesktopLook> Looks()
    {
        foreach (var isDark in (bool[])[false, true])
        {
            foreach (var (_, accent) in Accent.ReadyMade)
                yield return new(new Appearance { IsDark = isDark, Accent = accent, HasGlassMenuBar = true });
        }
    }

    // The bar when it's solid, from its top to its bottom, and its glass over anything.
    private static IEnumerable<Color> Bar(DesktopLook look)
    {
        yield return look.MenuBar.Top;
        yield return look.MenuBar.Bottom;
        foreach (var wallpaper in Wallpapers)
        {
            var tinted = Paint.Over(wallpaper, look.MenuBarGlass!.Value.Tint);
            yield return tinted;
            yield return Paint.Over(tinted, look.MenuBarGlass!.Value.Sheen);
        }
    }

    [Fact]
    public void WhatsOnTheBarReads()
    {
        foreach (var look in Looks())
        {
            // Titles, the clock, and a minimized window's name, with the outline around it.
            foreach (var behind in Bar(look))
                AssertStandsOut(look.Role(ColorRole.Text), behind, Contrast.ForText);

            foreach (var face in (Face[])[look.Standard, look.Checked, look.AccentFace])
            {
                AssertStandsOut(face.Text, face.Paint.Top, Contrast.ForText);
                AssertStandsOut(face.Text, face.Paint.Bottom, Contrast.ForText);
            }

            // The front window's button is told from the rest by more than its bold name.
            AssertStandsOut(look.Checked.Paint.Middle, look.Standard.Paint.Middle, Contrast.ForShapes);

            // The ring around the one the keyboard is on has a gap inside it.
            AssertStandsOut(look.Accent.Middle, look.Role(ColorRole.Panel), Contrast.ForShapes);
        }
    }

    [Fact]
    public void TitlesAndMenusReadInAWindowsOwnRows()
    {
        foreach (var look in Looks())
        {
            foreach (var row in (Color[])[look.TitleBar.Top, look.TitleBar.Bottom, look.TitleBarBehind.Middle])
                AssertStandsOut(look.Role(ColorRole.Text), row, Contrast.ForText);
            AssertStandsOut(look.Role(ColorRole.DisabledText), look.TitleBarBehind.Middle, Contrast.ForText);
            AssertStandsOut(look.Role(ColorRole.SecondaryText), look.Pane, Contrast.ForText);
        }
    }

    [Fact]
    public void AnIconsNameReadsOverAnyWallpaper()
    {
        foreach (var wallpaper in Wallpapers)
            AssertStandsOut(Color.White, Paint.Over(wallpaper, DesktopLook.BarePlate), Contrast.ForText);
    }

    [Fact]
    public void WhereTheKeyboardIsShowsOverAnyWallpaper()
    {
        // The ring is white with a dark one around it, whatever the accent.
        foreach (var wallpaper in Wallpapers)
            AssertStandsOut(Color.White, Paint.Over(wallpaper, DesktopLook.BarePlate), Contrast.ForShapes);

        foreach (var look in Looks())
        {
            foreach (var part in (Color[])[look.Selection.Paint.Top, look.Selection.Paint.Middle, look.Selection.Paint.Bottom])
                AssertStandsOut(look.Selection.Text, part, Contrast.ForText);
        }
    }

    private static void AssertStandsOut(Color one, Color other, double least)
    {
        var ratio = Contrast.Between(one, other);
        Assert.True(ratio >= least, $"{one} on {other} is {ratio:0.00} to 1.");
    }
}
