using Rhodium.Interface.Strings;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Shell.Sessions;

namespace Rhodium.Bundles;

/// <summary>
/// Opens, closes, and lists apps: <c>.app</c> bundles, each running as a <see cref="LuaOwner"/> while it's open.
/// </summary>
/// <remarks>
/// <para>Opening an app reads its bundle, makes an owner with the app's <c>needs</c>, and runs its <c>main</c>
/// script, which sets the app up, such as registering commands. Closing it ends the owner, which undoes all of
/// that. An app is open at most once, by identifier.</para>
/// <para>Apps in the system's folder or the user's open by name, ignoring case. An app elsewhere
/// opens by its path, and says what it needs first, since nothing reviewed it.</para>
/// </remarks>
public sealed class AppManager
{
    private readonly string appsDirectory;
    private readonly string? userAppsDirectory;
    private readonly RuntimeCommands commands;
    private readonly ISystemInfo? system;
    private readonly string? libraryDirectory;
    private readonly string? stringsDirectory;
    private readonly Action<string>? runShell;
    private readonly ShellSessions? sessions;
    private readonly Func<Func<string?>>? startupStop;
    private readonly Action<LuaOwner, Bundle>? addToApp;
    private readonly List<RunningApp> running = [];

    /// <param name="appsDirectory">Where the system's apps are, such as <c>/mnt/system/apps</c>.</param>
    /// <param name="commands">Where apps register commands.</param>
    /// <param name="supervisor">Keeps each open app as a process, through which every call into its code goes.</param>
    /// <param name="system">What apps' <c>foundation</c> table reports, or <see langword="null"/>.</param>
    /// <param name="userAppsDirectory">
    /// Where the user's apps are, such as <c>/mnt/user/apps</c>, or <see langword="null"/> for none. They open by name
    /// like the system's, after them.
    /// </param>
    /// <param name="libraryDirectory">The system library, searched after an app's own <c>Contents/Lua</c>.</param>
    /// <param name="stringsDirectory">
    /// The string tables every app shares, for <c>foundation.cst</c>, or <see langword="null"/> for none.
    /// </param>
    /// <param name="runShell">Runs a line as if typed at the shell, for <c>foundation.shell</c>, or <see langword="null"/>.</param>
    /// <param name="sessions">Opens a shell of an app's own, for <c>foundation.openShell</c>, or <see langword="null"/>.</param>
    /// <param name="startupStop">
    /// Makes the stop for an app's <c>main</c> script when it opens, such as Ctrl+C or a time limit; called once per open.
    /// </param>
    /// <param name="addToApp">
    /// Adds to an app's <c>foundation</c> table before its <c>main</c> script runs, such as what the desktop offers, which
    /// nothing here knows about; <see langword="null"/> adds nothing.
    /// </param>
    public AppManager(
        string appsDirectory,
        RuntimeCommands commands,
        Supervisor supervisor,
        ISystemInfo? system = null,
        string? userAppsDirectory = null,
        string? libraryDirectory = null,
        string? stringsDirectory = null,
        Action<string>? runShell = null,
        ShellSessions? sessions = null,
        Func<Func<string?>>? startupStop = null,
        Action<LuaOwner, Bundle>? addToApp = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(appsDirectory);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(supervisor);

        this.appsDirectory = appsDirectory.TrimEnd('/');
        this.userAppsDirectory = userAppsDirectory?.TrimEnd('/');
        this.commands = commands;
        this.system = system;
        this.libraryDirectory = libraryDirectory;
        this.stringsDirectory = stringsDirectory;
        this.runShell = runShell;
        this.sessions = sessions;
        this.startupStop = startupStop;
        this.addToApp = addToApp;
        Supervisor = supervisor;
        Watch(supervisor);
    }

    /// <summary>An app that's open: its bundle, the owner running it, and its process.</summary>
    public sealed record RunningApp(Bundle Bundle, LuaOwner Owner, AppProcess Process);

    /// <summary>An entry in an apps folder: a bundle that read, or the reason it didn't.</summary>
    /// <param name="Path">The bundle folder's full path.</param>
    /// <param name="IsUser">Whether it's one of the user's apps rather than the system's.</param>
    public sealed record Listing(string Folder, Bundle? Bundle, string? Problem, string Path, bool IsUser);

    /// <summary>Keeps the open apps as processes, and says when one ends.</summary>
    public Supervisor Supervisor { get; }

    /// <summary>The apps that are open, in the order they opened.</summary>
    public IReadOnlyList<RunningApp> Running => running;

    /// <summary>
    /// Every <c>.app</c> in the system's apps folder, then the user's, each sorted by folder name, with any that
    /// can't be read.
    /// </summary>
    public IReadOnlyList<Listing> Available()
    {
        List<Listing> listings = List(appsDirectory, isUser: false);
        if (userAppsDirectory is not null)
            listings.AddRange(List(userAppsDirectory, isUser: true));
        return listings;
    }

