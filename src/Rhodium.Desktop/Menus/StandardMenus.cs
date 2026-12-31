using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>What the system's own menu can do besides what's always in it.</summary>
/// <param name="Leave">Goes back to the prompt.</param>
/// <param name="DesktopApp">The app that's always a menu away, or <see langword="null"/>.</param>
/// <param name="OpenSettings">Opens Settings, at one of its pages if it's given one, or <see langword="null"/> when there isn't any.</param>
/// <param name="ShowRunningApps">Shows what's open, to end some of it, or <see langword="null"/> when there's nothing to show it.</param>
/// <param name="Lock">Locks the screen, or <see langword="null"/> when nothing can.</param>
/// <param name="Apps">Every app there is to open, or <see langword="null"/> when they're somewhere else on the screen.</param>
internal sealed record SystemMenu(
    Action Leave, (string Name, Action Open)? DesktopApp = null, Action<string?>? OpenSettings = null, Action? ShowRunningApps = null,
    Action? Lock = null, Func<IReadOnlyList<ListedApp>>? Apps = null);

/// <summary>An app in the system's menu.</summary>
internal sealed record ListedApp(string Name, Picture? Icon, Action Open);

/// <summary>
/// Puts the menus together: the system's, then a window's standard ones with what its document adds to them. In a menu bar, the app has a
/// menu of its own and there's one for the windows that are minimized. In a window, what those have is in File and Help. Either way, every
/// window has a way to be closed, and every app a way to be quit.
/// </summary>
internal static class StandardMenus
{
    // Newest first. The panel has the rest, and opening an app brings back everything of its own.
    private const int MostMinimized = 20;

    /// <summary>The most apps in one menu, so it fits the screen. The rest are in another at its end.</summary>
    internal const int MostApps = 20;

    /// <summary>The system's menu.</summary>
    public static BarMenu ForSystem(SystemMenu system, Dialogs dialogs)
    {
        var text = dialogs.Text;
        List<MenuLine> lines = system.Apps is null ? [] : [MenuLine.Separator];
        lines.AddRange([new(text["aboutSystem"]) { Chosen = dialogs.ShowAboutSystem }, MenuLine.Separator]);

        // With every app listed, these two are already there.
        if (system is { Apps: null, DesktopApp: var (name, open) })
            lines.Add(new(text.With("openApp", name)) { Chosen = open });
        if (system is { Apps: null, OpenSettings: { } openSettings })
            lines.Add(new(text["settings"]) { Chosen = () => openSettings(null) });
        if (system.ShowRunningApps is { } showRunningApps)
            lines.Add(new(text["runningAppsMenu"]) { Chosen = showRunningApps });
        if (!lines[^1].IsSeparator)
            lines.Add(MenuLine.Separator);
        if (system.Lock is { } lockScreen)
            lines.Add(new(text["lockScreen"]) { Shortcut = new('l', Control: true, Shift: false, Alt: true), Chosen = lockScreen });
        lines.Add(new(text["returnToShell"]) { Shortcut = new('q', Control: true, Shift: true, Alt: false), Chosen = system.Leave });
        return new("Rh", BarTitle.System, lines)
        {
            Listed = system.Apps is { } apps ? () => Apps(apps(), text) : null,
        };
    }

    /// <summary>What a menu bar has after the system's menu.</summary>
    /// <param name="front">The window in front, or <see langword="null"/>.</param>
    /// <param name="beside">
    /// The app that has the keyboard beside the windows, or <see langword="null"/>. When it isn't the one in front, its own menu takes
    /// the place of theirs.
    /// </param>
    public static IReadOnlyList<BarMenu> InBar(DesktopWindow? front, WindowManager windows, Dialogs dialogs, Clipboard clipboard, DesktopApp? beside = null)
    {
        var text = dialogs.Text;
        if (beside is not null && beside != front?.App)
            return [ForApp(beside, dialogs)];
        if (front is null)
            return windows.Minimized.Count > 0 ? [new(text["window"], BarTitle.Plain, [.. Minimized(windows)])] : [];

        List<BarMenu> menus = front.App is { } app ? [ForApp(app, dialogs)] : [];
        Add(menus, text["file"], [From(front, MenuRole.File), front.IsDesktop ? [] : [Close(front, windows, text)]]);
        AddOwn(menus, front, text, clipboard);
        Add(menus, text["window"], [[Minimize(front, windows, text)], Minimized(windows)]);
        Add(menus, text["help"], [From(front, MenuRole.Help)]);
        return menus;
    }

