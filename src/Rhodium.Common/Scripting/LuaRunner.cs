using Cosmos.Executable.Lua;
using Rhodium.Shell;

namespace Rhodium.Scripting;

/// <summary>
/// Runs Lua for a shell command: a fresh interpreter, output through the shell, and errors reported instead of
/// thrown.
/// </summary>
public static class LuaRunner
{
    /// <summary>How many Lua instructions run between stop checks.</summary>
    /// <remarks>Often enough to stop within moments, rarely enough not to slow scripts down.</remarks>
    internal const int StopCheckInterval = 1000;

    /// <summary>The error a script gets if it tries to replace or remove the stop hook.</summary>
    public const string SetHookReserved = "debug.sethook is reserved by Rhodium";

    // The global that hands the stop check to the hook chunk; the chunk clears it before the script runs.
    private const string StopHandoff = "__foundation_stop";

    // Installs the stop hook with the standard debug.sethook, then takes that function away from the script.
    //
    // - Once a check has said stop, the hook runs on every instruction, so the error escapes a pcall or
    //   coroutine.resume that catches it almost at once.
    // - debug.sethook keeps the hook function per thread, and a new coroutine inherits only the count, so the
    //   hook would do nothing there. coroutine.create and coroutine.wrap are replaced to hook each new
    //   coroutine too; wrap is rebuilt on create, propagating errors as the standard one does.
    private static readonly string StopHookChunk = $$"""
        local stop = {{StopHandoff}}
        {{StopHandoff}} = nil
        local sethook, create, resume = debug.sethook, coroutine.create, coroutine.resume
        local interval = {{StopCheckInterval}}
        local hook
        hook = function()
          local reason = stop()
          if reason then
            interval = 1
            sethook(hook, "", 1)
            error(reason, 0)
          elseif interval ~= {{StopCheckInterval}} then
            -- The stop was cleared, as the REPL does between lines, so go back to the usual pace.
            interval = {{StopCheckInterval}}
            sethook(hook, "", interval)
          end
        end
        sethook(hook, "", interval)

        coroutine.create = function(f)
          local co = create(f)
          sethook(co, hook, "", interval)
          return co
        end
        coroutine.wrap = function(f)
          local co = coroutine.create(f)
          return function(...)
            local results = table.pack(resume(co, ...))
            if not results[1] then
              error(results[2], 0)
            end
            return table.unpack(results, 2, results.n)
          end
        end
        debug.sethook = function() error("{{SetHookReserved}}", 2) end
        """;

    /// <summary>
    /// Makes an interpreter, lets <paramref name="run"/> use it, then disposes it.
    /// </summary>
    /// <remarks>
    /// <c>print</c>, <c>io.write</c>, and <c>io.stderr</c> go to <paramref name="output"/>. A stop is
    /// reported as its reason, a Lua error with its traceback, and <c>os.exit</c> with a non-zero status is reported as that status;
    /// none of them is thrown. Other exceptions, which would mean a bug in the interpreter or the caller, are left to
    /// the shell loop.
    /// </remarks>
    /// <param name="output">Where the code's output and any error go.</param>
    /// <param name="workingDirectory">Where relative paths in <c>dofile</c>, <c>require</c>, and <c>io.open</c> start.</param>
    /// <param name="run">What to do with the interpreter, such as <c>lua =&gt; lua.DoString(code)</c>.</param>
    /// <param name="system">
    /// What the <c>foundation</c> table reports, or <see langword="null"/> to leave the table out.
    /// </param>
    /// <param name="stop">
    /// Checked every <see cref="StopCheckInterval"/> instructions. A reason it returns, such as <c>Interrupted.</c>,
    /// ends the code with that message. Without it, code runs until it finishes. See <see cref="ScriptStop"/>.
    /// </param>
    /// <param name="scopes">
    /// What the code may reach through the <c>foundation</c> table besides the version; see <see cref="ScriptScopes"/>.
    /// </param>
    /// <param name="libraryDirectory">
    /// Where <c>require</c> finds modules, such as <c>/mnt/system/lib</c>, or several folders separated by <c>;</c>,
    /// searched in order; <see langword="null"/> leaves Lua's default search path.
    /// </param>
    /// <param name="input">What <c>io.read</c> reads, or <see langword="null"/> for the console.</param>
    /// <returns><see langword="true"/> if the code finished without an error, a stop, or a non-zero exit.</returns>
    public static bool Run(
        IShellOutput output,
        string workingDirectory,
        Action<LuaInterpreter> run,
        ISystemInfo? system = null,
        Func<string?>? stop = null,
        ScriptScopes scopes = ScriptScopes.All,
        string? libraryDirectory = null,
        TextReader? input = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentException.ThrowIfNullOrEmpty(workingDirectory);
        ArgumentNullException.ThrowIfNull(run);

        using ShellOutputWriter writer = new(output);
        var latch = stop is null ? null : new StopLatch(stop);
        using var lua = Create(writer, workingDirectory, system, latch, scopes, libraryDirectory);
        if (input is not null)
            lua.Input = input;
        return Report(output, writer, latch, () => run(lua));
    }

