using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>
/// Puts the menu bar together: the system's menu, the app's own, then the standard ones with what the front window's document
/// adds to them, then the windows that are minimized. Every window has a way to be closed here, and every app a way to be quit.
/// </summary>
internal static class StandardMenus
{
    // Newest first. The panel has the rest, and opening an app brings back everything of its own.
    private const int MostMinimized = 20;

    /// <param name="front">The window in front, or <see langword="null"/>.</param>
    /// <param name="leave">Goes back to the prompt.</param>
    /// <param name="desktopApp">The app that's always a menu away, or <see langword="null"/>.</param>
    /// <param name="beside">
    /// The app that has the keyboard beside the windows, or <see langword="null"/>. When it isn't the one in front, its own menu takes
    /// the place of theirs.
    /// </param>
    /// <param name="openSettings">Opens Settings, at one of its pages if it's given one, or <see langword="null"/> when there isn't any.</param>
    /// <param name="showRunningApps">Shows what's open, to end some of it, or <see langword="null"/> when there's nothing to show it.</param>
    public static IReadOnlyList<BarMenu> For(
        DesktopWindow? front, WindowManager windows, Dialogs dialogs, Clipboard clipboard, Action leave,
        (string Name, Action Open)? desktopApp = null, DesktopApp? beside = null, Action<string?>? openSettings = null,
        Action? showRunningApps = null)
    {
        var text = dialogs.Text;
        List<MenuLine> system = [new(text["aboutSystem"]) { Chosen = dialogs.ShowAboutSystem }, MenuLine.Separator];
        if (desktopApp is var (name, open))
            system.Add(new(text.With("openApp", name)) { Chosen = open });
        if (openSettings is not null)
            system.Add(new(text["settings"]) { Chosen = () => openSettings(null) });
        if (showRunningApps is not null)
            system.Add(new(text["runningAppsMenu"]) { Chosen = showRunningApps });
        if (!system[^1].IsSeparator)
            system.Add(MenuLine.Separator);
        system.Add(new(text["returnToShell"]) { Shortcut = new('q', Control: true, Shift: true, Alt: false), Chosen = leave });
        List<BarMenu> menus = [new("Rh", BarTitle.System, system)];
        if (beside is not null && beside != front?.App)
        {
            menus.Add(ForApp(beside, dialogs));
            return menus;
        }

        if (front is null)
        {
            if (windows.Minimized.Count > 0)
                menus.Add(new(text["window"], BarTitle.Plain, [.. Minimized(windows)]));
            return menus;
        }

        if (front.App is { } app)
            menus.Add(ForApp(app, dialogs));

        List<MenuLine> file = [.. From(front, MenuRole.File)];
        if (!front.IsDesktop)
        {
            if (file.Count > 0)
                file.Add(MenuLine.Separator);
            file.Add(new(text["closeWindow"]) { Shortcut = Control('w'), Chosen = () => windows.AskToClose(front) });
        }

        if (file.Count > 0)
            menus.Add(new(text["file"], BarTitle.Plain, file));

        AddMenu("edit", [.. Editing(front.View, text, clipboard), .. From(front, MenuRole.Edit)]);
        AddStandard(MenuRole.View, "view");
        foreach (var menu in front.View.Document.Menus)
        {
            if (menu.Role is null)
                menus.Add(new(menu.Title, BarTitle.Plain, Lines(front, menu.Entries)));
        }

        List<MenuLine> window =
        [
            new(text["minimize"])
            {
                Shortcut = Control('m'),
                Chosen = () => windows.Minimize(front),
                Disabled = () => !front.CanMinimize,
            },
        ];
        if (windows.Minimized.Count > 0)
            window.AddRange([MenuLine.Separator, .. Minimized(windows)]);
        menus.Add(new(text["window"], BarTitle.Plain, window));

        AddStandard(MenuRole.Help, "help");
        return menus;

        void AddStandard(MenuRole role, string title) => AddMenu(title, From(front, role));

        void AddMenu(string title, IReadOnlyList<MenuLine> lines)
        {
            if (lines.Count > 0)
                menus.Add(new(text[title], BarTitle.Plain, lines));
        }
    }

