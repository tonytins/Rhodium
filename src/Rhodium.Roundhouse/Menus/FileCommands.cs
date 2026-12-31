using Avalonia;
using Avalonia.Input;

namespace Rhodium.Roundhouse.Menus;

/// <summary>The commands that don't depend on what's open, so they're the same whichever window they're in.</summary>
internal sealed class FileCommands
{
    /// <param name="workbench">Carries them out.</param>
    public FileCommands(Workbench workbench)
    {
        NewProject = new MenuCommand(Words.Of("newProjectMenu"), () => _ = workbench.NewProjectAsync(), With(Key.N, KeyModifiers.Shift));
        OpenProject = new MenuCommand(Words.Of("openProjectMenu"), () => _ = workbench.AskForProjectAsync(), With(Key.O));
        OpenInterface = new MenuCommand(Words.Of("openInterfaceMenu"), () => _ = workbench.AskForInterfaceAsync(), With(Key.O, KeyModifiers.Shift));
        Quit = new MenuCommand(Words.Of("quit"), workbench.Quit, With(Key.Q));
        About = new MenuCommand(Words.Of("about"), workbench.ShowAbout);
    }

    public MenuCommand NewProject { get; }

    public MenuCommand OpenProject { get; }

    public MenuCommand OpenInterface { get; }

    public MenuCommand Quit { get; }

    public MenuCommand About { get; }

    /// <summary>A key with the one this computer uses for commands.</summary>
    public static KeyGesture With(Key key, KeyModifiers more = KeyModifiers.None) =>
        new(key, (Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control) | more);

    /// <summary>The File menu with nothing open.</summary>
    /// <param name="hasQuit">Whether it has Quit, which macOS has in the app's own menu.</param>
    public MenuGroup ForWelcome(Action close, bool hasQuit)
    {
        MenuCommand closes = new(Words.Of("close"), close, With(Key.W));
        MenuEntry[] rest = hasQuit ? [new MenuSeparator(), closes, Quit] : [new MenuSeparator(), closes];
        return new MenuGroup(Words.Of("file"), [NewProject, OpenProject, OpenInterface, .. rest]);
    }
}