    /// <summary>
    /// Runs <paramref name="action"/>, reporting a Lua error or a non-zero <c>os.exit</c> on
    /// <paramref name="output"/> instead of throwing.
    /// </summary>
    /// <param name="writer">The interpreter's writer, finished before an error so the error starts its own line.</param>
    /// <param name="latch">What may have stopped the code, whose reason is then all that's reported.</param>
    /// <returns><see langword="true"/> if it finished without an error, a stop, or a non-zero exit.</returns>
    internal static bool Report(IShellOutput output, ShellOutputWriter writer, StopLatch? latch, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (LuaException exception)
        {
            // Finish any partial line the code wrote, so the error starts on a line of its own.
            writer.FinishLine();

            // A stop is something the person or the system chose, not a fault in the code, so where it was doesn't matter.
            if (latch?.Reason is { } reason)
            {
                output.WriteWarning(reason);
                return false;
            }

            output.WriteWarning($"Lua error: {exception.Message}");
            if (!string.IsNullOrEmpty(exception.LuaStackTrace))
                output.WriteWarning(exception.LuaStackTrace);
            return false;
        }
        catch (LuaExitException exit)
        {
            if (exit.ExitCode == 0)
                return true;

            writer.FinishLine();
            output.WriteWarning($"Lua exited with status {exit.ExitCode}.");
            return false;
        }
    }

    /// <summary>
    /// Makes an interpreter with its output on <paramref name="writer"/>, the <c>foundation</c> table, and the stop hook.
    /// </summary>
    /// <param name="latch">What stops the code, or <see langword="null"/> to let it run until it finishes.</param>
    internal static LuaInterpreter Create(
        TextWriter writer,
        string workingDirectory,
        ISystemInfo? system,
        StopLatch? latch,
        ScriptScopes scopes,
        string? libraryDirectory)
    {
        LuaInterpreter lua = new() { WorkingDirectory = workingDirectory, Output = writer, Error = writer };
        if (system is not null)
        {
            FoundationLibrary.Open(lua.State, system, scopes);
            FilesLibrary.Open(lua.State, () => lua.WorkingDirectory ?? "/", system, scopes);
            OutputLibrary.Open(lua);
        }

        if (libraryDirectory is not null)
            SetLibraryDirectory(lua, libraryDirectory);

        if (latch is not null)
            InstallStopHook(lua, latch);

        // Inside another system, scripts reach files only through foundation.files, which keeps them within the root.
        if (system?.Root is not null)
            lua.DoString(RootedChunk, "=rooted");
        return lua;
    }

    /// <summary>
    /// What a script loses where Rhodium runs inside another system, as in Roundhouse: Lua's own ways to the host's
    /// files and programs, which would go around the root. Each says so when called. <c>require</c> keeps working,
    /// but only from the folders it was given, which a script can no longer change. Rhodium's own scripts use none
    /// of these; <c>io.write</c> and <c>io.read</c> stay.
    /// </summary>
    private const string RootedChunk = """
        local function refuse(name)
            return function()
                error(name .. " isn't available while Rhodium runs inside another system; use foundation.files", 2)
            end
        end

        -- Kept here, under names of their own, so replacing the globals below doesn't replace these.
        local searchers, path = package.searchers, package.path
        local search = searchers[2]
        searchers[2] = function(name)
            local chunk, file = search(name, path)
            -- require hands this to the module and its caller; the module's name, not the host's path to it.
            return chunk, file and name
        end
        searchers[3], searchers[4] = nil, nil
        package.loadlib, package.searchpath, package.cpath = nil, nil, ""

        for _, name in ipairs({ "open", "lines", "popen", "input", "output", "close", "tmpfile" }) do
            io[name] = refuse("io." .. name)
        end
        for _, name in ipairs({ "execute", "remove", "rename", "tmpname", "getenv" }) do
            os[name] = refuse("os." .. name)
        end
        dofile, loadfile = refuse("dofile"), refuse("loadfile")
        debug = nil
        """;

    // The global that hands ScriptFile.Load to the searcher; the chunk clears it before the script runs.
    private const string LoadHandoff = "__foundation_load";

    // Lua's own search, but the file is loaded under ScriptFile's name for it. The path is the script's to change, unless
    // whoever calls this gives one.
    private const string SearcherChunk = $$"""
        local load, search_path = {{LoadHandoff}}, package.searchpath
        {{LoadHandoff}} = nil
        package.searchers[2] = function(name, path)
            local file, problem = search_path(name, path or package.path)
            if not file then
                return problem
            end
            local chunk, failure = load(file)
            if not chunk then
                error(failure, 0)
            end
            return chunk, file
        end
        """;

    /// <summary>
    /// Points <c>require</c> at <paramref name="directory"/> only, so <c>require("foundation.args")</c> loads
    /// <c>foundation/args.lua</c> there, and no native modules load.
    /// </summary>
    /// <param name="directory">One folder, or several separated by <c>;</c>, searched in order.</param>
    private static void SetLibraryDirectory(LuaInterpreter lua, string directory)
    {
        var state = lua.State;
        List<string> patterns = [];
        foreach (var folder in directory.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var root = folder.TrimEnd('/');
            patterns.Add($"{root}/?.lua");
            patterns.Add($"{root}/?/init.lua");
        }

        state.GetGlobal("package");
        state.PushString(LuaText.Encode(string.Join(';', patterns)));
        state.SetField(-2, "path");
        state.PushString("");
        state.SetField(-2, "cpath");
        state.Pop(1);

        state.PushCSharpFunction(loading =>
        {
            if (ScriptFile.Load(loading, LuaText.Decode(loading.L_CheckString(1))) is not { } problem)
                return 1;
            loading.PushNil();
            loading.PushString(LuaText.Encode(problem));
            return 2;
        });
        state.SetGlobal(LoadHandoff);
        lua.DoString(SearcherChunk, "=searcher");
    }

    private static void InstallStopHook(LuaInterpreter lua, StopLatch latch)
    {
        lua.State.PushCSharpFunction(state =>
        {
            if (latch.Check() is { } reason)
                state.PushString(LuaText.Encode(reason));
            else
                state.PushNil();

            return 1;
        });
        lua.State.SetGlobal(StopHandoff);
        lua.DoString(StopHookChunk, "=stop-hook");
    }
}
