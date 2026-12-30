using System.Globalization;
using Cosmos.Executable.Lua;
using Rhodium.Bundles;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Vdb;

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

    /// <summary>The part of an app that the system asks for when it has the desktop.</summary>
    public const string DesktopPart = "desktop";

    /// <summary>How long an app's code may take to answer a button. The whole desktop waits for it.</summary>
    public static readonly TimeSpan HandlerLimit = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Reads a picture from its full path, or gives <see langword="null"/> when it can't, having said why. Left out, there are
    /// none, and what would have an icon shows a plain tile.
    /// </summary>
    public Func<string, Picture?>? LoadPicture { get; init; }

    /// <summary>Where what apps have to say goes.</summary>
    public NotificationCenter Notifications { get; init; } = new();

    /// <summary>What an app's <c>/</c> is on this computer, or <see langword="null"/> when they're the same, as in the kernel.</summary>
    public FileRoot? Root { get; init; }

    /// <summary>How the desktop looks, for an app that changes it.</summary>
    public LookSettings Look { get; init; } = new(new Wallpapers("", _ => null, _ => { }));

    /// <summary>Which computers can connect, and this machine's address, for an app that shows them. Left out, none ever can.</summary>
    public (VdbAccess Access, Func<string?> Address)? Vdb { get; init; }

    // How often to look for apps that were added or deleted while the desktop shows, which nothing else notices.
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(5);

    private readonly List<App> apps = [];
    private readonly Dictionary<string, Picture?> icons = new(StringComparer.Ordinal);
    private AppManager? opener;

    // What apps that show other apps have been told of, against how things are now.
    private int appChanges;
    private (int Apps, int Windows) told;
    private Appearance? toldLook;
    private object? toldVdb;
    private (string, ShellKind)? toldShell;
    private DateTime? toldMinute;
    private string folders = "";
    private TimeSpan nextLook;

    // Apps to open once no app's code is running, with the folder each was asked for from, and what to show.
    private readonly Queue<(string App, string Directory, string? Part)> asked = [];

    // What the app that's starting was opened to show, until it has been told, and the one that's being asked for a desktop.
    private string? opensAt;
    private App? givesDesktop;

    // Looking through the apps in every frame would be for nothing, until a window closes or an app is asked to quit.
    private bool mayHaveFinished;

    /// <summary>What keeps the desktop and the panel there, or <see langword="null"/> when nothing does. It's made with this, so it's given afterwards.</summary>
    public DesktopShell? Shell { get; set; }

    /// <summary>
    /// Whether an app's code is answering something someone did, rather than starting, or hearing from the system. What would get in
    /// the way of whatever they're doing can only open then.
    /// </summary>
    internal bool IsAnswering { get; set; }

    internal WindowManager Windows { get; } = windows ?? throw new ArgumentNullException(nameof(windows));

    internal Dialogs Dialogs { get; } = dialogs ?? throw new ArgumentNullException(nameof(dialogs));

    internal ITypeface Typeface => Dialogs.Typeface;

    internal string? StringsDirectory { get; } = stringsDirectory;

    internal IShellOutput Output { get; } = output ?? throw new ArgumentNullException(nameof(output));

    internal Action<string> Log { get; } = log ?? throw new ArgumentNullException(nameof(log));

    /// <summary>What opens the apps. It has to be made first with <see cref="AddTo"/>, so it's given afterwards, once.</summary>
    public AppManager Opener
    {
        internal get => opener ?? throw new InvalidOperationException("Nothing opens apps yet.");
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (opener is not null)
                throw new InvalidOperationException("Something already opens the apps.");
            opener = value;
            value.Supervisor.Started += _ => appChanges++;
            value.Supervisor.Ended += _ => appChanges++;
        }
    }

    /// <summary>Gives an app <c>foundation.ui</c>. It's what <see cref="AppManager"/> calls as each app opens.</summary>
    public void AddTo(LuaOwner owner, Bundle bundle)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(bundle);
        App app = new(owner, bundle.Identifier);
        var part = opensAt;
        opensAt = null;
        if (part == DesktopPart)
            givesDesktop = app;
        app.Shown = new DesktopApp(bundle.Name)
        {
            Version = bundle.Version,
            Description = bundle.Description,
            Icon = bundle.Icon,
            Quit = () => app.IsQuitting = mayHaveFinished = true,
        };
        apps.Add(app);
        owner.AddUndo(() =>
        {
            apps.Remove(app);
            Dialogs.CloseAbout(app.Shown);
        });
        UiLibrary.Open(owner, bundle, this, part);
        DesktopLibrary.Open(owner, bundle, this);
    }

    /// <summary>
    /// Asks for an app to be opened, or brought forward when it's open already, at the next <see cref="Tick"/>. Whoever asks can
    /// be an app itself, and its own code has to finish first.
    /// </summary>
    /// <param name="app">Its name, or its bundle's path.</param>
    /// <param name="directory">Where a path that isn't a full one starts.</param>
    /// <param name="part">What to show in it, by a name of its own that it listens for, or <see langword="null"/>.</param>
    public void Ask(string app, string directory, string? part = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(app);
        ArgumentNullException.ThrowIfNull(directory);
        asked.Enqueue((app, directory, part));
    }

    /// <summary>
    /// Opens an app, or brings its windows forward when it's open already. One that has none, only the desktop, is asked for one.
    /// </summary>
    /// <param name="output">Where the app writes as it starts, and why it can't.</param>
    /// <param name="part">What to show in it, by a name of its own that it listens for, or <see langword="null"/>.</param>
    /// <returns>Whether it's open.</returns>
    public bool OpenOrRaise(string app, string directory, IShellOutput output, string? part = null)
    {
        var open = Opener.FindOpen(app, directory);
        if (open is null)
        {
            if (!Start(app, directory, output, part))
                return false;
            open = Opener.FindOpen(app, directory);
        }
        else if (Raise(open.Owner) && part is null)
        {
            return true;
        }
        else if (part is null)
        {
            Show(open.Owner, null);
            return true;
        }

        if (part is not null && open is not null)
            Show(open.Owner, part);
        return true;
    }

    /// <summary>Opens an app for a part of the shell, unless it's open, and asks for its desktop when that's the part.</summary>
    /// <returns>Its process, or <see langword="null"/> when it couldn't be opened. It might still have given nothing.</returns>
    internal AppProcess? OpenPart(string app, ShellPart part)
    {
        var isDesktop = part == ShellPart.Desktop;
        try
        {
            if (Opener.FindOpen(app, "/") is null && !Start(app, "/", Output, isDesktop ? DesktopPart : null))
                return null;
            if (Opener.FindOpen(app, "/") is not { } open)
                return null;

            // The simplest app opens its desktop as it starts, and never listens.
            givesDesktop = isDesktop ? apps.Find(app => app.Owner == open.Owner) : null;
            if (givesDesktop is not null && Windows.Desktop is null)
                Show(open.Owner, DesktopPart);
            return open.Process;
        }
        finally
        {
            givesDesktop = null;
        }
    }

    private bool Start(string app, string directory, IShellOutput output, string? part)
    {
        opensAt = part;
        try
        {
            return Opener.OpenApp(app, directory, output, explainNeeds: part != DesktopPart);
        }
        finally
        {
            opensAt = null;
        }
    }

    /// <summary>
    /// Brings an app's windows to the front, in the order they already have. When they're all minimized, they all come back.
    /// </summary>
    /// <returns>Whether it had any.</returns>
    public bool Raise(LuaOwner owner)
    {
        var app = apps.Find(app => app.Owner == owner);
        if (app is null)
            return false;

        var shown = Windows.Windows.Where(app.Windows.Contains).ToArray();
        if (shown.Length == 0)
            shown = [.. Windows.Minimized.Where(app.Windows.Contains)];
        foreach (var window in shown)
            Windows.Raise(window);
        return shown.Length > 0;
    }

    /// <summary>Every app someone could open, by name.</summary>
    internal IReadOnlyList<ListedApp> List() =>
    [
        .. Opener.Available().Where(listing => listing.Bundle is { HasPanel: false })
            .Select(listing => (Bundle: listing.Bundle!, Path: FileRoot.Script(Root, listing.Path)))
            .OrderBy(app => app.Bundle.Name, StringComparer.OrdinalIgnoreCase)
            .Select(app => new ListedApp(app.Bundle.Name, IconOf(app.Bundle), () => Ask(app.Path, "/"))),
    ];

    // Each is read once, since the menu they're in can't wait for the disk every time it opens.
    private Picture? IconOf(Bundle bundle)
    {
        if (bundle.Icon is not { } path)
            return null;
        var key = $"{path} {bundle.Version}";
        if (!icons.TryGetValue(key, out var icon))
            icons[key] = icon = LoadPicture?.Invoke(path);
        return icon;
    }

    /// <summary>Whether a window is one of a process's.</summary>
    internal bool Owns(AppProcess process, DesktopWindow window) => Of(process)?.Windows.Contains(window) == true;

    /// <summary>Whether a process has a window someone could be using, minimized or not. The desktop and the panel aren't.</summary>
    internal bool HasWindows(AppProcess process) =>
        Of(process)?.Windows.Exists(window => window is { IsDesktop: false, Kind: DocumentKind.Window or DocumentKind.Shell }) == true;

    /// <summary>The identifier of an app that a window belongs to, or <see langword="null"/> when it has ended.</summary>
    internal string? IdentifierOf(DesktopApp shown) => apps.Find(app => app.Shown == shown)?.Identifier;

    /// <summary>What an app is called, going by its bundle's path, for when the bundle can't be asked.</summary>
    internal static string NameOf(string path)
    {
        var name = path[(path.LastIndexOf('/') + 1)..];
        return name.EndsWith(Bundle.Extension, StringComparison.OrdinalIgnoreCase) ? name[..^Bundle.Extension.Length] : name;
    }

    private App? Of(AppProcess process) => apps.Find(app => app.Owner == process.Owned);

    /// <summary>
    /// Ends the apps that crashed, saying so, those that were asked to quit, and those whose last window has closed, then opens the
    /// ones that were asked for. It's for between frames, when none of their code is running, since a window can be closed by the
    /// code that's answering it.
    /// </summary>
    public void Tick()
    {
        EndFinished(Opener.Supervisor);
        if (Shell is { } shell)
        {
            shell.Tick();

            // An app that just lost the panel ends before it's told of anything, since it has nothing left to show it on.
            EndFinished(Opener.Supervisor);
        }

        // Only those asked for by now: one that asks for another as it opens gets it in the next frame.
        for (var left = asked.Count; left > 0; left--)
        {
            var (app, directory, part) = asked.Dequeue();
            if (OpenOrRaise(app, directory, Output, part))
                continue;

            // The reason was written, but nobody can read that from here.
            var text = Dialogs.Text;
            Dialogs.ShowAlert(null, text.With("appNotOpened", NameOf(app)), text["appNotOpenedWhy"], [text["ok"]], cancel: 0);
        }

        TellOfChanges();
    }

    /// <summary>
    /// Has apps look again at what's there, for when someone comes back from the prompt, where anything could have been done.
    /// </summary>
    internal void LookAgain() => appChanges++;

    /// <summary>Keeps the function an app wants called when what's open, installed, or set changes.</summary>
    /// <returns>The one it had before, which is no longer needed.</returns>
    internal int? Listen(LuaOwner owner, int function)
    {
        if (apps.Find(app => app.Owner == owner) is not { } app)
            return null;
        var before = app.Listener;
        app.Listener = function;
        return before;
    }

    /// <summary>Keeps the function an app wants called when it's asked to show a part of itself.</summary>
    /// <returns>The one it had before, which is no longer needed.</returns>
    internal int? ListenForParts(LuaOwner owner, int function)
    {
        if (apps.Find(app => app.Owner == owner) is not { } app)
            return null;
        var before = app.PartListener;
        app.PartListener = function;
        return before;
    }

    // An app that doesn't listen has only come forward. With no part, it was opened again when it had no window to bring forward.
    private void Show(LuaOwner owner, string? part)
    {
        if (apps.Find(app => app.Owner == owner)?.PartListener is not { } function || owner.IsDisposed)
            return;
        owner.Call(function, lua =>
        {
            if (part is null)
                lua.PushNil();
            else
                lua.PushString(LuaText.Encode(part));
            return 1;
        }, Output, owner.Interpreter.WorkingDirectory ?? "/", ScriptStop.After(HandlerLimit));
    }

    // At most once a frame for each kind of change, however much has changed.
    private void TellOfChanges()
    {
        if (!apps.Exists(app => app.Listener is not null))
            return;

        var now = Opener.Supervisor.Now;
        if (now >= nextLook)
        {
            nextLook = now + BetweenLooks;
            var found = string.Join('\n', Opener.Folders());
            if (found != folders)
                appChanges++;
            folders = found;
        }

        if (appChanges != told.Apps)
        {
            told.Apps = appChanges;
            Tell("apps");
        }

        if (Windows.Changes != told.Windows)
        {
            told.Windows = Windows.Changes;
            Tell("windows");
        }

        if (Look.Current != toldLook)
        {
            toldLook = Look.Current;
            Tell("look");
        }

        if (Vdb is var (access, _))
        {
            var state = (access.IsOn, access.Problem, access.Connected, access.Computers.Count, access.Computers.LastOrDefault());
            if (!state.Equals(toldVdb))
            {
                toldVdb = state;
                Tell("vdb");
            }
        }

        var arranged = Shell is null ? ((string, ShellKind)?)null : (Shell.ChosenDesktop, Shell.Shell);
        if (arranged != toldShell)
        {
            toldShell = arranged;
            Tell("shell");
        }

        // The minute the menu bar shows, which moves with the offset from UTC as well.
        var minute = Notifications.Now is { } time ? time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute)) : (DateTime?)null;
        if (minute != toldMinute)
        {
            toldMinute = minute;
            Tell("clock");
        }
    }

    private void Tell(string what)
    {
        foreach (var app in apps.ToArray())
        {
            if (app.Listener is not { } function || app.Owner.IsDisposed)
                continue;
            app.Owner.Call(function, lua =>
            {
                lua.PushString(what);
                return 1;
            }, Output, app.Owner.Interpreter.WorkingDirectory ?? "/", ScriptStop.After(HandlerLimit));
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
            else if (Of(process)!.IsQuitting)
                supervisor.End(process, EndingKind.Quit, $"{process.Name} quit.");
            else
                supervisor.End(process, EndingKind.Finished, $"{process.Name} had nothing left to show.");
        }
    }

    // Its windows are gone by now, so without this it would seem to have vanished. The prompt has the errors that led to it.
    private void ReportCrash(AppProcess process)
    {
        if (process.Ending is not { Kind: EndingKind.Crashed } ending)
            return;

        Output.WriteLine(ending.Reason);
        if (Shell?.IsPart(process) == true)
            return; // It's started again, which is said once it has.
        var text = Dialogs.Text;
        Dialogs.ShowAlert(null, text.With("appCrashed", process.Name), text["appCrashedWhy"], [text["ok"]], cancel: 0);
    }

    /// <summary>What the desktop shows about an app.</summary>
    internal DesktopApp Shown(LuaOwner owner) =>
        apps.Find(app => app.Owner == owner)?.Shown ?? throw new InvalidOperationException($"{owner.Name} has ended.");

    /// <summary>Sends what an app has to say, with its name and icon.</summary>
    internal void Notify(LuaOwner owner, string text)
    {
        if (apps.Find(app => app.Owner == owner) is not { } app)
            return;
        app.Picture ??= app.Shown.Icon is { } icon ? LoadPicture?.Invoke(icon) : null;
        Notifications.Send(app.Shown.Name, app.Picture, text);
    }

    /// <summary>Whether an app has a status item already.</summary>
    internal bool HasStatusItem(LuaOwner owner) => apps.Find(app => app.Owner == owner)?.HasStatusItem == true;

    /// <summary>
    /// Whether an app has as many windows, or alerts, as it can. They're counted apart, so an app with every window it can have
    /// can still ask about one of them.
    /// </summary>
    internal bool IsFull(LuaOwner owner, bool alerts) => apps.Find(app => app.Owner == owner) is { } app
        && app.Windows.Count(window => window.Kind is DocumentKind.Window or DocumentKind.Shell && window.IsAlert == alerts) >= MostWindows;

    /// <summary>
    /// Turns down one window too many. When someone asked for it, they're told, and it isn't held against the app: crashing it
    /// would take all the others along. An app that opens them by itself is failing.
    /// </summary>
    internal void RefuseWindow(LuaOwner owner)
    {
        if (!IsAnswering || apps.Find(app => app.Owner == owner) is not { } app)
            return;
        owner.WasRefused = true;
        if (app.WasToldOfLimit)
            return;
        app.WasToldOfLimit = true;
        Notify(owner, Dialogs.Text.With("mostWindows", MostWindows.ToString(CultureInfo.InvariantCulture)));
    }

    internal void Add(LuaOwner owner, DesktopWindow window)
    {
        if (apps.Find(app => app.Owner == owner) is { } app)
        {
            app.Windows.Add(window);

            // An app that lives in the menu bar isn't over when its alert is answered.
            app.HadWindow |= HoldsOpen(window) && !(window.IsAlert && app.HasStatusItem);
        }

        if (GivesDesktop(owner, window))
            Windows.OpenDesktop(window);
        else if (!Windows.IsOpen(window))
            Windows.Open(window);
    }

    /// <summary>Whether a shell screen an app opens is the desktop it was asked for.</summary>
    internal bool IsAskedForDesktop(LuaOwner owner) => givesDesktop is not null && givesDesktop.Owner == owner;

    private bool GivesDesktop(LuaOwner owner, DesktopWindow window) => window.IsScreen && IsAskedForDesktop(owner);

    internal void Remove(LuaOwner owner, DesktopWindow window)
    {
        if (apps.Find(app => app.Owner == owner) is { } app && app.Windows.Remove(window))
            app.WasToldOfLimit = false;
        mayHaveFinished = true;
    }

    // An app is over once it has none of these left. A drawer and a status item only go with something else.
    private static bool HoldsOpen(DesktopWindow window) => window.Kind is DocumentKind.Window or DocumentKind.Shell or DocumentKind.Panel;

    private sealed class App(LuaOwner owner, string identifier)
    {
        public LuaOwner Owner { get; } = owner;

        public string Identifier { get; } = identifier;

        public DesktopApp Shown { get; set; } = null!;

        public List<DesktopWindow> Windows { get; } = [];

        /// <summary>Whether someone has heard that it can't open more, since one last closed.</summary>
        public bool WasToldOfLimit { get; set; }

        /// <summary>Its function that hears what changes on the desktop.</summary>
        public int? Listener { get; set; }

        /// <summary>Its function that hears which part of it to show.</summary>
        public int? PartListener { get; set; }

        /// <summary>Its icon, once it has been needed.</summary>
        public Drawing.Picture? Picture { get; set; }

        /// <summary>Whether it has had something to look at. A drawer, or a status item, comes and goes beside that.</summary>
        public bool HadWindow { get; set; }

        public bool HasStatusItem => Windows.Exists(window => window.Kind == DocumentKind.StatusItem);

        public bool IsQuitting { get; set; }

        public bool IsFinished => IsQuitting || (HadWindow && !Windows.Exists(HoldsOpen));
    }
}
