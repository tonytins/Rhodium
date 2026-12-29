namespace Rhodium.Shell.Commands;

/// <summary>Stops the system and leaves the machine on.</summary>
internal sealed class HaltCommand : IShellCommand
{
    public string Name => "halt";
    public string Summary => "Stop the system, leaving the machine on.";
    public string Usage => "halt";
    public int MinArguments => 0;
    public int MaxArguments => 0;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments) => context.Host.Halt();
}