    /// <summary>What drops down from a status item with menus. The system adds the way to quit its app, which may have no window.</summary>
    public static IReadOnlyList<MenuLine> ForStatusItem(DesktopWindow item, DesktopText text)
    {
        var menus = item.View.Document.Menus;
        if (menus.Count == 0)
            return [];
        List<MenuLine> lines = [.. Lines(item, menus is [var only] ? only.Entries : menus)];
        if (item.App is { } app)
            lines.AddRange([MenuLine.Separator, new(text.With("quitApp", app.Name)) { Chosen = app.Quit }]);
        return lines;
    }

    private static BarMenu ForApp(DesktopApp app, Dialogs dialogs) => new(app.Name, BarTitle.App,
    [
        new(dialogs.Text.With("aboutApp", app.Name)) { Chosen = () => dialogs.ShowAbout(app) },
        MenuLine.Separator,
        new(dialogs.Text.With("quitApp", app.Name)) { Shortcut = Control('q'), Chosen = app.Quit },
    ]);

    private static IEnumerable<MenuLine> Minimized(WindowManager windows) => windows.Minimized.Reverse().Take(MostMinimized)
        .Select(window => new MenuLine(window.Title) { Chosen = () => windows.Raise(window) });

    // What can be done with text, in any window that has some to do it with. It works on whatever the keyboard is on.
    public static IEnumerable<MenuLine> Editing(InterfaceView view, DesktopText text, Clipboard clipboard)
    {
        if (!view.HasText)
            return [];

        List<MenuLine> lines =
        [
            Line("undo", EditCommand.Undo, 'z'),
            Line("redo", EditCommand.Redo, 'z', shift: true),
            MenuLine.Separator,
            Line("cut", EditCommand.Cut, 'x'),
            Line("copy", EditCommand.Copy, 'c'),
            Line("paste", EditCommand.Paste, 'v'),
            MenuLine.Separator,
            Line("selectAll", EditCommand.SelectAll, 'a'),
        ];
        if (view.Document.Menus.Any(menu => menu.Role == MenuRole.Edit))
            lines.Add(MenuLine.Separator);
        return lines;

        MenuLine Line(string key, EditCommand command, char letter, bool shift = false) => new(text[key])
        {
            Shortcut = new(letter, Control: true, Shift: shift, Alt: false),
            Chosen = () => view.Do(command, clipboard),
            Disabled = () => !view.Can(command, clipboard),
        };
    }

    private static Shortcut Control(char key) => new(key, Control: true, Shift: false, Alt: false);

    private static IReadOnlyList<MenuLine> From(DesktopWindow window, MenuRole role)
    {
        foreach (var menu in window.View.Document.Menus)
        {
            if (menu.Role == role)
                return Lines(window, menu.Entries);
        }

        return [];
    }

    private static MenuLine[] Lines(DesktopWindow window, IReadOnlyList<MenuEntry> entries) =>
        [.. entries.Select(entry => Line(window, entry))];

    private static MenuLine Line(DesktopWindow window, MenuEntry entry) => entry switch
    {
        MenuItem item => new MenuLine(item.Title)
        {
            Shortcut = item.Shortcut,
            Chosen = () => window.ReportMenu(item.Name),
            Disabled = () => window.View.IsMenuDisabled(item.Name),
            Checked = () => window.View.IsMenuChecked(item.Name),
        },
        InterfaceMenu menu => new MenuLine(menu.Title)
        {
            Submenu = Lines(window, menu.Entries),
            Disabled = menu.Name is { } name ? () => window.View.IsMenuDisabled(name) : null,
        },
        _ => MenuLine.Separator,
    };
}
