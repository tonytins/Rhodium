namespace Rhodium;

/// <summary>Where the system keeps its files, so the kernel, the shell, and the tests agree on the layout.</summary>
/// <param name="Root">The disk they're on, such as <c>/mnt</c>, without a slash at the end.</param>
public sealed record SystemPaths(string Root)
{
    /// <summary>The system's own files, written from the kernel at every boot. Nothing else may change them.</summary>
    public string System => $"{Root}/system";

    /// <summary>The commands written in Lua, a file each.</summary>
    public string Commands => $"{System}/commands";

    /// <summary>The Lua modules commands and apps share, which <c>require</c> finds.</summary>
    public string Library => $"{System}/lib";

    /// <summary>The system's apps.</summary>
    public string Apps => $"{System}/apps";

    /// <summary>The app that has the desktop until another is chosen. It's an app like any other.</summary>
    public string DesktopApp => $"{Apps}/Files.app";

    /// <summary>The app that has the panel at the bottom of the screen, until another way to arrange the desktop is chosen.</summary>
    public string DockApp => $"{Apps}/Dock.app";

    /// <summary>The app that shows the open windows in a bar along the bottom, in the other arrangement.</summary>
    public string TaskbarApp => $"{Apps}/Taskbar.app";

    /// <summary>The app that changes the system's settings, which the system's own menus open.</summary>
    public string SettingsApp => $"{Apps}/Settings.app";

    /// <summary>The string tables every app shares.</summary>
    public string Strings => $"{System}/strings";

    /// <summary>The pictures that can go behind the windows.</summary>
    public string Wallpapers => $"{System}/wallpaper";

    /// <summary>The font the desktop's text is drawn in.</summary>
    public string InterfaceFont => $"{System}/fonts/OpenSans-Regular.ttf";

    /// <summary>The font for text whose letters have to line up, such as Terminal's.</summary>
    public string MonospaceFont => $"{System}/fonts/FiraCode-Regular.ttf";

    /// <summary>What the lock screen looks like.</summary>
    public string LockScreen => $"{System}/lock.uix";

    /// <summary>The script that runs once as the system starts.</summary>
    public string InitScript => $"{System}/init.lua";

    /// <summary>The computers this build trusts, by their public keys. Only a developer's own build has it.</summary>
    public string DeveloperFile => $"{System}/developer.local";

    /// <summary>Where an app that a computer is sending waits until all of it is here.</summary>
    public string Incoming => $"{Root}/incoming";

    /// <summary>The files of whoever uses the system, where the shell starts.</summary>
    public string User => $"{Root}/user";

    /// <summary>The apps they added.</summary>
    public string UserApps => $"{User}/apps";
}
