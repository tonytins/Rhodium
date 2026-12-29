using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>How a menu's title looks in the bar.</summary>
internal enum BarTitle
{
    Plain,

    /// <summary>The app's own, which is bold.</summary>
    App,

    /// <summary>The system's mark.</summary>
    System,
}

/// <summary>A menu in the menu bar.</summary>
internal sealed record BarMenu(string Title, BarTitle Kind, IReadOnlyList<MenuLine> Lines);

/// <summary>A line in an open menu. It carries what choosing it does, so the menu never needs to know which one it is.</summary>
internal sealed record MenuLine(string Title)
{
    public static MenuLine Separator { get; } = new("") { IsSeparator = true };

    public bool IsSeparator { get; private init; }

    public Shortcut? Shortcut { get; init; }

    /// <summary>What it does, or <see langword="null"/> for a submenu.</summary>
    public Action? Chosen { get; init; }

    /// <summary>What's in it, when it's a submenu.</summary>
    public IReadOnlyList<MenuLine>? Submenu { get; init; }

    /// <summary>Says whether it's turned off now, since that can change while the menu is open.</summary>
    public Func<bool>? Disabled { get; init; }

    /// <summary>Says whether it has a check mark now.</summary>
    public Func<bool>? Checked { get; init; }

    public bool IsDisabled => Disabled?.Invoke() == true;

    public bool IsChecked => Checked?.Invoke() == true;

    /// <summary>Whether it can be moved to and chosen.</summary>
    public bool CanChoose => !IsSeparator && !IsDisabled;
}
