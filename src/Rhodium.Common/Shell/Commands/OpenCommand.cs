using Rhodium.Bundles;

namespace Rhodium.Shell.Commands;

/// <summary>Opens an app by its name, or a bundle anywhere by its path.</summary>
internal sealed class OpenCommand(AppManager apps) : IShellCommand
{
    public string Name => "open";
    public string Summary => "Open an app.";
    public string Usage => "open <app>";
    public int MinArguments => 1;
    public int MaxArguments => 1;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        if (arguments[0].Length == 0)
            context.Output.WriteLine($"Usage: {Usage}");
        else
            apps.OpenApp(arguments[0], context.CurrentDirectory, context.Output);
    }
}
