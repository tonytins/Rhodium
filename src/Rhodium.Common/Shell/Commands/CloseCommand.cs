using Rhodium.Bundles;

namespace Rhodium.Shell.Commands;

/// <summary>Closes an open app, undoing everything it set up.</summary>
internal sealed class CloseCommand(AppManager apps) : IShellCommand
{
    public string Name => "close";
    public string Summary => "Close an open app.";
    public string Usage => "close <app>";
    public int MinArguments => 1;
    public int MaxArguments => 1;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        if (arguments[0].Length == 0)
            context.Output.WriteLine($"Usage: {Usage}");
        else
            apps.CloseApp(arguments[0], context.Output);
    }
}
