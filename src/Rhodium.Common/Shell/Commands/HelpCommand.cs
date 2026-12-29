using Rhodium.Scripting;

namespace Rhodium.Shell.Commands;

/// <summary>Lists the commands, or says how to use one.</summary>
internal sealed class HelpCommand : IShellCommand
{
    public string Name => "help";
    public string Summary => "List the commands, or show how to use one.";
    public string Usage => "help [command]";
    public int MinArguments => 0;
    public int MaxArguments => 1;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count == 0)
            List(context);
        else if (context.Commands.TryGet(arguments[0], out var command))
            Describe(command, context.Output);
        else
            context.Output.WriteLine($"\"{arguments[0]}\" isn't a command.");
    }

    private static void List(ShellContext context)
    {
        var commands = context.Commands.Commands;
        var width = 0;
        foreach (var command in commands)
            width = Math.Max(width, command.Name.Length);

        foreach (var command in commands)
            context.Output.WriteLine($"{command.Name.PadRight(width)}  {command.Summary}");
    }

    private static void Describe(IShellCommand command, IShellOutput output)
    {
        output.WriteLine(command.Summary);
        output.WriteLine($"Usage: {command.Usage}");
        if (command is IRuntimeCommand runtime)
            output.WriteLine($"From: {runtime.From}");
        if (command is IScriptCommand script)
            output.WriteLine($"Needs: {script.HeaderError ?? ScriptScopeNames.Describe(script.Needs)}");
    }
}