    /// <summary>The path of every folder <see cref="Available"/> would look in, without reading any, to tell cheaply whether that's changed.</summary>
    public IReadOnlyList<string> Folders()
    {
        List<string> folders = [];
        foreach (var directory in (string?[])[appsDirectory, userAppsDirectory])
        {
            if (directory is not null && Directory.Exists(directory))
                folders.AddRange(Directory.GetDirectories(directory).Where(folder => folder.EndsWith(Bundle.Extension, StringComparison.OrdinalIgnoreCase)));
        }

        return folders;
    }

    private static List<Listing> List(string directory, bool isUser)
    {
        List<Listing> listings = [];
        if (!Directory.Exists(directory))
            return listings;

        foreach (var folder in Directory.GetDirectories(directory))
        {
            var name = System.IO.Path.GetFileName(folder);
            if (!name.EndsWith(Bundle.Extension, StringComparison.OrdinalIgnoreCase))
                continue;

            var path = $"{directory}/{name}";
            try
            {
                listings.Add(new Listing(name, Bundle.Read(path), null, path, isUser));
            }
            catch (BundleException exception)
            {
                listings.Add(new Listing(name, null, exception.Message, path, isUser));
            }
        }

        listings.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Folder, right.Folder));
        return listings;
    }

    /// <summary>
    /// Opens the app <paramref name="target"/> names: an app in the apps folder, by name, or a bundle path.
    /// </summary>
    /// <param name="currentDirectory">Where a relative path starts, and where the app's code runs from.</param>
    /// <param name="output">Where the app's messages, and any problem, go.</param>
    /// <param name="explainNeeds">
    /// Whether an app from outside both apps folders says what it needs first, a note for developers opening a bundle
    /// by path from the shell. Scopes are enforced either way.
    /// </param>
    /// <param name="policy">
    /// <see cref="RestartPolicy.Always"/> for an app the system keeps running, which the supervisor starts again
    /// whenever it ends.
    /// </param>
    /// <returns><see langword="true"/> if it opened.</returns>
    public bool OpenApp(
        string target, string currentDirectory, IShellOutput output, bool explainNeeds = true, RestartPolicy policy = RestartPolicy.Never)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);
        ArgumentNullException.ThrowIfNull(currentDirectory);
        ArgumentNullException.ThrowIfNull(output);

        if (Find(target, currentDirectory) is not { } path)
        {
            output.WriteWarning($"open: there's no app called {target}.");
            return false;
        }

        Bundle bundle;
        try
        {
            bundle = Bundle.Read(path);
        }
        catch (BundleException exception)
        {
            output.WriteWarning($"open: {exception.Message}");
            return false;
        }

        // An app only counts as open once main finishes, so main opening its own app, such as through
        // foundation.shell, finds it still starting rather than starting it again, and again.
        if (Supervisor.FindApp(bundle.Identifier) is { } already)
        {
            output.WriteLine(already.State == ProcessState.Starting ? $"{bundle.Name} is still opening." : $"{bundle.Name} is already open.");
            return false;
        }

        if (explainNeeds && !ShellPaths.IsWithin(bundle.Path, appsDirectory)
            && (userAppsDirectory is null || !ShellPaths.IsWithin(bundle.Path, userAppsDirectory)))
            output.WriteLine($"{bundle.Name} needs {DescribeNeeds(bundle.Needs)}.");

        var process = Supervisor.Start(bundle, policy, starting =>
        {
            var library = libraryDirectory is null
                ? $"{bundle.Path}/Contents/Lua"
                : $"{bundle.Path}/Contents/Lua;{libraryDirectory}";
            LuaOwner owner = new(
                bundle.Name,
                $"{bundle.Name} closes",
                mayReplaceScripts: false,
                output,
                currentDirectory,
                system,
                bundle.Needs,
                library,
                commands,
                runShell,
                sessions);

            // Every run of the app's code, from now on, goes through its process, and a run that fails once the app is
            // running counts toward a crash. A failing startup is the startup's to report.
            owner.Gate = run =>
            {
                var finished = false;
                owner.WasRefused = false;
                if (!starting.Run(() => finished = run()))
                    return false;
                if (!finished && !owner.WasRefused && starting.State == ProcessState.Running)
                    Supervisor.ReportFault(starting);
                return finished;
            };
            starting.Attach(owner);
            AppLibrary.Open(owner.Interpreter.State, bundle, system?.Root);
            CstLibrary.Open(owner.Interpreter.State, new StringTables($"{bundle.Path}/Contents/Resources", stringsDirectory));
            addToApp?.Invoke(owner, bundle);

            // A main script that failed partway is undone when the process ends, so nothing half-open is left.
            return owner.Run(lua => lua.DoFile(bundle.Main), startupStop?.Invoke())
                ? null
                : $"{bundle.Name} didn't open.";
        });

        if (process.Ending is { } ending)
        {
            // A kept app's failures are reported by whoever keeps it, the same way each time it's tried.
            if (policy == RestartPolicy.Never)
                output.WriteWarning($"open: {ending.Reason}");
            return false;
        }

        return true;
    }

    /// <summary>Closes an open app, named by its name, folder name, or identifier, ignoring case.</summary>
    /// <param name="how">How the app's process ends: closed, unless the app quit, or something killed it.</param>
    /// <returns><see langword="true"/> if it closed.</returns>
    public bool CloseApp(string target, IShellOutput output, EndingKind how = EndingKind.Closed)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);
        ArgumentNullException.ThrowIfNull(output);

        var app = FindOpen(target);
        if (app is null)
        {
            output.WriteWarning($"close: {target} isn't open.");
            return false;
        }

        if (app.Owner.IsRunning)
        {
            output.WriteWarning($"close: {app.Bundle.Name} can't close while its own code is running.");
            return false;
        }

        Supervisor.End(app.Process, how, how switch
        {
            EndingKind.Quit => $"{app.Bundle.Name} quit.",
            EndingKind.Killed => $"{app.Bundle.Name} was killed.",
            _ => $"{app.Bundle.Name} was closed.",
        });
        return true;
    }

    // An app joins the list when its process starts, the supervisor's restarts included, and leaves it when its
    // process ends, however it ends.
    private void Watch(Supervisor watched)
    {
        watched.Started += started =>
        {
            if (started.Owned is LuaOwner owner)
                running.Add(new RunningApp(started.Bundle, owner, started));
        };
        watched.Ended += ended => running.RemoveAll(app => app.Process == ended);
    }

    /// <summary>Whether an app with this identifier is open.</summary>
    public bool IsOpen(string identifier) => FindOpen(identifier) is not null;

    /// <summary>The scopes an app needs, as words, such as <c>files and shell</c>, or <c>nothing extra</c>.</summary>
    public static string DescribeNeeds(ScriptScopes needs)
    {
        var names = ScriptScopeNames.Describe(needs);
        if (names == "none")
            return "nothing extra";

        var parts = names.Split(", ");
        return parts.Length == 1 ? parts[0] : $"{string.Join(", ", parts[..^1])} and {parts[^1]}";
    }

    /// <summary>The bundle path a target names, or <see langword="null"/>.</summary>
    private string? Find(string target, string currentDirectory)
    {
        var extension = Bundle.Extension;

        // A path, such as ./Notes.app or /mnt/Notes.app.
        if (target.Contains('/') || target.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        {
            string path;
            try
            {
                path = FileRoot.Host(system?.Root, ShellPaths.Resolve(currentDirectory, target));
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }

            if (Directory.Exists(path))
                return path;
            if (target.Contains('/'))
                return null;
        }

        // A name in the apps folder, by folder name, then by the name in its Info.xml.
        var bare = target.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? target[..^extension.Length] : target;
        foreach (var listing in Available())
        {
            if (listing.Folder.Equals(bare + extension, StringComparison.OrdinalIgnoreCase))
                return listing.Path;
        }

        foreach (var listing in Available())
        {
            if (listing.Bundle is { } bundle && bundle.Name.Equals(bare, StringComparison.OrdinalIgnoreCase))
                return bundle.Path;
        }

        return null;
    }

    /// <summary>The same, for what <see cref="OpenApp"/> would open, so its bundle's path will do too.</summary>
    /// <param name="currentDirectory">Where a relative path starts.</param>
    public RunningApp? FindOpen(string target, string currentDirectory)
    {
        ArgumentNullException.ThrowIfNull(currentDirectory);
        if (FindOpen(target) is { } named)
            return named;
        if (Find(target, currentDirectory) is not { } path)
            return null;

        try
        {
            // A copy of an app is still that app, and it's only open once.
            return FindOpen(Bundle.Read(path).Identifier);
        }
        catch (BundleException)
        {
            return null;
        }
    }

    /// <summary>The open app a name, folder name, or identifier belongs to, ignoring case.</summary>
    public RunningApp? FindOpen(string target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var extension = Bundle.Extension;
        foreach (var app in running)
        {
            var folder = Path.GetFileName(app.Bundle.Path);
            if (app.Bundle.Identifier.Equals(target, StringComparison.OrdinalIgnoreCase)
                || app.Bundle.Name.Equals(target, StringComparison.OrdinalIgnoreCase)
                || folder.Equals(target, StringComparison.OrdinalIgnoreCase)
                || folder.Equals(target + extension, StringComparison.OrdinalIgnoreCase))
                return app;
        }

        return null;
    }
}
