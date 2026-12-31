using System.Windows.Input;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;

namespace Rhodium.Roundhouse.Menus;

/// <summary>Something in a menu.</summary>
public abstract record MenuEntry;

/// <summary>The line between groups of commands.</summary>
public sealed record MenuSeparator : MenuEntry;

/// <summary>A command.</summary>
/// <param name="Gesture">Its keys, or <see langword="null"/>.</param>
/// <param name="IsEnabled">Whether it can be chosen now. It always can when this is <see langword="null"/>.</param>
/// <param name="IsChecked">Whether it's on, for one of several choices, or <see langword="null"/> for one that isn't.</param>
public sealed record MenuCommand(
    string Title, Action Run, KeyGesture? Gesture = null, Func<bool>? IsEnabled = null, Func<bool>? IsChecked = null) : MenuEntry
{
    public bool CanRun => IsEnabled?.Invoke() ?? true;
}

/// <summary>A menu, on the bar or inside another.</summary>
public sealed record MenuGroup(string Title, IReadOnlyList<MenuEntry> Entries) : MenuEntry;

/// <summary>Runs something from a menu. Whether it can is the menu item's to say.</summary>
internal sealed class Runner(Action run) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => run();
}

/// <summary>
/// Roundhouse's menus, in the form the computer has them: the menu bar on macOS, and a row in the window elsewhere. Both are made from one
/// list, so they can't differ.
/// </summary>
public sealed class AppMenu(IReadOnlyList<MenuGroup> menus)
{
    // What each item made has to follow.
    private readonly List<Action> refreshers = [];
    private Menu? row;

    public IReadOnlyList<MenuGroup> Menus { get; } = menus;

    /// <summary>The menus for the computer's own menu bar.</summary>
    public NativeMenu MakeNative()
    {
        NativeMenu menu = [];
        foreach (var group in Menus)
            menu.Items.Add(Native(group));
        Refresh();
        return menu;
    }

    /// <summary>The menus as a row in the window.</summary>
    public Menu MakeRow()
    {
        Menu menu = row = new();
        AutomationProperties.SetName(menu, Words.Of("menus"));
        foreach (var group in Menus)
            menu.Items.Add(Item(group));
        Refresh();
        return menu;
    }

    /// <summary>Opens the first menu of the row, ready for the arrow keys.</summary>
    public void OpenFirst()
    {
        if (row?.Items is not [MenuItem first, ..])
            return;
        first.Focus(NavigationMethod.Tab);
        first.Open();
    }

    /// <summary>Brings every item up to date with what can be chosen, and what's on.</summary>
    public void Refresh()
    {
        foreach (var refresh in refreshers)
            refresh();
    }

    /// <summary>Runs the command with these keys, if there is one and it can be chosen.</summary>
    /// <returns>Whether it ran.</returns>
    public bool Run(KeyEventArgs keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (Commands(Menus).FirstOrDefault(command => command.Gesture?.Matches(keys) == true) is not { CanRun: true } found)
            return false;
        found.Run();
        return true;
    }

    /// <summary>The command with this title.</summary>
    public MenuCommand Find(string title) => Commands(Menus).First(command => command.Title == title);

    private static IEnumerable<MenuCommand> Commands(IEnumerable<MenuEntry> entries) => entries.SelectMany(entry => entry switch
    {
        MenuCommand command => [command],
        MenuGroup group => Commands(group.Entries),
        _ => Enumerable.Empty<MenuCommand>(),
    });

    private NativeMenuItemBase Native(MenuEntry entry)
    {
        switch (entry)
        {
            case MenuGroup group:
                NativeMenu inside = [];
                foreach (var inner in group.Entries)
                    inside.Items.Add(Native(inner));
                return new NativeMenuItem(group.Title) { Menu = inside };

            case MenuCommand command:
                NativeMenuItem item = new(command.Title) { Command = new Runner(command.Run) };
                if (command.Gesture is { } gesture)
                    item.Gesture = gesture;
                if (command.IsChecked is not null)
                    item.ToggleType = MenuItemToggleType.CheckBox;
                refreshers.Add(() => (item.IsEnabled, item.IsChecked) = (command.CanRun, command.IsChecked?.Invoke() ?? false));
                return item;

            default:
                return new NativeMenuItemSeparator();
        }
    }

    private Control Item(MenuEntry entry)
    {
        switch (entry)
        {
            case MenuGroup group:
                MenuItem menu = new() { Header = group.Title };
                foreach (var inner in group.Entries)
                    menu.Items.Add(Item(inner));
                return menu;

            case MenuCommand command:
                MenuItem item = new() { Header = command.Title, Command = new Runner(command.Run), InputGesture = command.Gesture };
                if (command.IsChecked is not null)
                    item.ToggleType = MenuItemToggleType.CheckBox;
                refreshers.Add(() => (item.IsEnabled, item.IsChecked) = (command.CanRun, command.IsChecked?.Invoke() ?? false));
                return item;

            default:
                return new Separator();
        }
    }
}
