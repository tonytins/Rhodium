using Rhodium.Desktop.Drawing;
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

    /// <summary>An app's status item, at the right.</summary>
    Status,

    /// <summary>The plug, while a computer is connected.</summary>
    Plug,

    /// <summary>The bell, at the right end.</summary>
    Bell,
}

/// <summary>A menu in the menu bar.</summary>
/// <param name="Lines">What drops down from it, or nothing for one that's a button.</param>
internal sealed record BarMenu(string Title, BarTitle Kind, IReadOnlyList<MenuLine> Lines)
{
    /// <summary>What comes before those lines, for what has to be looked up each time it opens.</summary>
    public Func<IReadOnlyList<MenuLine>>? Listed { get; init; }

    /// <summary>What a click does, for one with nothing to drop down.</summary>
    public Action? Pressed { get; init; }

    /// <summary>Says whether what it opens is open now.</summary>
    public Func<bool>? Opened { get; init; }

    /// <summary>Says whether there's something new behind it.</summary>
    public Func<bool>? HasNews { get; init; }

    public Picture? Picture { get; init; }

    public bool IsButton => Lines.Count == 0;

    public bool IsOpened => Opened?.Invoke() == true;
}

/// <summary>A line in an open menu. It carries what choosing it does, so the menu never needs to know which one it is.</summary>
internal sealed record MenuLine(string Title)
{
    public static MenuLine Separator { get; } = new("") { IsSeparator = true };

    public bool IsSeparator { get; private init; }

    /// <summary>Whether it's for an app, with its icon beside it, or a plain tile when there's no <see cref="Icon"/>.</summary>
    public bool IsApp { get; init; }

    public Picture? Icon { get; init; }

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
