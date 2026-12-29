using Rhodium.Interface;

namespace Rhodium.Desktop.Look;

/// <summary>What someone chose about how the desktop looks.</summary>
public sealed record Appearance
{
    public bool IsDark { get; init; }

    /// <summary>The accent as it was chosen, before it's made to read.</summary>
    public Color Accent { get; init; } = Look.Accent.ReadyMade[0].Color;

    /// <summary>Whether a window's body has fine lines across it.</summary>
    public bool HasPinstripes { get; init; } = true;

    /// <summary>Whether windows and controls have square corners.</summary>
    public bool HasSquareCorners { get; init; }

    /// <summary>Whether glass shows what's behind it. Without it, everything is solid.</summary>
    public bool HasTransparency { get; init; } = true;

    /// <summary>Whether the menu bar is glass too, where there's any.</summary>
    public bool HasGlassMenuBar { get; init; }

    /// <summary>Whether drawers slide. Without it, they're there at once.</summary>
    public bool HasMotion { get; init; } = true;

    /// <summary>The name of the picture behind the windows, or <see langword="null"/> for a plain colour.</summary>
    public string? Wallpaper { get; init; } = "Charger";
}
