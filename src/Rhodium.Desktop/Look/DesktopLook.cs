using Rhodium.Desktop.Drawing;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Look;

/// <summary>How the desktop looks today: every role, size, and face, worked out from what someone chose.</summary>
public sealed class DesktopLook
{
    /// <summary>How tall a title bar is, its bottom line included.</summary>
    public const int TitleBarHeight = 26;

    public const int ButtonHeight = 27;

    /// <summary>How tall the menu bar is, its bottom line included.</summary>
    public const int MenuBarHeight = 23;

    public const int MenuRowHeight = 22;

    /// <summary>How far across the system's mark in the menu bar is.</summary>
    public const int SystemMarkSize = 17;

    /// <summary>How far across the corner that resizes a window is.</summary>
    public const int GripSize = 16;

    /// <summary>How far across a window's own buttons are.</summary>
    public const int WindowButtonSize = 11;

    private readonly Palette palette;

    public DesktopLook(Appearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        Appearance = appearance;
        palette = appearance.IsDark ? Palette.Dark : Palette.Light;
        Accent = Accent.From(appearance.Accent, appearance.IsDark);
        AccentFace = new Face(
            Accent.Paint with { FirstRow = Color.White with { Alpha = 60 } }, Accent.Bottom, Accent.Text);
    }

    /// <summary>What it was worked out from.</summary>
    public Appearance Appearance { get; }

    public Accent Accent { get; }

    /// <summary>The button that answers.</summary>
    public Face AccentFace { get; }

    public Face Standard => palette.Standard;

    public Face Alternate => palette.Alternate;

    public Face Checked => palette.Checked;

    public Face Disabled => palette.Disabled;

    public Face CloseButton => palette.CloseButton;

    /// <summary>A window's own button when the window is behind another.</summary>
    public Face WindowButtonBehind => palette.WindowButtonBehind;

    public Paint TitleBar => palette.TitleBar;

    /// <summary>The title bar of a window behind another.</summary>
    public Paint TitleBarBehind => new(palette.Chrome) { LastRow = palette.Line };

    /// <summary>A window's body, where controls sit on the window itself.</summary>
    public Paint WindowBody =>
        new(palette.Chrome) { Stripe = Appearance.HasPinstripes ? palette.Pinstripe : default };

    public Paint MenuBar => palette.TitleBar;

    /// <summary>What's behind a menu's items.</summary>
    public Color Pane => palette.Pane;

    /// <summary>The line that separates one thing from the next.</summary>
    public Color Line => palette.Line;

    public Color WindowEdge => palette.WindowEdge;

    public Color Lip => palette.Lip;

    public Color InsetShade => palette.InsetShade;

    /// <summary>What's behind the windows until there's a wallpaper.</summary>
    public Color Backdrop => palette.Backdrop;

    public Corners WindowCorners => Corners.All(9);

    public Corners ControlCorners => Corners.All(4);

    public Corners ReadoutCorners => Corners.All(3);

    public Shadow FrontShadow { get; } = new(Blur: 10, Drop: 12, Inset: 5, Strength: 110);

    public Shadow BehindShadow { get; } = new(Blur: 6, Drop: 6, Inset: 3, Strength: 60);

    /// <summary>What a role is today.</summary>
    public Color Role(ColorRole role) => role switch
    {
        ColorRole.Text => palette.Text,
        ColorRole.SecondaryText => palette.SecondaryText,
        ColorRole.DisabledText => palette.QuietText,
        ColorRole.HighlightedText => Accent.Text,
        ColorRole.Accent => Accent.Middle,
        ColorRole.Panel => palette.Chrome,
        ColorRole.InputBackground => palette.Field,
        ColorRole.Border => palette.FieldEdge,
        ColorRole.Selection => palette.SelectionBehind,
        ColorRole.Good => palette.Good,
        ColorRole.Warning => palette.Warning,
        ColorRole.Readout => palette.Readout,
        ColorRole.ReadoutText => palette.ReadoutText,
        ColorRole.ReadoutBorder => palette.ReadoutEdge,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "There's no such role."),
    };

    /// <summary>A style's text colour in this theme, or <see langword="null"/> when it leaves that to the system.</summary>
    public Color? Text(InterfaceStyle? style) => Pick(style?.TextColor, style?.DarkTextColor);

    /// <summary>A style's background in this theme, or <see langword="null"/> when it leaves that to the system.</summary>
    public Color? Background(InterfaceStyle? style) => Pick(style?.BackgroundColor, style?.DarkBackgroundColor);

    /// <summary>A style's edge in this theme, or <see langword="null"/> when it leaves that to the system.</summary>
    public Color? Border(InterfaceStyle? style) => Pick(style?.BorderColor, style?.DarkBorderColor);

    /// <summary>How big text is, in pixels to the em.</summary>
    public static int Size(SizeValue? size) => size switch
    {
        null => 13,
        { Role: { } role } => role switch
        {
            SizeRole.Caption => 11,
            SizeRole.Title => 17,
            SizeRole.LargeTitle => 22,
            _ => 13,
        },
        { Exact: var pixels } => pixels,
    };

    private Color? Pick(ColorValue? light, ColorValue? dark)
    {
        var value = Appearance.IsDark ? dark ?? light : light;
        return value is not { } color ? null : color.Role is { } role ? Role(role) : color.Exact;
    }
}
