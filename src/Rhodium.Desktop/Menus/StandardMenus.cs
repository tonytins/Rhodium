using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>
/// Puts the menu bar together: the system's menu, the app's own, then the standard ones with what the front window's document
/// adds to them. Every window has a way to be closed here, and every app a way to be quit.
/// </summary>
internal static class StandardMenus
{
    /// <param name="front">The window in front, or <see langword="null"/>.</param>
    /// <param name="leave">Goes back to the prompt.</param>
    public static IReadOnlyList<BarMenu> For(
        DesktopWindow? front, WindowManager windows, Dialogs dialogs, Action leave)
    {
        var text = dialogs.Text;
        List<BarMenu> menus =
        [
            new("Rh", BarTitle.System,
            [
                new(text["aboutSystem"]) { Chosen = dialogs.ShowAboutSystem },
                MenuLine.Separator,
                new(text["returnToShell"]) { Shortcut = new('q', Control: true, Shift: true, Alt: false), Chosen = leave },
            ]),
        ];
        if (front is null)
            return menus;

        if (front.App is { } app)
        {
            menus.Add(new(app.Name, BarTitle.App,
            [
                new(text.With("aboutApp", app.Name)) { Chosen = () => dialogs.ShowAbout(app) },
                MenuLine.Separator,
                new(text.With("quitApp", app.Name)) { Shortcut = Control('q'), Chosen = app.Quit },
            ]));
        }

        List<MenuLine> file = [.. From(front, MenuRole.File)];
        if (file.Count > 0)
            file.Add(MenuLine.Separator);
        file.Add(new(text["closeWindow"]) { Shortcut = Control('w'), Chosen = () => windows.Close(front) });
        menus.Add(new(text["file"], BarTitle.Plain, file));

        AddStandard(MenuRole.Edit, "edit");
        AddStandard(MenuRole.View, "view");
        foreach (var menu in front.View.Document.Menus)
        {
            if (menu.Role is null)
                menus.Add(new(menu.Title, BarTitle.Plain, Lines(front, menu.Entries)));
        }

        AddStandard(MenuRole.Help, "help");
        return menus;

        void AddStandard(MenuRole role, string title)
        {
            if (From(front, role) is { Count: > 0 } lines)
                menus.Add(new(text[title], BarTitle.Plain, lines));
        }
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
            Chosen = () => window.Pressed?.Invoke(item.Name),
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
