namespace Rhodium.Shell.Commands;

/// <summary>Turns the machine off.</summary>
internal sealed class ShutdownCommand : IShellCommand
{
    public string Name => "shutdown";
    public string Summary => "Turn the machine off.";
    public string Usage => "shutdown";
    public int MinArguments => 0;
    public int MaxArguments => 0;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments) => context.Host.Shutdown();
}
