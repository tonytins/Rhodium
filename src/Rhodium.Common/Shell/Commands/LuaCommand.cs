using Rhodium.Scripting;

namespace Rhodium.Shell.Commands;

/// <summary>Runs one line of Lua, or opens a Lua prompt when there's none.</summary>
/// <remarks>
/// The code is the rest of the line as it was typed (<see cref="ITextCommand"/>), so its quotes reach Lua. It has every
/// scope of the <c>foundation</c> table, since a person typed it.
/// </remarks>
/// <param name="system">What the <c>foundation</c> table reports.</param>
/// <param name="commands">Where the prompt registers commands.</param>
/// <param name="library">Where <c>require</c> finds the system's modules.</param>
/// <param name="console">Where the prompt reads lines, and what stops running code.</param>
/// <param name="runShell">Runs a line as if typed at the shell, for the prompt's <c>!</c>.</param>
internal sealed class LuaCommand(
    ISystemInfo system,
    RuntimeCommands commands,
    string library,
    IShellConsole console,
    Action<string> runShell) : ITextCommand
{
    // The equals sign has Lua name the code "lua" in its errors, rather than quote it.
    private const string ChunkName = "=lua";

    public string Name => "lua";
    public string Summary => "Run a line of Lua, or open a Lua prompt.";
    public string Usage => "lua [code]";
    public int MinArguments => 0;
    public int MaxArguments => 1;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count > 0)
        {
            LuaRunner.Run(
                context.Output,
                context.CurrentDirectory,
                lua => lua.DoString(arguments[0], ChunkName),
                system,
                context.Interruption ?? console.Interruption,
                libraryDirectory: library,
                input: context.HasConsole ? null : TextReader.Null);
            return;
        }

        // The prompt reads the keyboard itself, which a shell in an app doesn't have.
        if (!context.HasConsole)
        {
            context.Output.WriteWarning("lua: the interactive prompt needs the text console.");
            return;
        }

        LuaRepl.Run(
            context.Output,
            console.ReadLine,
            context.CurrentDirectory,
            system,
            console.Interruption,
            library,
            commands,
            runShell,
            () => context.CurrentDirectory);
    }
}
