using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Rhodium.Roundhouse.Logging;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Running;

namespace Rhodium.Roundhouse;

/// <summary>Roundhouse as an application: how it looks, and what it starts with.</summary>
public sealed class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Menus.MenuLetters.Listen();
        Resources.MergedDictionaries.Add(Skin.Make());

        // What's Avalonia's own, such as a menu, has the same accent.
        var theme = Styles.OfType<FluentTheme>().Single();
        theme.Palettes[ThemeVariant.Light] = new ColorPaletteResources { Accent = Skin.AccentOf(isDark: false) };
        theme.Palettes[ThemeVariant.Dark] = new ColorPaletteResources { Accent = Skin.AccentOf(isDark: true) };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Closing what's open goes back to the welcome window, so having no window for a moment isn't the end.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var log = RoundhouseLog.For("Roundhouse");
            Workbench workbench = new(
                new SystemFiles(problem => RoundhouseLog.For("Rhodium").Warn(problem)),
                WindowParts.ForThisComputer,
                new Memory(Memory.DefaultFile, problem => log.Warn(problem)),
                RhodiumPlace.OnThisComputer,
                () => desktop.TryShutdown());
            workbench.Showed += window => desktop.MainWindow = window;
            if (OperatingSystem.IsMacOS())
                NativeMenu.SetMenu(this, new NativeMenu { new NativeMenuItem(Words.Of("about")) { Command = new Menus.Runner(workbench.ShowAbout) } });

            // The window carries on after an error nothing caught, so nobody's work is lost with it.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                workbench.Report(e.Exception);
                e.Handled = true;
            };
            desktop.Startup += async (_, _) => await workbench.StartAsync(desktop.Args is [var path, ..] ? path : null);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
