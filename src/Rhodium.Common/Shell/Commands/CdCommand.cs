using Rhodium.Scripting;

namespace Rhodium.Shell.Commands;

/// <summary>Changes the folder that relative paths and scripts start from. It's built in because it changes the shell.</summary>
/// <param name="home">Where it goes when no folder is named.</param>
/// <param name="root">What stands for <c>/</c> when the system runs inside another, or <see langword="null"/>.</param>
internal sealed class CdCommand(string home, FileRoot? root) : IShellCommand
{
    public string Name => "cd";
    public string Summary => "Change the current folder.";
    public string Usage => "cd [folder]";
    public int MinArguments => 0;
    public int MaxArguments => 1;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        var folder = arguments.Count == 0 ? home : ShellPaths.Resolve(context.CurrentDirectory, arguments[0]);
        var host = FileRoot.Host(root, folder);
        if (File.Exists(host))
            context.Output.WriteWarning($"cd: {folder} is a file.");
        else if (!Directory.Exists(host))
            context.Output.WriteWarning($"cd: there's no folder at {folder}.");
        else
            context.CurrentDirectory = folder;
    }
}