    /// <summary>What a window has in a row of its own.</summary>
    public static IReadOnlyList<BarMenu> InWindow(DesktopWindow window, WindowManager windows, Dialogs dialogs, Clipboard clipboard)
    {
        var text = dialogs.Text;
        var (about, quit) = window.App is { } app ? (About(app, dialogs), Quit(app, text)) : (null, null);
        List<BarMenu> menus = [];
        Add(menus, text["file"],
        [
            From(window, MenuRole.File),
            window.IsDesktop ? [] : [Minimize(window, windows, text), Close(window, windows, text)],
            quit is null ? [] : [quit],
        ]);
        AddOwn(menus, window, text, clipboard);
        Add(menus, text["help"], [From(window, MenuRole.Help), about is null ? [] : [about]]);
        return menus;
    }

    /// <summary>The menus for an app with the keyboard beside the windows, whose shortcuts have to work with no row to show them in.</summary>
    public static IReadOnlyList<BarMenu> Beside(DesktopApp app, Dialogs dialogs) => [ForApp(app, dialogs)];

    // Edit, View, and whatever menus the document has of its own.
    private static void AddOwn(List<BarMenu> menus, DesktopWindow window, DesktopText text, Clipboard clipboard)
    {
        Add(menus, text["edit"], [[.. Editing(window.View, text, clipboard), .. From(window, MenuRole.Edit)]]);
        Add(menus, text["view"], [From(window, MenuRole.View)]);
        foreach (var menu in window.View.Document.Menus)
        {
            if (menu.Role is null)
                menus.Add(new(menu.Title, BarTitle.Plain, Lines(window, menu.Entries)));
        }
    }

    // A line goes between one group and the next. A menu with nothing in it is left out.
    private static void Add(List<BarMenu> menus, string title, IEnumerable<MenuLine>[] groups)
    {
        List<MenuLine> lines = [];
        foreach (var group in groups)
        {
            var before = lines.Count;
            lines.AddRange(group);
            if (before > 0 && lines.Count > before)
                lines.Insert(before, MenuLine.Separator);
        }

        if (lines.Count > 0)
            menus.Add(new(title, BarTitle.Plain, lines));
    }

    private static IReadOnlyList<MenuLine> Apps(IReadOnlyList<ListedApp> apps, DesktopText text)
    {
        MenuLine[] lines = [.. apps.Take(MostApps).Select(app => new MenuLine(app.Name) { IsApp = true, Icon = app.Icon, Chosen = app.Open })];
        return apps.Count <= MostApps ? lines : [.. lines, new(text["moreApps"]) { Submenu = Apps([.. apps.Skip(MostApps)], text) }];
    }

    private static MenuLine Close(DesktopWindow window, WindowManager windows, DesktopText text) =>
        new(text["closeWindow"]) { Shortcut = Control('w'), Chosen = () => windows.AskToClose(window) };

    private static MenuLine Minimize(DesktopWindow window, WindowManager windows, DesktopText text) => new(text["minimize"])
    {
        Shortcut = Control('m'),
        Chosen = () => windows.Minimize(window),
        Disabled = () => !window.CanMinimize,
    };

    private static MenuLine About(DesktopApp app, Dialogs dialogs) =>
        new(dialogs.Text.With("aboutApp", app.Name)) { Chosen = () => dialogs.ShowAbout(app) };

    private static MenuLine Quit(DesktopApp app, DesktopText text) =>
        new(text.With("quitApp", app.Name)) { Shortcut = Control('q'), Chosen = app.Quit };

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

    private static BarMenu ForApp(DesktopApp app, Dialogs dialogs) =>
        new(app.Name, BarTitle.App, [About(app, dialogs), MenuLine.Separator, Quit(app, dialogs.Text)]);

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
