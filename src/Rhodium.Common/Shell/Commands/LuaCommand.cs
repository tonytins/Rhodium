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
/// <param name="readLine">Shows a prompt and reads a line.</param>
/// <param name="interrupted">What stops running code; see <see cref="LuaRunner.Run"/>.</param>
/// <param name="runShell">Runs a line as if typed at the shell, for the prompt's <c>!</c>.</param>
internal sealed class LuaCommand(
    ISystemInfo system,
    RuntimeCommands commands,
    string library,
    Func<string, string?> readLine,
    Func<string?> interrupted,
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
                interrupted,
                libraryDirectory: library);
            return;
        }

        // The prompt reads the keyboard itself, which a shell in an app doesn't have.
        if (!context.HasConsole)
        {
            context.Output.WriteLine("lua: the interactive prompt needs the text console.");
            return;
        }

        LuaRepl.Run(
            context.Output,
            readLine,
            context.CurrentDirectory,
            system,
            interrupted,
            library,
            commands,
            runShell,
            () => context.CurrentDirectory);
    }
}
