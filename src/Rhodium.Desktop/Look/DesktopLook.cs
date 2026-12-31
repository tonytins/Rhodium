using Rhodium.Desktop.Drawing;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Look;

/// <summary>How the desktop looks today: every role, size, and face, worked out from what someone chose.</summary>
public sealed class DesktopLook
{
    /// <summary>How tall a title bar is, its bottom line included.</summary>
    public const int TitleBarHeight = 26;

    /// <summary>How tall a title bar with a toolbar in it is, its bottom line included.</summary>
    public const int ToolbarHeight = 38;

    /// <summary>How tall a button or a field is.</summary>
    public const int ButtonHeight = 27;

    /// <summary>How tall a row in a list is.</summary>
    public const int RowHeight = 22;

    public const int SidebarRowHeight = 23;

    /// <summary>How far across an icon is in a grid.</summary>
    public const int IconSize = 48;

    /// <summary>What's behind a white name with no window behind it. It's dark enough for the name to be read over any picture.</summary>
    public static readonly Color BarePlate = new(12, 14, 19, 184);

    /// <summary>What's behind the icon that's chosen there.</summary>
    public static readonly Color BareSelection = new(255, 255, 255, 71);

    /// <summary>What's over the whole desktop, under a window of the system's that comes before everything.</summary>
    public static readonly Color Shade = new(6, 8, 13, 97);

    /// <summary>How big a picture is in a grid with large ones.</summary>
    public const int LargeIconWidth = 128;

    /// <inheritdoc cref="LargeIconWidth"/>
    public const int LargeIconHeight = 96;

    /// <summary>How far across an icon is in a list.</summary>
    public const int SmallIconSize = 16;

    /// <summary>How tall the menu bar is, its bottom line included.</summary>
    public const int MenuBarHeight = 23;

    /// <summary>How tall the bar is when it's along the bottom with the open windows in it, its top line included.</summary>
    public const int TaskbarHeight = 35;

    public const int MenuRowHeight = 22;

    /// <summary>How far across the system's mark in the menu bar is.</summary>
    public const int SystemMarkSize = 17;

    /// <summary>How far across the corner that resizes a window is.</summary>
    public const int GripSize = 16;

    /// <summary>How much of the title bar, at one end, is for a window's own buttons.</summary>
    public const int WindowButtonsWidth = 45;

    /// <summary>How far across a window's own buttons are.</summary>
    public const int WindowButtonSize = 11;

    private readonly Palette palette;
    private DesktopLook? dark;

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

    public Face MinimizeButton => palette.MinimizeButton;

    /// <summary>A window's own button when the window is behind another.</summary>
    public Face WindowButtonBehind => palette.WindowButtonBehind;

    public Paint TitleBar => palette.TitleBar;

    /// <summary>The title bar of a window behind another.</summary>
    public Paint TitleBarBehind => new(palette.Chrome) { LastRow = palette.Line };

    /// <summary>A window's body, where controls sit on the window itself.</summary>
    public Paint WindowBody =>
        new(palette.Chrome) { Stripe = Appearance.HasPinstripes ? palette.Pinstripe : default };

    public Paint MenuBar => palette.TitleBar;

    /// <summary>What the menu bar is made of, when it isn't solid.</summary>
    public Glass? MenuBarGlass => Appearance is { HasTransparency: true, HasGlassMenuBar: true } ? palette.MenuBarGlass : null;

    /// <summary>What a panel is made of, when it isn't solid.</summary>
    public Glass? PanelGlass => Appearance.HasTransparency ? palette.PanelGlass : null;

    /// <summary>What a drawer or a status panel is made of, when it isn't solid.</summary>
    public Glass? DrawerGlass => Appearance.HasTransparency ? palette.DrawerGlass : null;

    /// <summary>What's behind a drawer's controls when it's solid.</summary>
    public Color Drawer => palette.Chrome;

    /// <summary>What a notification is on.</summary>
    public Color Card => palette.Card;

    public Color CardEdge => palette.CardEdge;

    /// <summary>What's under the icons of a panel.</summary>
    public Paint Panel => new(palette.Chrome) { FirstRow = palette.PanelEdge };

