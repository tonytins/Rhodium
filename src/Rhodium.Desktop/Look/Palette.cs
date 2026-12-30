using Rhodium.Desktop.Drawing;
using Rhodium.Interface;

namespace Rhodium.Desktop.Look;

/// <summary>A button's face: its fill, the edge around it, and its text.</summary>
public readonly record struct Face(Paint Paint, Color Edge, Color Text);

/// <summary>A theme's colours, apart from the accent. They're the design's own tables.</summary>
internal sealed record Palette
{
    public required Color Text { get; init; }
    public required Color SecondaryText { get; init; }
    public required Color QuietText { get; init; }
    public required Color Chrome { get; init; }
    public required Color Pane { get; init; }
    public required Paint TitleBar { get; init; }
    public required Color Line { get; init; }
    public required Color WindowEdge { get; init; }
    public required Color Field { get; init; }
    public required Color FieldEdge { get; init; }
    public required Color Readout { get; init; }
    public required Color ReadoutText { get; init; }
    public required Color ReadoutEdge { get; init; }

    /// <summary>The shade along a readout's or a field's top, which makes it look sunk in.</summary>
    public required Color InsetShade { get; init; }
    public required Color SelectionBehind { get; init; }
    public required Color SelectionBehindBottom { get; init; }
    public required Color AlternateRow { get; init; }
    public required Color Sidebar { get; init; }
    public required Color Box { get; init; }
    public required Color BoxEdge { get; init; }

    /// <summary>The edge of something without words, such as an empty checkbox, which a button's is too faint for.</summary>
    public required Color ShapeEdge { get; init; }
    public required Color Track { get; init; }
    public required Color TrackEdge { get; init; }

    /// <summary>A scroll bar's thumb, which the standard button is too faint for on the track.</summary>
    public required (Color Left, Color Right, Color Edge) Thumb { get; init; }
    public required Color Good { get; init; }
    public required Color Warning { get; init; }
    public required Color Folder { get; init; }
    public required Color Pinstripe { get; init; }
    public required Color Backdrop { get; init; }
    public required Color Veil { get; init; }
    public required Glass MenuBarGlass { get; init; }
    public required Glass PanelGlass { get; init; }

    /// <summary>What drawers and status panels are made of. There are words on it, so less shows through.</summary>
    public required Glass DrawerGlass { get; init; }
    public required Color Card { get; init; }
    public required Color CardEdge { get; init; }

    /// <summary>The line under a button that lifts it off the window.</summary>
    public required Color Lip { get; init; }
    public required Face Standard { get; init; }
    public required Face Alternate { get; init; }
    public required Face Checked { get; init; }
    public required Face Disabled { get; init; }
    public required Face CloseButton { get; init; }
    public required Face MinimizeButton { get; init; }

    /// <summary>The light along the top of a panel.</summary>
    public required Color PanelEdge { get; init; }
    public required Face WindowButtonBehind { get; init; }

    public static Palette Light { get; } = new()
    {
        Text = Hex(0x1C1C1F),
        SecondaryText = Hex(0x50525B),
        QuietText = Hex(0x666873),
        Chrome = Hex(0xECEDF0),
        Pane = Hex(0xFFFFFF),
        TitleBar = new(Hex(0xF4F5F7), Hex(0xDEE1E6)) { FirstRow = White(184), LastRow = Hex(0xC8CBD2) },
        Line = Hex(0xC8CBD2),
        WindowEdge = Hex(0x797D87),
        Field = Hex(0xFFFFFF),
        FieldEdge = Hex(0x8A8E98),
        Readout = Hex(0xDFE2E7),
        ReadoutText = Hex(0x1C1C1F),
        ReadoutEdge = Hex(0x858993),
        InsetShade = Black(34),
        SelectionBehind = Hex(0xCFD2DA),
        SelectionBehindBottom = Hex(0xC2C6CF),
        AlternateRow = Hex(0xF7F7F9),
        Sidebar = Hex(0xE7E9ED),
        Box = Hex(0xE2E4E9),
        BoxEdge = Hex(0xB9BDC6),
        ShapeEdge = Hex(0x6A6E79),
        Track = Hex(0xCBCFD7),
        TrackEdge = Hex(0x8A8E98),
        Thumb = (Hex(0xFDFDFE), Hex(0xE6E8ED), Hex(0x6A6E79)),
        Good = Hex(0x1A6B3A),
        Warning = Hex(0x9A4300),
        Folder = Hex(0x1F5AA6),
        Pinstripe = White(77),
        Backdrop = Hex(0x9AA1AE),
        Veil = new(8, 12, 20, 10),
        MenuBarGlass = new(new(244, 246, 250, 184), White(92), White(148)),
        PanelGlass = new(new(235, 239, 246, 148), White(92), White(148)),
        DrawerGlass = new(new(244, 246, 250, 228), White(92), White(148)),
        Card = Hex(0xFFFFFF),
        CardEdge = Hex(0xB9BDC6),
        Lip = Black(51),
        Standard = Raised(0xFDFDFE, 0xE6E8ED, 0x888C96, 0x1C1C1F, 230),
        Alternate = Raised(0xEAEBEF, 0xD5D8DE, 0x7D818B, 0x1C1C1F, 230),
        Checked = Raised(0x50545E, 0x353941, 0x24272E, 0xFFFFFF, 56),
        Disabled = Raised(0xF1F2F5, 0xE4E6EA, 0xB7BAC2, 0x666873, 51),
        CloseButton = Raised(0xFF8B82, 0xCF3B32, 0x9C3630, 0x3A0B08, 90),
        MinimizeButton = Raised(0xFFD86B, 0xD69A20, 0x96690F, 0x3A2600, 90),
        PanelEdge = White(184),
        WindowButtonBehind = Raised(0xD4D7DD, 0xAEB2BB, 0x7E828C, 0x1C1C1F, 56),
    };

