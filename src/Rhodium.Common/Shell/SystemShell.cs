using Rhodium.Bundles;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell.Commands;
using Rhodium.Shell.Sessions;

namespace Rhodium.Shell;

/// <summary>
/// The command shell as the system runs it: the built-in commands, the Lua ones, and the apps, put together.
/// </summary>
/// <remarks>
/// The kernel hands it a keyboard, a screen, and a way to stop the machine, and decides nothing about commands. Built-in
/// commands don't need the disk, so the shell still works when the system's files are missing.
/// </remarks>
public sealed class SystemShell
{
    /// <summary>What a script that runs at startup is called, as <c>help</c> shows it beside its commands.</summary>
    private const string InitOwnerName = "init.lua";

    private readonly SystemPaths paths;
    private readonly ISystemInfo system;
    private readonly Supervisor supervisor;
    private readonly IShellOutput log;
    private readonly IShellConsole console;
    private readonly RuntimeCommands runtimeCommands;
    private readonly CommandRegistry commands = new();
    private readonly ShellContext context;
    private readonly CommandShell shell;

    // The user's folder as commands and scripts name it, which isn't paths.User when the system runs inside another.
    private readonly string home;

    // Kept for as long as the system runs, so the commands it registered go on working.
    private LuaOwner? initOwner;

    /// <param name="paths">Where the system's files are.</param>
    /// <param name="system">What Lua is told about the system. It must have <see cref="ISystemInfo.Processes"/>.</param>
    /// <param name="console">Where commands write, and where the person types.</param>
    /// <param name="log">Where the system's own messages go: <c>init.lua</c>'s, and a command's that broke.</param>
    /// <param name="host">Stops the machine.</param>
    /// <param name="addToApp">Adds to each app's <c>foundation</c> table; see <see cref="AppManager"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="system"/> has no processes.</exception>
    public SystemShell(
        SystemPaths paths,
        ISystemInfo system,
        IShellConsole console,
        IShellOutput log,
        IShellHost host,
        Action<LuaOwner, Bundle>? addToApp = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(console);
        ArgumentNullException.ThrowIfNull(log);

        this.paths = paths;
        this.system = system;
        this.log = log;
        this.console = console;
        supervisor = system.Processes ?? throw new ArgumentException("The shell needs processes to run apps.", nameof(system));
        home = FileRoot.Script(system.Root, paths.User);

        ScriptCommands scripts = new(paths.Commands, system, console.Interruption, paths.Library);
        runtimeCommands = new RuntimeCommands(commands.IsBuiltIn, scripts, console.Interruption);
        Sessions = new ShellSessions(host, commands, console.Interruption, system.Root);
        Apps = new AppManager(
            paths.Apps,
            runtimeCommands,
            supervisor,
            system,
            paths.UserApps,
            paths.Library,
            paths.Strings,
            RunLine,
            Sessions,
            StartupStop,
            addToApp);

        commands.Register(new HelpCommand(console));
        commands.Register(new ClearCommand());
        commands.Register(new CdCommand(home, system.Root));
        commands.Register(new LuaCommand(system, runtimeCommands, paths.Library, console, RunLine));
        commands.Register(new AppsCommand(Apps, paths));
        commands.Register(new OpenCommand(Apps));
        commands.Register(new CloseCommand(Apps));
        commands.Register(new HaltCommand());
        commands.Register(new RebootCommand());
        commands.Register(new ShutdownCommand());

        // Commands registered while the system runs come first, so the lua prompt can replace a script until it closes.
        commands.AddSource(runtimeCommands);
        commands.AddSource(scripts);

        context = new ShellContext(console, host, commands) { CurrentDirectory = home };
        shell = new CommandShell(context);
    }

    /// <summary>How long <c>init.lua</c>, or an app's main script, may take to set itself up.</summary>
    public TimeSpan StartupLimit { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The apps, and which are open.</summary>
    public AppManager Apps { get; }

    /// <summary>The shells apps have open. Whatever shows the apps gives them their turns.</summary>
    public ShellSessions Sessions { get; }

    /// <summary>Adds a built-in command the shell itself knows nothing about, such as one that opens the desktop.</summary>
    /// <exception cref="ArgumentException">There's already a command with its name.</exception>
    public void Register(IShellCommand command) => commands.Register(command);

    /// <summary>What to show before reading a line.</summary>
    public string Prompt => $"{context.CurrentDirectory}> ";

    /// <summary>
    /// Runs a line typed at the prompt. Whatever goes wrong is reported, and nothing is thrown, since nothing is
    /// underneath to catch it.
    /// </summary>
    public void Execute(string line)
    {
        try
        {
            shell.Execute(line);

            // Between commands is when the shell can end apps that crashed, and start the ones that are kept.
            supervisor.Tick();
        }
        catch (Exception exception)
        {
            log.WriteLine($"Command failed ({exception.GetType().Name}): {exception.Message}");
        }
    }

    /// <summary>
    /// Runs <c>init.lua</c>, with the scopes it declares. What it sets up lasts until shutdown, or is undone when it
    /// fails.
    /// </summary>
    /// <returns>Why it didn't run to the end, or <see langword="null"/> when it did.</returns>
    public string? RunInitScript()
    {
        if (!File.Exists(paths.InitScript))
            return $"{paths.InitScript} is missing.";

        var header = ScriptHeader.Read(paths.InitScript);
        if (header.Error is { } error)
            return $"{paths.InitScript} can't run. Its -- Needs: line: {error}";

        LuaOwner owner = new(
            InitOwnerName,
            "shutdown",
            mayReplaceScripts: false,
            log,
            home,
            system,
            header.Needs,
            paths.Library,
            runtimeCommands,
            RunLine);
        if (!owner.Run(lua => lua.DoFile(paths.InitScript), StartupStop()))
        {
            owner.Dispose();
            return $"{paths.InitScript} didn't finish.";
        }

        initOwner?.Dispose();
        initOwner = owner;
        return null;
    }

    // For Lua that runs a command, in the shell it was run from. It reports a failure itself, so nothing is caught here.
    private void RunLine(string line)
    {
        if (Sessions.Here is { } here)
            new CommandShell(here).Execute(line);
        else
            shell.Execute(line);
    }

    // Nobody may be at the keyboard, so time ends a stuck script too.
    private Func<string?> StartupStop() => ScriptStop.Any(console.Interruption, ScriptStop.After(StartupLimit));
}