    /// <summary>The mark under what's open on a shelf.</summary>
    public Color OpenMark => palette.Text;

    public Color Sidebar => palette.Sidebar;

    public Color Box => palette.Box;

    public Color BoxEdge => palette.BoxEdge;

    /// <summary>What's behind every second row of a list.</summary>
    public Color AlternateRow => palette.AlternateRow;

    /// <summary>The edge of something without words, such as an empty checkbox or a slider's knob.</summary>
    public Color ShapeEdge => palette.ShapeEdge;

    /// <summary>What a slider's knob and a scroll bar's thumb move along.</summary>
    public Color Track => palette.Track;

    public Color TrackEdge => palette.TrackEdge;

    /// <summary>A scroll bar's thumb, from its left to its right.</summary>
    public (Color Left, Color Right, Color Edge) Thumb => palette.Thumb;

    /// <summary>What's chosen, where the keyboard is.</summary>
    public Face Selection => new(Accent.Paint, Accent.Bottom, Accent.Text);

    /// <summary>What's chosen anywhere else, such as in a window behind another.</summary>
    public Face SelectionBehind =>
        new(new Paint(palette.SelectionBehind, palette.SelectionBehindBottom), palette.SelectionBehindBottom, palette.Text);

    /// <summary>What's behind a menu's items, a list, or a grid.</summary>
    public Color Pane => palette.Pane;

    /// <summary>The line that separates one thing from the next.</summary>
    public Color Line => palette.Line;

    public Color WindowEdge => palette.WindowEdge;

    public Color Lip => palette.Lip;

    public Color InsetShade => palette.InsetShade;

    /// <summary>What's behind the windows when there's no wallpaper.</summary>
    public Color Backdrop => palette.Backdrop;

    /// <summary>What's laid over a wallpaper, so it's no brighter than the theme.</summary>
    public Color Veil => palette.Veil;

    public Corners WindowCorners => Rounded(9);

    public Corners MenuCorners => Rounded(5);

    public Corners ControlCorners => Rounded(4);

    public Corners PanelCorners => Rounded(16);

    public Corners CardCorners => Rounded(6);

    public Corners ReadoutCorners => Rounded(3);

    public Shadow FrontShadow { get; } = new(Blur: 10, Drop: 12, Inset: 5, Strength: 110);

    public Shadow PanelShadow { get; } = new(Blur: 8, Drop: 7, Inset: 3, Strength: 90);

    /// <summary>It's all around, and a drawer's other sides are off the screen or under the menu bar.</summary>
    public Shadow DrawerShadow { get; } = new(Blur: 6, Drop: 0, Inset: 0, Strength: 110);

    public Shadow BehindShadow { get; } = new(Blur: 6, Drop: 6, Inset: 3, Strength: 60);

    /// <summary>How something that names a style looks, which can keep to dark when the rest is light.</summary>
    public DesktopLook For(InterfaceStyle? style) =>
        style is { IsDark: true } && !Appearance.IsDark ? dark ??= new DesktopLook(Appearance with { IsDark = true }) : this;

    /// <summary>The font a style asks for.</summary>
    public static ITypeface Font(InterfaceStyle? style, ITypeface standard)
    {
        ArgumentNullException.ThrowIfNull(standard);
        return style is { IsMonospace: true } ? standard.Monospace : standard;
    }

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
        ColorRole.Folder => palette.Folder,
        ColorRole.Readout => palette.Readout,
        ColorRole.ReadoutText => palette.ReadoutText,
        ColorRole.ReadoutBorder => palette.ReadoutEdge,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "There's no such role."),
    };

    /// <summary>What a colour is today: its role's, or itself when it's exact.</summary>
    public Color Resolve(ColorValue color) => color.Role is { } role ? Role(role) : color.Exact;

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

    private Corners Rounded(int radius) => Appearance.HasSquareCorners ? Corners.Square : Corners.All(radius);

    private Color? Pick(ColorValue? light, ColorValue? dark)
    {
        var value = Appearance.IsDark ? dark ?? light : light;
        return value is { } color ? Resolve(color) : null;
    }
}
