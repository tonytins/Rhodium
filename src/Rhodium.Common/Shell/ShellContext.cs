namespace Rhodium.Shell;

/// <summary>
/// What a running command can reach: its output, the kernel, and the other commands.
/// </summary>
public sealed class ShellContext(IShellOutput output, IShellHost host, CommandRegistry commands)
{
    public IShellOutput Output { get; } = output ?? throw new ArgumentNullException(nameof(output));

    public IShellHost Host { get; } = host ?? throw new ArgumentNullException(nameof(host));

    public CommandRegistry Commands { get; } = commands ?? throw new ArgumentNullException(nameof(commands));

    /// <summary>
    /// Whether the shell runs on the text console. One an app opened doesn't, so a command that reads the console
    /// directly, such as the <c>lua</c> prompt, refuses there.
    /// </summary>
    public bool HasConsole { get; init; } = true;

    /// <summary>
    /// What stops a command, for a shell that has a way of its own, or <see langword="null"/> for the console's. It gives a
    /// reason to stop, or <see langword="null"/> to go on.
    /// </summary>
    public Func<string?>? Interruption { get; init; }

    /// <summary>
    /// The folder relative paths start from, such as <c>/mnt</c>, which <c>cd</c> changes. Scripts run from it.
    /// </summary>
    /// <exception cref="ArgumentException">The value isn't a full path.</exception>
    public string CurrentDirectory
    {
        get;
        set => field = ShellPaths.IsFull(value)
            ? value
            : throw new ArgumentException($"\"{value}\" isn't a full path.", nameof(value));
    } = "/";
}
