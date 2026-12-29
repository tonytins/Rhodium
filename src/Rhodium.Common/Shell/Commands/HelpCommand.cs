using Rhodium.Interface.Documents;
using Rhodium.Scripting;

namespace Rhodium.Shell.Commands;

/// <summary>Lists the commands, or says how to use one.</summary>
/// <remarks>The console doesn't scroll back, so there a long list waits at each full screen.</remarks>
internal sealed class HelpCommand(IShellConsole console) : IShellCommand
{
    /// <summary>What a full screen of commands ends with.</summary>
    internal const string MorePrompt = "Enter for more, or q to stop: ";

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
            context.Output.WriteWarning($"\"{arguments[0]}\" isn't a command.");
    }

    private void List(ShellContext context)
    {
        var commands = context.Commands.Commands;
        var width = 0;
        foreach (var command in commands)
            width = Math.Max(width, command.Name.Length);

        var size = console.Size;
        var used = 0;
        foreach (var command in commands)
        {
            var line = $"{command.Name.PadRight(width)}  {command.Summary}";

            // An app's shell isn't on the console, and shows its text its own way. The last row is for the prompt.
            var rows = 1 + (line.Length / Math.Max(1, size.Columns));
            if (context.HasConsole && used > 0 && used + rows > size.Rows - 1)
            {
                if (console.ReadLine(MorePrompt) is not { } answer || answer.Trim() is "q" or "Q")
                    return;
                used = 0;
            }

            context.Output.WriteParts(new OutputPart(line[..(width + 2)]), new OutputPart(command.Summary, ColorRole.SecondaryText));
            used += rows;
        }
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
