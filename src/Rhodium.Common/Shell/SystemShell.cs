using Rhodium.Bundles;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell.Commands;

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
    private readonly Func<string?> interrupted;
    private readonly RuntimeCommands runtimeCommands;
    private readonly ShellContext context;
    private readonly CommandShell shell;

    // Kept for as long as the system runs, so the commands it registered go on working.
    private LuaOwner? initOwner;

    /// <param name="paths">Where the system's files are.</param>
    /// <param name="system">What Lua is told about the system. It must have <see cref="ISystemInfo.Processes"/>.</param>
    /// <param name="output">Where commands write.</param>
    /// <param name="log">Where the system's own messages go: <c>init.lua</c>'s, and a command's that broke.</param>
    /// <param name="host">Stops the machine.</param>
    /// <param name="readLine">Shows a prompt and reads a line, or gives <see langword="null"/> when there are no more.</param>
    /// <param name="interrupted">Gives a reason when the person asks a running script to stop. It mustn't wait.</param>
    /// <exception cref="ArgumentException"><paramref name="system"/> has no processes.</exception>
    public SystemShell(
        SystemPaths paths,
        ISystemInfo system,
        IShellOutput output,
        IShellOutput log,
        IShellHost host,
        Func<string, string?> readLine,
        Func<string?> interrupted)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(readLine);
        ArgumentNullException.ThrowIfNull(interrupted);

        this.paths = paths;
        this.system = system;
        this.log = log;
        this.interrupted = interrupted;
        supervisor = system.Processes ?? throw new ArgumentException("The shell needs processes to run apps.", nameof(system));

        CommandRegistry commands = new();
        ScriptCommands scripts = new(paths.Commands, system, interrupted, paths.Library);
        runtimeCommands = new RuntimeCommands(commands.IsBuiltIn, scripts, interrupted);
        AppManager apps = new(
            paths.Apps,
            runtimeCommands,
            supervisor,
            system,
            paths.UserApps,
            paths.Library,
            paths.Strings,
            RunLine,
            (appOutput, directory) => new ShellContext(appOutput, host, commands)
            {
                CurrentDirectory = directory,
                HasConsole = false,
            },
            StartupStop);

        commands.Register(new HelpCommand());
        commands.Register(new ClearCommand());
        commands.Register(new CdCommand(paths.User));
        commands.Register(new LuaCommand(system, runtimeCommands, paths.Library, readLine, interrupted, RunLine));
        commands.Register(new AppsCommand(apps, paths));
        commands.Register(new OpenCommand(apps));
        commands.Register(new CloseCommand(apps));
        commands.Register(new HaltCommand());
        commands.Register(new RebootCommand());
        commands.Register(new ShutdownCommand());

        // Commands registered while the system runs come first, so the lua prompt can replace a script until it closes.
        commands.AddSource(runtimeCommands);
        commands.AddSource(scripts);

        context = new ShellContext(output, host, commands) { CurrentDirectory = paths.User };
        shell = new CommandShell(context);
    }

    /// <summary>How long <c>init.lua</c>, or an app's main script, may take to set itself up.</summary>
    public TimeSpan StartupLimit { get; init; } = TimeSpan.FromSeconds(10);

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
            paths.User,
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

    // For Lua that runs a command. It reports a failure itself, so nothing is caught here.
    private void RunLine(string line) => shell.Execute(line);

    // Nobody may be at the keyboard, so time ends a stuck script too.
    private Func<string?> StartupStop() => ScriptStop.Any(interrupted, ScriptStop.After(StartupLimit));
}
