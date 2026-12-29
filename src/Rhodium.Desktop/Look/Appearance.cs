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
}
