using Avalonia;
using Rhodium.Roundhouse.Logging;
using Rhodium.Shell;

namespace Rhodium.Roundhouse;

/// <summary>Starts Roundhouse, with the project or the file to open if one is named: <c>Roundhouse Notes.rproj</c>.</summary>
public static class Program
{
    /// <summary>Which build this is.</summary>
    public static SystemVersion Version { get; } = new(
        $"{ThisAssembly.Git.SemVer.Major}.{ThisAssembly.Git.SemVer.Minor}.{ThisAssembly.Git.SemVer.Patch}",
        ThisAssembly.Git.Commit,
        ThisAssembly.Git.IsDirty);

    [STAThread]
    public static int Main(string[] args)
    {
        // The log comes first, so failing to start leaves something to read.
        RoundhouseLog.Configure(RoundhouseLog.DefaultFolder);
        var log = RoundhouseLog.For("Roundhouse");
        Words.Report = problem => log.Warn(problem);
        log.Info("Roundhouse {Version} started.", Version);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            log.Fatal(e.ExceptionObject as Exception, "Roundhouse stopped.");
            RoundhouseLog.Flush();
        };

        try
        {
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            RoundhouseLog.Flush();
        }
    }

    /// <summary>Roundhouse for Avalonia to run.</summary>
    /// <remarks>
    /// On X11, the window manager draws the title bar unless Avalonia is asked to draw the frame, which the bar needs to be the title
    /// bar. Avalonia 12 calls that experimental, so it's asked only where the bar would be one.
    /// </remarks>
    public static AppBuilder BuildAvaloniaApp()
    {
#pragma warning disable AVALONIA_X11_CSD
        X11PlatformOptions x11 = new() { EnableDrawnDecorations = TitleBars.TitleBarRules.Merges() };
#pragma warning restore AVALONIA_X11_CSD
        return AppBuilder.Configure<App>().UsePlatformDetect().With(x11).LogToTrace();
    }
}
