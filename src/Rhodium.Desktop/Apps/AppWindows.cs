using Rhodium.Bundles;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Windows;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>Which windows belong to which app. An app whose last window closes has nothing left to show, so it ends.</summary>
/// <param name="windows">Where the windows go.</param>
/// <param name="typeface">What their text is measured with.</param>
/// <param name="output">Where an app's code writes when a window calls it.</param>
/// <param name="log">Where the system says what it noticed about a document.</param>
public sealed class AppWindows(WindowManager windows, ITypeface typeface, IShellOutput output, Action<string> log)
{
    /// <summary>How long an app's code may take to answer a button. The whole desktop waits for it.</summary>
    public static readonly TimeSpan HandlerLimit = TimeSpan.FromSeconds(5);

    private readonly List<App> apps = [];

    // Looking through the apps in every frame would be for nothing, until a window closes.
    private bool mayHaveFinished;

    internal WindowManager Windows { get; } = windows ?? throw new ArgumentNullException(nameof(windows));

    internal ITypeface Typeface { get; } = typeface ?? throw new ArgumentNullException(nameof(typeface));

    internal IShellOutput Output { get; } = output ?? throw new ArgumentNullException(nameof(output));

    internal Action<string> Log { get; } = log ?? throw new ArgumentNullException(nameof(log));

    /// <summary>Gives an app <c>foundation.ui</c>. It's what <see cref="AppManager"/> calls as each app opens.</summary>
    public void AddTo(LuaOwner owner, Bundle bundle)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(bundle);
        App app = new(owner, bundle);
        apps.Add(app);
        owner.AddUndo(() => apps.Remove(app));
        UiLibrary.Open(owner, bundle, this);
    }

    /// <summary>Brings an app's windows to the front, in the order they already have.</summary>
    /// <returns>Whether it had any.</returns>
    public bool Raise(LuaOwner owner)
    {
        var app = apps.Find(app => app.Owner == owner);
        if (app is null || app.Windows.Count == 0)
            return false;

        foreach (var window in Windows.Windows.Where(app.Windows.Contains).ToArray())
            Windows.Raise(window);
        return true;
    }

    /// <summary>
    /// Ends the apps that crashed, saying so, and those whose last window has closed. It's for between frames, when none of
    /// their code is running, since a window can be closed by the code that's answering it.
    /// </summary>
    public void Tick(Supervisor supervisor)
    {
        ArgumentNullException.ThrowIfNull(supervisor);
        supervisor.Ended += ReportCrash;
        try
        {
            supervisor.Tick();
        }
        finally
        {
            supervisor.Ended -= ReportCrash;
        }

        if (!mayHaveFinished)
            return;

        mayHaveFinished = false;
        foreach (var process in supervisor.Processes.ToArray())
        {
            if (apps.Find(app => app.Owner == process.Owned) is not { HadWindow: true, Windows.Count: 0 })
                continue;
            if (process.IsBusy)
                mayHaveFinished = true;
            else
                supervisor.End(process, EndingKind.Quit, $"{process.Name} quit.");
        }
    }

    // Its windows are gone by now, so without this it would seem to have vanished.
    private void ReportCrash(AppProcess process)
    {
        if (process.Ending is { Kind: EndingKind.Crashed } ending)
            Output.WriteLine(ending.Reason);
    }

    internal void Add(LuaOwner owner, DesktopWindow window)
    {
        if (apps.Find(app => app.Owner == owner) is { } app)
        {
            app.Windows.Add(window);
            app.HadWindow = true;
        }

        Windows.Open(window);
    }

    internal void Remove(LuaOwner owner, DesktopWindow window)
    {
        apps.Find(app => app.Owner == owner)?.Windows.Remove(window);
        mayHaveFinished = true;
    }

    private sealed record App(LuaOwner Owner, Bundle Bundle)
    {
        public List<DesktopWindow> Windows { get; } = [];

        public bool HadWindow { get; set; }
    }
}
