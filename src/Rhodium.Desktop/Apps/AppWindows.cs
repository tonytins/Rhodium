using Rhodium.Bundles;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Windows;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>Which windows belong to which app. An app whose last window closes has nothing left to show, so it ends.</summary>
/// <param name="windows">Where the windows go.</param>
/// <param name="dialogs">What opens alerts, and says when an app has crashed.</param>
/// <param name="output">Where an app's code writes when a window calls it.</param>
/// <param name="log">Where the system says what it noticed about a document.</param>
/// <param name="stringsDirectory">The string tables every app shares, or <see langword="null"/> for none.</param>
public sealed class AppWindows(
    WindowManager windows, Dialogs dialogs, IShellOutput output, Action<string> log, string? stringsDirectory = null)
{
    /// <summary>The most windows an app can have open, alerts included, so one that opens them in a loop can't fill the memory.</summary>
    public const int MostWindows = 100;

    /// <summary>How long an app's code may take to answer a button. The whole desktop waits for it.</summary>
    public static readonly TimeSpan HandlerLimit = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Reads a picture from its full path, or gives <see langword="null"/> when it can't, having said why. Left out, there are
    /// none, and what would have an icon shows a plain tile.
    /// </summary>
    public Func<string, Picture?>? LoadPicture { get; init; }

    private readonly List<App> apps = [];

    // Looking through the apps in every frame would be for nothing, until a window closes or an app is asked to quit.
    private bool mayHaveFinished;

    internal WindowManager Windows { get; } = windows ?? throw new ArgumentNullException(nameof(windows));

    internal Dialogs Dialogs { get; } = dialogs ?? throw new ArgumentNullException(nameof(dialogs));

    internal ITypeface Typeface => Dialogs.Typeface;

    internal string? StringsDirectory { get; } = stringsDirectory;

    internal IShellOutput Output { get; } = output ?? throw new ArgumentNullException(nameof(output));

    internal Action<string> Log { get; } = log ?? throw new ArgumentNullException(nameof(log));

    /// <summary>Gives an app <c>foundation.ui</c>. It's what <see cref="AppManager"/> calls as each app opens.</summary>
    public void AddTo(LuaOwner owner, Bundle bundle)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(bundle);
        App app = new(owner);
        app.Shown = new DesktopApp(bundle.Name)
        {
            Version = bundle.Version,
            Description = bundle.Description,
            Quit = () => app.IsQuitting = mayHaveFinished = true,
        };
        apps.Add(app);
        owner.AddUndo(() =>
        {
            apps.Remove(app);
            Dialogs.CloseAbout(app.Shown);
        });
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
    /// Ends the apps that crashed, saying so, those that were asked to quit, and those whose last window has closed. It's for between frames, when none of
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
            if (apps.Find(app => app.Owner == process.Owned) is not { IsFinished: true })
                continue;
            if (process.IsBusy)
                mayHaveFinished = true;
            else
                supervisor.End(process, EndingKind.Quit, $"{process.Name} quit.");
        }
    }

    // Its windows are gone by now, so without this it would seem to have vanished. The prompt has the errors that led to it.
    private void ReportCrash(AppProcess process)
    {
        if (process.Ending is not { Kind: EndingKind.Crashed } ending)
            return;

        Output.WriteLine(ending.Reason);
        var text = Dialogs.Text;
        Dialogs.ShowAlert(null, text.With("appCrashed", process.Name), text["appCrashedWhy"], [text["ok"]], cancel: 0);
    }

    /// <summary>What the desktop shows about an app.</summary>
    internal DesktopApp Shown(LuaOwner owner) =>
        apps.Find(app => app.Owner == owner)?.Shown ?? throw new InvalidOperationException($"{owner.Name} has ended.");

    /// <summary>Whether an app has as many windows as it can.</summary>
    internal bool IsFull(LuaOwner owner) => apps.Find(app => app.Owner == owner) is { Windows.Count: >= MostWindows };

    internal void Add(LuaOwner owner, DesktopWindow window)
    {
        if (apps.Find(app => app.Owner == owner) is { } app)
        {
            app.Windows.Add(window);
            app.HadWindow = true;
        }

        if (!Windows.Windows.Contains(window))
            Windows.Open(window);
    }

    internal void Remove(LuaOwner owner, DesktopWindow window)
    {
        apps.Find(app => app.Owner == owner)?.Windows.Remove(window);
        mayHaveFinished = true;
    }

    private sealed class App(LuaOwner owner)
    {
        public LuaOwner Owner { get; } = owner;

        public DesktopApp Shown { get; set; } = null!;

        public List<DesktopWindow> Windows { get; } = [];

        public bool HadWindow { get; set; }

        public bool IsQuitting { get; set; }

        public bool IsFinished => IsQuitting || (HadWindow && Windows.Count == 0);
    }
}
