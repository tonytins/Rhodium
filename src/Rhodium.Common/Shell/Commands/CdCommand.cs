namespace Rhodium.Shell.Commands;

/// <summary>Changes the folder that relative paths and scripts start from. It's built in because it changes the shell.</summary>
/// <param name="home">Where it goes when no folder is named.</param>
internal sealed class CdCommand(string home) : IShellCommand
{
    public string Name => "cd";
    public string Summary => "Change the current folder.";
    public string Usage => "cd [folder]";
    public int MinArguments => 0;
    public int MaxArguments => 1;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        var folder = arguments.Count == 0 ? home : ShellPaths.Resolve(context.CurrentDirectory, arguments[0]);
        if (File.Exists(folder))
            context.Output.WriteLine($"cd: {folder} is a file.");
        else if (!Directory.Exists(folder))
            context.Output.WriteLine($"cd: there's no folder at {folder}.");
        else
            context.CurrentDirectory = folder;
    }
}
