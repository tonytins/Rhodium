using System.Globalization;

namespace Rhodium.Interface.Documents;

/// <summary>What a colour is for. The system decides what each one is today.</summary>
public enum ColorRole
{
    Text,
    SecondaryText,
    DisabledText,
    HighlightedText,
    Accent,
    Panel,
    InputBackground,
    Border,
    Selection,
    Good,
    Warning,

    // The readout's own. A document gets them through the readout style, not by name.
    Readout,
    ReadoutText,
    ReadoutBorder,
}

/// <summary>A colour in a document: a role, or an exact colour that stays exact.</summary>
public readonly record struct ColorValue
{
    /// <summary>What it's for, or <see langword="null"/> when it's exact.</summary>
    public ColorRole? Role { get; private init; }

    /// <summary>The colour itself, when it has no role.</summary>
    public Color Exact { get; private init; }

    /// <summary>Reads one as documents and code write it: a role such as <c>secondaryText</c>, or <c>#203020</c>.</summary>
    public static ColorValue? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ColorRole? role = text switch
        {
            "text" => ColorRole.Text,
            "secondaryText" => ColorRole.SecondaryText,
            "disabledText" => ColorRole.DisabledText,
            "highlightedText" => ColorRole.HighlightedText,
            "accent" => ColorRole.Accent,
            "panel" => ColorRole.Panel,
            "inputBackground" => ColorRole.InputBackground,
            "border" => ColorRole.Border,
            "selection" => ColorRole.Selection,
            "good" => ColorRole.Good,
            "warning" => ColorRole.Warning,
            _ => null,
        };
        if (role is { } known)
            return known;
        return Color.TryParse(text, out var color) ? color : null;
    }

    public static implicit operator ColorValue(ColorRole role) => new() { Role = role };

    public static implicit operator ColorValue(Color color) => new() { Exact = color };
}

/// <summary>What a size of text is for.</summary>
public enum SizeRole
{
    Caption,
    Body,
    Title,
    LargeTitle,
}

/// <summary>A size of text: a role, or an exact number of pixels.</summary>
public readonly record struct SizeValue
{
    /// <summary>What it's for, or <see langword="null"/> when it's exact.</summary>
    public SizeRole? Role { get; private init; }

    /// <summary>The size itself, when it has no role.</summary>
    public int Exact { get; private init; }

    /// <summary>The largest that text can be asked to be.</summary>
    public const int Largest = 200;

    /// <summary>Reads one as documents and code write it: a role such as <c>title</c>, or a number of pixels.</summary>
    public static SizeValue? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        SizeRole? role = text switch
        {
            "caption" => SizeRole.Caption,
            "body" => SizeRole.Body,
            "title" => SizeRole.Title,
            "largeTitle" => SizeRole.LargeTitle,
            _ => null,
        };
        if (role is { } known)
            return known;
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var pixels) && pixels is > 0 and <= Largest
            ? pixels
            : null;
    }

    public static implicit operator SizeValue(SizeRole role) => new() { Role = role };

    public static implicit operator SizeValue(int pixels) => new() { Exact = pixels };
}

/// <summary>
/// How text and controls that name it look. What it leaves out is the system's to choose.
/// </summary>
public sealed record InterfaceStyle(string Name)
{
    public ColorValue? TextColor { get; init; }

    public ColorValue? BackgroundColor { get; init; }

    public ColorValue? BorderColor { get; init; }

    /// <summary>Used in place of <see cref="TextColor"/> in dark, when it's given.</summary>
    public ColorValue? DarkTextColor { get; init; }

    /// <summary>Used in place of <see cref="BackgroundColor"/> in dark, when it's given.</summary>
    public ColorValue? DarkBackgroundColor { get; init; }

    /// <summary>Used in place of <see cref="BorderColor"/> in dark, when it's given.</summary>
    public ColorValue? DarkBorderColor { get; init; }

    public SizeValue? FontSize { get; init; }

    /// <summary>Whether its text is bold. Only the ready-made styles can say so.</summary>
    public bool IsBold { get; init; }

    /// <summary>The styles every document can use without defining them.</summary>
    public static IReadOnlyList<InterfaceStyle> ReadyMade { get; } =
    [
        new("heading") { TextColor = ColorRole.Text, FontSize = SizeRole.Title, IsBold = true },
        new("value") { TextColor = ColorRole.Text, IsBold = true },
        new("dim") { TextColor = ColorRole.SecondaryText },
        new("primary") { TextColor = ColorRole.HighlightedText, BackgroundColor = ColorRole.Accent, IsBold = true },
        new("good") { TextColor = ColorRole.Good, IsBold = true },
        new("warning") { TextColor = ColorRole.Warning, IsBold = true },
        new("readout")
        {
            TextColor = ColorRole.ReadoutText,
            BackgroundColor = ColorRole.Readout,
            BorderColor = ColorRole.ReadoutBorder,
            FontSize = SizeRole.LargeTitle,
        },
    ];

    /// <summary>This style, with what it leaves out taken from <paramref name="under"/>.</summary>
    public InterfaceStyle Over(InterfaceStyle under)
    {
        ArgumentNullException.ThrowIfNull(under);
        return this with
        {
            TextColor = TextColor ?? under.TextColor,
            BackgroundColor = BackgroundColor ?? under.BackgroundColor,
            BorderColor = BorderColor ?? under.BorderColor,
            DarkTextColor = DarkTextColor ?? (TextColor is null ? under.DarkTextColor : null),
            DarkBackgroundColor = DarkBackgroundColor ?? (BackgroundColor is null ? under.DarkBackgroundColor : null),
            DarkBorderColor = DarkBorderColor ?? (BorderColor is null ? under.DarkBorderColor : null),
            FontSize = FontSize ?? under.FontSize,
            IsBold = IsBold || under.IsBold,
        };
    }
}
