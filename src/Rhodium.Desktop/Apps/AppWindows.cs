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

    /// <summary>What an app's <c>/</c> is on this computer, or <see langword="null"/> when they're the same, as in the kernel.</summary>
    public FileRoot? Root { get; init; }

    private readonly List<App> apps = [];

    // Apps to open once no app's code is running, with the folder each was asked for from.
    private readonly Queue<(string App, string Directory)> asked = [];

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
        DesktopLibrary.Open(owner, bundle, this);
    }

    /// <summary>
    /// Asks for an app to be opened, or brought forward when it's open already, at the next <see cref="Tick"/>. Whoever asks can
    /// be an app itself, and its own code has to finish first.
    /// </summary>
    /// <param name="app">Its name, or its bundle's path.</param>
    /// <param name="directory">Where a path that isn't a full one starts.</param>
    public void Ask(string app, string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(app);
        ArgumentNullException.ThrowIfNull(directory);
        asked.Enqueue((app, directory));
    }

    /// <summary>Opens an app, or brings its windows forward when it's open already.</summary>
    /// <param name="output">Where the app writes as it starts, and why it can't.</param>
    /// <returns>Whether it's open.</returns>
    public bool OpenOrRaise(AppManager manager, string app, string directory, IShellOutput output)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if (manager.FindOpen(app, directory) is not { } open)
            return manager.OpenApp(app, directory, output);
        Raise(open.Owner);
        return true;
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
    /// Ends the apps that crashed, saying so, those that were asked to quit, and those whose last window has closed, then opens the
    /// ones that were asked for. It's for between frames, when none of their code is running, since a window can be closed by the
    /// code that's answering it.
    /// </summary>
    public void Tick(AppManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        EndFinished(manager.Supervisor);

        // Only those asked for by now: one that asks for another as it opens gets it in the next frame.
        for (var left = asked.Count; left > 0; left--)
        {
            var (app, directory) = asked.Dequeue();
            if (OpenOrRaise(manager, app, directory, Output))
                continue;

            // The reason was written, but nobody can read that from here.
            var text = Dialogs.Text;
            var name = app[(app.LastIndexOf('/') + 1)..];
            if (name.EndsWith(Bundle.Extension, StringComparison.OrdinalIgnoreCase))
                name = name[..^Bundle.Extension.Length];
            Dialogs.ShowAlert(null, text.With("appNotOpened", name), text["appNotOpenedWhy"], [text["ok"]], cancel: 0);
        }
    }

    private void EndFinished(Supervisor supervisor)
    {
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
