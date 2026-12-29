using Rhodium.Scripting;

namespace Rhodium.Shell.Sessions;

/// <summary>The shells apps have open, and what's running in them. Each command gets a short turn between frames.</summary>
public sealed class ShellSessions
{
    /// <summary>The most commands that run at once, so an app that starts them in a loop can't fill the memory.</summary>
    public const int MostRunning = 8;

    private readonly IShellHost host;
    private readonly Func<string?> consoleInterruption;
    private readonly List<(ShellSession Session, ShellRun Run, ShellContext Context)> running = [];

    /// <param name="host">Stops the machine.</param>
    /// <param name="consoleInterruption">What stops an app's own code when a command runs it; see <see cref="IShellConsole.Interruption"/>.</param>
    /// <param name="root">What <c>/</c> is on this computer, or <see langword="null"/> when they're the same.</param>
    public ShellSessions(IShellHost host, CommandRegistry commands, Func<string?> consoleInterruption, FileRoot? root = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(consoleInterruption);
        this.host = host;
        this.consoleInterruption = consoleInterruption;
        Commands = commands;
        Root = root;
    }

    /// <summary>
    /// Where an app writes when a session calls its code, and where what a command left behind writes once it's over, such as an
    /// app it opened. Left out, that's the app's own output, and nowhere.
    /// </summary>
    public IShellOutput? Output { get; set; }

    /// <summary>Whether anything is running.</summary>
    public bool IsBusy => running.Count > 0;

    /// <summary>The shell that the code asking was run from, or <see langword="null"/> when that isn't one of these.</summary>
    internal ShellContext? Here => running.Find(entry => entry.Run.IsHere).Context;

    internal CommandRegistry Commands { get; }

    internal FileRoot? Root { get; }

    internal bool IsFull => running.Count >= MostRunning;

    /// <summary>Gives each command its turn, and passes on what it did.</summary>
    /// <returns>Whether any of them could use another turn now, rather than waiting for something.</returns>
    public bool Tick()
    {
        if (running.Count == 0)
            return false;

        // What a session reports can start another command, which gets its first turn next time.
        foreach (var (session, run, context) in running.ToArray())
        {
            run.Resume();
            if (run.IsFinished)
                running.RemoveAll(entry => entry.Run == run);
            session.Report(run, context.CurrentDirectory);
        }

        return running.Exists(entry => !entry.Run.IsWaiting);
    }

    internal ShellRun Start(ShellSession session, string line, string directory)
    {
        ShellContext? context = null;
        ShellRun run = new(line, consoleInterruption, () => Output, () => new CommandShell(context!).Execute(line));
        context = new ShellContext(run, host, Commands)
        {
            CurrentDirectory = directory,
            HasConsole = false,
            Interruption = run.Interruption,
        };
        running.Add((session, run, context));
        return run;
    }
}
