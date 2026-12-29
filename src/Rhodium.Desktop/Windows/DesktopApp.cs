namespace Rhodium.Desktop.Windows;

/// <summary>What the desktop shows about the app a window belongs to, and how it's asked to quit.</summary>
public sealed class DesktopApp(string name)
{
    public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));

    /// <summary>Where its icon is, or <see langword="null"/> when it has none.</summary>
    public string? Icon { get; init; }

    public string? Version { get; init; }

    public string? Description { get; init; }

    /// <summary>Asks it to quit. It goes once none of its code is running.</summary>
    public required Action Quit { get; init; }
}
