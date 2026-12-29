using Cosmos.Executable.Lua;
using Rhodium.Interface.Documents;
using Rhodium.Shell;
using Rhodium.Shell.Sessions;

namespace Rhodium.Scripting;

/// <summary>
/// <c>foundation.command</c> and <c>foundation.shell</c> for code with a lasting owner: register a command the shell can
/// run, and run a line as if typed at the shell.
/// </summary>
/// <remarks>
/// <code>
/// local greet = foundation.command {
///   name = "greet",
///   summary = "Greet someone.",   -- optional
///   usage = "greet &lt;name&gt;",       -- optional
///   run = function(...) print("Hello, " .. (... or "world") .. ".") end,
/// }
/// greet:remove()                  -- optional: undo it before the owner ends
/// </code>
/// <para>The command lasts until its owner ends or it's removed. It needs the <c>shell</c> scope. A name it can't
/// take raises a Lua error with the reason; see <see cref="RuntimeCommands"/>.</para>
/// </remarks>
public static class ShellLibrary
{
    /// <summary>
    /// Puts <c>foundation.command</c>, and <c>foundation.shell</c> when there's a shell to run, in
    /// <paramref name="state"/>, registering commands into <paramref name="commands"/> for <paramref name="owner"/>.
    /// </summary>
    /// <param name="runShell">
    /// Runs a line as if typed at the shell, for <c>foundation.shell</c>, or <see langword="null"/> to leave it out.
    /// </param>
    /// <param name="sessions">
    /// Opens a shell of the code's own, for <c>foundation.openShell</c>, or <see langword="null"/> to leave it out.
    /// </param>
    public static void Open(
        ILuaState state,
        LuaOwner owner,
        RuntimeCommands commands,
        ScriptScopes scopes,
        Action<string>? runShell = null,
        ShellSessions? sessions = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(commands);

        FoundationLibrary.PushTable(state);

        if ((scopes & ScriptScopes.Shell) != 0)
            state.PushCSharpFunction(lua => Command(lua, owner, commands));
        else
            state.PushCSharpFunction(lua => Fail(lua, FoundationLibrary.UndeclaredMessage("command", ScriptScopes.Shell)));

        state.SetField(-2, "command");

        if (runShell is not null)
        {
            if ((scopes & ScriptScopes.Shell) != 0)
                state.PushCSharpFunction(lua => Shell(lua, runShell));
            else
                state.PushCSharpFunction(lua => Fail(lua, FoundationLibrary.UndeclaredMessage("shell", ScriptScopes.Shell)));

            state.SetField(-2, "shell");
        }

        if (sessions is not null)
        {
            if ((scopes & ScriptScopes.Shell) != 0)
                state.PushCSharpFunction(lua => OpenShell(lua, owner, sessions));
            else
                state.PushCSharpFunction(lua => Fail(lua, FoundationLibrary.UndeclaredMessage("openShell", ScriptScopes.Shell)));

            state.SetField(-2, "openShell");
        }

        state.Pop(1);
    }

    /// <summary>How long an app's code may take over what a command printed. The whole desktop waits for it.</summary>
    private static readonly TimeSpan HandlerLimit = TimeSpan.FromSeconds(5);

