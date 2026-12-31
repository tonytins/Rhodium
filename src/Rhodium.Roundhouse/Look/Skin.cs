using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Roundhouse.Look;

/// <summary>
/// Roundhouse's colours, by name, in light and dark. What it shares with Rhodium comes from Rhodium's own look, so the two can't drift apart.
/// Its livery and its text's colours are its own.
/// </summary>
internal static class Skin
{
    /// <summary>The accent, which is Rhodium's blue.</summary>
    public static Avalonia.Media.Color AccentOf(bool isDark) => Tint(LookOf(isDark).Accent.Middle);

    public static ResourceDictionary Make()
    {
        ResourceDictionary skin = [];
        skin.ThemeDictionaries[ThemeVariant.Light] = Fill(isDark: false);
        skin.ThemeDictionaries[ThemeVariant.Dark] = Fill(isDark: true);
        return skin;
    }

    /// <summary>The brush with this name, in the appearance a control has now.</summary>
    public static IBrush Brush(StyledElement element, string name) =>
        ((IResourceHost)element).TryFindResource(name, element.ActualThemeVariant, out var found) && found is IBrush brush
            ? brush
            : throw new InvalidOperationException($"There's no colour called {name}.");

    private static DesktopLook LookOf(bool isDark) => new(new Appearance { IsDark = isDark });

    private static ResourceDictionary Fill(bool isDark)
    {
        var look = LookOf(isDark);
        ResourceDictionary skin = new()
        {
            ["Ink"] = Solid(look.Role(ColorRole.Text)),
            ["SecondaryInk"] = Solid(look.Role(ColorRole.SecondaryText)),
            ["QuietInk"] = Solid(look.Role(ColorRole.DisabledText)),
            ["WarningInk"] = Solid(look.Role(ColorRole.Warning)),
            ["AccentLine"] = Solid(look.Accent.Middle),
            ["Input"] = Solid(look.Role(ColorRole.InputBackground)),
            ["InputEdge"] = Solid(look.Role(ColorRole.Border)),
            ["Chrome"] = Solid(look.Role(ColorRole.Panel)),
            ["Pane"] = Solid(look.Pane),
            ["Sidebar"] = Solid(look.Sidebar),
            ["Line"] = Solid(look.Line),
            ["WindowEdge"] = Solid(look.WindowEdge),
            ["ShapeEdge"] = Solid(look.ShapeEdge),
            ["Track"] = Solid(look.Track),
            ["TrackEdge"] = Solid(look.TrackEdge),
            ["ThumbFace"] = Across(Tint(look.Thumb.Left), Tint(look.Thumb.Right), new RelativePoint(1, 0, RelativeUnit.Relative)),
            ["ThumbFaceAcross"] = Across(Tint(look.Thumb.Left), Tint(look.Thumb.Right), new RelativePoint(0, 1, RelativeUnit.Relative)),
            ["ThumbEdge"] = Solid(look.Thumb.Edge),
            ["CanvasBack"] = Solid(look.Backdrop),
            ["ChosenLine"] = Solid(look.Role(ColorRole.Selection)),
            ["MistakeLine"] = isDark ? Solid(look.Role(ColorRole.Selection)) : Solid(look.Box),

            ["Element"] = isDark ? Hex(0xE3A3D6) : Hex(0x7A2E6E),
            ["Value"] = Solid(look.Role(ColorRole.Good)),
            ["Attribute"] = Solid(look.Role(ColorRole.SecondaryText)),
            ["Comment"] = Solid(look.Role(ColorRole.DisabledText)),

            // The livery. It goes around the window, and is never on anything inside it.
            ["Livery"] = isDark ? Gradient(0x2473A3, 0x1C5D85, 0x164968) : Gradient(0x2E7BAB, 0x2473A3, 0x1C5D85),
            ["LiveryLow"] = isDark ? Hex(0x164968) : Hex(0x1C5D85),
            ["BarKeyFace"] = isDark ? Gradient(0xF7A54A, 0xE98A25, 0xCC7012) : Gradient(0xF2C230, 0xE0A800, 0xC28C00),
            ["BarKeyFacePressed"] = isDark ? Gradient(0xCC7012, 0xCC7012, 0xE98A25) : Gradient(0xC28C00, 0xC28C00, 0xE0A800),
            ["BarKeyEdge"] = isDark ? Hex(0x3D1F00) : Hex(0x6E5200),

            // White on gold is hard to read by itself, so the letters have a dark edge.
            ["BarKeyLetters"] = isDark ? Hex(0x3D1F00) : Hex(0x4A3500),
        };
        Add(skin, "Key", look.Standard);
        Add(skin, "KeyPressed", look.Alternate);
        Add(skin, "KeyChecked", look.Checked);
        Add(skin, "KeyDisabled", look.Disabled);
        Add(skin, "Chosen", look.Selection);
        Add(skin, "ChosenBehind", look.SelectionBehind);
        return skin;
    }

    private static void Add(ResourceDictionary skin, string name, Face face)
    {
        skin[$"{name}Face"] = Gradient(Tint(face.Paint.Top), Tint(face.Paint.Middle), Tint(face.Paint.Bottom));
        skin[$"{name}Edge"] = Solid(face.Edge);
        skin[$"{name}Ink"] = Solid(face.Text);
    }

    private static Avalonia.Media.Color Tint(Interface.Color color) => Avalonia.Media.Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);

    private static SolidColorBrush Solid(Interface.Color color) => new(Tint(color));

    private static SolidColorBrush Hex(int color) => new(Avalonia.Media.Color.FromUInt32(0xFF000000 | (uint)color));

    private static LinearGradientBrush Across(Avalonia.Media.Color from, Avalonia.Media.Color to, RelativePoint end) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = end,
        GradientStops = { new GradientStop(from, 0), new GradientStop(to, 1) },
    };

    private static LinearGradientBrush Gradient(int top, int middle, int bottom) =>
        Gradient(Hex(top).Color, Hex(middle).Color, Hex(bottom).Color);

    private static LinearGradientBrush Gradient(Avalonia.Media.Color top, Avalonia.Media.Color middle, Avalonia.Media.Color bottom) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(top, 0), new GradientStop(middle, 0.46), new GradientStop(bottom, 1) },
    };
}