    public static Palette Dark { get; } = new()
    {
        Text = Hex(0xF1F2F5),
        SecondaryText = Hex(0xB3B6C0),
        QuietText = Hex(0x8B8F9C),
        Chrome = Hex(0x252830),
        Pane = Hex(0x1B1D22),
        TitleBar = new(Hex(0x363A44), Hex(0x282B33)) { FirstRow = White(26), LastRow = Hex(0x3D414C) },
        Line = Hex(0x3D414C),
        WindowEdge = Hex(0x07090D),
        Field = Hex(0x121419),
        FieldEdge = Hex(0x4A4F5B),
        Readout = Hex(0x15171C),
        ReadoutText = Hex(0xF1F2F5),
        ReadoutEdge = Hex(0x4A4F5B),
        InsetShade = Black(90),
        SelectionBehind = Hex(0x434854),
        SelectionBehindBottom = Hex(0x3A3E49),
        AlternateRow = Hex(0x20232A),
        Sidebar = Hex(0x20232A),
        Box = Hex(0x1F2229),
        BoxEdge = Hex(0x14161B),
        ShapeEdge = Hex(0x7C8290),
        Track = Hex(0x111318),
        TrackEdge = Hex(0x424651),
        Thumb = (Hex(0x6A7080), Hex(0x606674), Hex(0x16181E)),
        Good = Hex(0x7FD79C),
        Warning = Hex(0xFFB35C),
        Folder = Hex(0x8AB8FF),
        Pinstripe = White(5),
        Backdrop = Hex(0x3A3F4A),
        Veil = new(5, 7, 12, 82),
        MenuBarGlass = new(new(22, 25, 32, 184), White(26), White(38)),
        PanelGlass = new(new(18, 21, 27, 158), White(26), White(38)),
        DrawerGlass = new(new(22, 25, 32, 228), White(26), White(38)),
        Card = Hex(0x2A2E37),
        CardEdge = Hex(0x0F1115),
        Lip = Black(102),
        Standard = Raised(0x3F4450, 0x2F333C, 0x16181E, 0xF1F2F5, 41),
        Alternate = Raised(0x4A4F5C, 0x393D47, 0x13151A, 0xF1F2F5, 41),
        Checked = Raised(0xD8DBE1, 0xBEC3CD, 0x7E8492, 0x15171C, 56),
        Disabled = Raised(0x2B2E36, 0x252830, 0x3B3F49, 0x8B8F9C, 10),
        CloseButton = Raised(0xFF8B82, 0xCF3B32, 0x6E2520, 0x3A0B08, 90),
        MinimizeButton = Raised(0xFFD86B, 0xD69A20, 0x6B4A08, 0x3A2600, 90),
        PanelEdge = White(38),
        WindowButtonBehind = Raised(0x5C616D, 0x3E424C, 0x24272D, 0xF1F2F5, 56),
    };

    private static Face Raised(int top, int bottom, int edge, int text, byte light) =>
        new(new Paint(Hex(top), Hex(bottom)) { FirstRow = White(light) }, Hex(edge), Hex(text));

    private static Color Hex(int color) => new((byte)(color >> 16), (byte)(color >> 8), (byte)color);

    private static Color White(byte alpha) => new(255, 255, 255, alpha);

    private static Color Black(byte alpha) => new(0, 0, 0, alpha);
}