    /// <summary>
    /// <c>foundation.openShell(options)</c>: a shell of the code's own, which runs a line beside the desktop; see
    /// <see cref="ShellSession"/>.
    /// </summary>
    /// <remarks>
    /// <code>
    /// local shell = foundation.openShell {
    ///   folder = "/mnt/user",                                          -- everything here is optional
    ///   onOutput = function(parts) for _, part in ipairs(parts) do io.write(part.text) end end,  -- each may have a role
    ///   onClear = function() end,
    ///   onDone = function(stopped) end,
    /// }
    /// shell:run("ls")             -- true, or nil and why not
    /// shell:stop()
    /// shell:running()             -- the line, or nil
    /// shell:folder()
    /// shell:older(typed)          -- the line before, or nil at the oldest
    /// shell:newer()               -- the line after, or nil
    /// shell:complete(typed)       -- the line with its last word finished, and the names it could be
    /// shell:close()
    /// </code>
    /// </remarks>
    private static int OpenShell(ILuaState lua, LuaOwner owner, ShellSessions sessions)
    {
        if (!lua.IsNoneOrNil(1) && lua.Type(1) != LuaType.LUA_TTABLE)
            return Fail(lua, "foundation.openShell's options are a table, such as { onOutput = function(parts) ... end }");

        var directory = owner.Interpreter.WorkingDirectory ?? "/";
        var folder = directory;
        List<int> references = [];
        int? onOutput = null, onClear = null, onDone = null;
        if (lua.Type(1) == LuaType.LUA_TTABLE)
        {
            if (ReadString(lua, "folder") is { } given)
                folder = ShellPaths.Resolve(directory, given);
            onOutput = ReadFunction(lua, "onOutput", references);
            onClear = ReadFunction(lua, "onClear", references);
            onDone = ReadFunction(lua, "onDone", references);
        }

        LuaOwner.Undo? undo = null;
        ShellSession session = new(sessions, folder)
        {
            Printed = parts => Tell(onOutput, state =>
            {
                PushParts(state, parts);
                return 1;
            }),
            Cleared = () => Tell(onClear, _ => 0),
            Finished = stopped => Tell(onDone, state =>
            {
                state.PushBoolean(stopped);
                return 1;
            }),
        };
        undo = owner.AddUndo(() =>
        {
            session.Close();
            foreach (var reference in references)
                owner.Interpreter.State.L_Unref(LuaDef.LUA_REGISTRYINDEX, reference);
        });

        lua.NewTable();
        Add("run", state => session.Run(TextArgument(state, "run")) is { } problem ? Refuse(state, problem) : PushTrue(state));
        Add("stop", _ =>
        {
            session.Stop();
            return 0;
        });
        Add("running", state => PushOrNil(state, session.Running));
        Add("folder", state => PushOrNil(state, session.Directory));
        Add("older", state => PushOrNil(state, session.Older(TextArgument(state, "older"))));
        Add("newer", state => PushOrNil(state, session.Newer()));
        Add("complete", state =>
        {
            var (line, choices) = session.Complete(TextArgument(state, "complete"));
            PushOrNil(state, line);
            PushParts(state, choices);
            return 2;
        });
        Add("close", _ =>
        {
            undo.Run();
            return 0;
        });
        return 1;

        void Tell(int? function, Func<ILuaState, int> push)
        {
            if (function is { } reference && undo is { IsDone: false })
                owner.Call(reference, push, sessions.Output ?? owner.Output, directory, ScriptStop.After(HandlerLimit));
        }

        void Add(string name, CSharpFunctionDelegate function)
        {
            lua.PushCSharpFunction(state => state.Type(1) == LuaType.LUA_TTABLE
                ? function(state)
                : Fail(state, $"use shell:{name}(...), with a colon"));
            lua.SetField(-2, name);
        }
    }

    private static string TextArgument(ILuaState lua, string function)
    {
        if (lua.Type(2) != LuaType.LUA_TSTRING)
            Fail(lua, $"shell:{function} needs text");
        return LuaText.Decode(lua.ToString(2));
    }

    // Leaves the function in the registry, and its place in the list, to be let go of with the rest.
    private static int? ReadFunction(ILuaState lua, string name, List<int> references)
    {
        var type = lua.GetField(1, name);
        if (type == LuaType.LUA_TFUNCTION)
        {
            var reference = lua.L_Ref(LuaDef.LUA_REGISTRYINDEX);
            references.Add(reference);
            return reference;
        }

        lua.Pop(1);
        if (type != LuaType.LUA_TNIL)
            Fail(lua, $"foundation.openShell needs {name} to be a function");
        return null;
    }

    private static void PushParts(ILuaState lua, IReadOnlyList<OutputPart> parts)
    {
        lua.NewTable();
        for (var index = 0; index < parts.Count; index++)
        {
            lua.NewTable();
            PushOrNil(lua, parts[index].Text);
            lua.SetField(-2, "text");
            PushOrNil(lua, parts[index].Role is { } role ? ColorValue.NameOf(role) : null);
            lua.SetField(-2, "role");
            lua.RawSetI(-2, index + 1);
        }
    }

    private static int PushOrNil(ILuaState lua, string? text)
    {
        if (text is null)
            lua.PushNil();
        else
            lua.PushString(LuaText.Encode(text));
        return 1;
    }

    private static int PushTrue(ILuaState lua)
    {
        lua.PushBoolean(true);
        return 1;
    }

    private static int Refuse(ILuaState lua, string reason)
    {
        lua.PushNil();
        PushOrNil(lua, reason);
        return 2;
    }

    /// <summary>How deeply <c>foundation.shell</c> calls may nest, such as a command that runs itself.</summary>
    /// <remarks>
    /// Each level is a C# call into the shell and back into Lua, and a .NET stack overflow can't be caught, so it
    /// would stop the machine. Lua's own recursion is bounded by Lua and reported as an error.
    /// </remarks>
    public const int MaxShellDepth = 8;

    // Per thread: the kernel runs on one, and tests run on several at once.
    [ThreadStatic]
    private static int shellDepth;

    private static int Shell(ILuaState lua, Action<string> runShell)
    {
        if (lua.Type(1) != LuaType.LUA_TSTRING)
            return Fail(lua, "foundation.shell needs a command line, such as foundation.shell(\"help\")");

        if (shellDepth >= MaxShellDepth)
            return Fail(lua, $"foundation.shell is nested more than {MaxShellDepth} deep; a command may be running itself.");

        var line = LuaText.Decode(lua.ToString(1));
        shellDepth++;
        try
        {
            runShell(line);
        }
        finally
        {
            shellDepth--;
        }

        return 0;
    }

    private static int Command(ILuaState lua, LuaOwner owner, RuntimeCommands commands)
    {
        if (lua.Type(1) != LuaType.LUA_TTABLE)
            return Fail(lua, "foundation.command needs a table, such as foundation.command { name = ..., run = ... }");

        var name = ReadString(lua, "name");
        if (string.IsNullOrEmpty(name))
            return Fail(lua, "foundation.command needs a name");

        var summary = ReadString(lua, "summary");
        var usage = ReadString(lua, "usage");

        lua.GetField(1, "run");
        if (!lua.IsFunction(-1))
            return Fail(lua, $"foundation.command needs a run function for \"{name}\"");

        // Pops the function into the registry, where it stays until the command's undo releases it.
        var reference = lua.L_Ref(LuaDef.LUA_REGISTRYINDEX);
        var error = commands.Register(owner, name, summary, usage, reference, out var command);
        if (error is not null)
        {
            lua.L_Unref(LuaDef.LUA_REGISTRYINDEX, reference);
            return Fail(lua, error);
        }

        if (command!.ReplacesScript)
            owner.Interpreter.Output?.WriteLine($"{name} now replaces the {name} script until {owner.Lifetime}.");

        var undo = command.Undo!;
        lua.NewTable();
        lua.PushString(LuaText.Encode(command.Name));
        lua.SetField(-2, "name");
        lua.PushCSharpFunction(_ =>
        {
            undo.Run();
            return 0;
        });
        lua.SetField(-2, "remove");

        // A readable form, since the lua prompt prints the handle a registration returns.
        lua.NewTable();
        var text = LuaText.Encode($"command \"{command.Name}\"");
        lua.PushCSharpFunction(state =>
        {
            state.PushString(text);
            return 1;
        });
        lua.SetField(-2, "__tostring");
        lua.SetMetaTable(-2);
        return 1;
    }

    /// <summary>Reads a string field of the table at index 1, or <see langword="null"/> when it isn't a string.</summary>
    private static string? ReadString(ILuaState lua, string key)
    {
        lua.GetField(1, key);
        var value = lua.Type(-1) == LuaType.LUA_TSTRING ? LuaText.Decode(lua.ToString(-1)) : null;
        lua.Pop(1);
        return value;
    }

    private static int Fail(ILuaState lua, string message)
    {
        lua.PushString(LuaText.Encode(message));
        return lua.Error();
    }
}
