using Cosmos.Executable.Lua;
using Rhodium.Airo.Projects;
using Rhodium.Airo.Simulation;
using Rhodium.Desktop.Shells;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Airo.Testing;

/// <summary>How one case went.</summary>
/// <param name="File">The file it's in, from the project's folder, such as <c>Tests/sums.lua</c>.</param>
/// <param name="Name">What the case is called, or <see langword="null"/> when the file itself couldn't be run.</param>
/// <param name="Failure">Why it failed, or <see langword="null"/> when it passed.</param>
public sealed record CaseResult(string File, string? Name, string? Failure)
{
    public bool HasPassed => Failure is null;

    /// <summary>The result on one line, so another program can read it.</summary>
    public override string ToString()
    {
        var what = Name is null ? File : $"{File}: {Name}";
        return HasPassed ? $"pass {what}" : $"fail {what}: {Failure!.ReplaceLineEndings(" ")}";
    }
}

/// <summary>
/// Runs a project's tests: each <c>.lua</c> file at the top of its <c>Tests/</c>, in the order of their names. Every case
/// gets a system of its own with the app just opened, so none depends on another.
/// </summary>
/// <remarks>
/// A case fails when any of the app's code does, even if the test never looked, since a person would have run into it. The
/// test files themselves run as this computer's own programs do, with all of Lua's libraries.
/// </remarks>
/// <param name="version">What the app is told the system's version is.</param>
/// <param name="output">Where the tests' own <c>print</c> goes, and what the system noticed about the app.</param>
public sealed class ProjectTests(AppProject project, SystemVersion version, IShellOutput output)
{
    private readonly HashSet<string> noticed = new(StringComparer.Ordinal);

    /// <summary>How long a case, or a file declaring its cases, may take.</summary>
    public TimeSpan Limit { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>How the desktop the app opens on is arranged.</summary>
    public ShellKind Shell { get; init; }

    /// <summary>The project's test files, in the order they run.</summary>
    public IReadOnlyList<string> Files => Directory.Exists(project.TestsFolder)
        ? [.. Directory.GetFiles(project.TestsFolder, "*.lua").Order(StringComparer.Ordinal)]
        : [];

    /// <summary>Runs every case, giving each result as it comes.</summary>
    public IEnumerable<CaseResult> Run() => Files.SelectMany(RunFile);

    private IEnumerable<CaseResult> RunFile(string path)
    {
        var file = Path.GetRelativePath(project.Root, path).Replace('\\', '/');
        using LuaOwner owner = new(file, "the tests end", mayReplaceScripts: false, output, project.TestsFolder);

        IReadOnlyList<(string Name, int Function)> cases = [];
        var failure = Try(owner, lua =>
        {
            TestLibrary.Open(lua);
            var problem = Call(lua.State, state =>
            {
                var status = state.L_LoadBufferX(LuaText.Encode(File.ReadAllText(path)), "@" + file, "t");
                return status == ThreadStatus.LUA_OK ? state.PCall(0, 0, 0) : status;
            });
            if (problem is null)
                cases = TestLibrary.TakeCases(lua.State);
            return problem ?? (cases.Count == 0 ? "there's no test.case in it" : null);
        });
        if (failure is not null)
        {
            yield return new CaseResult(file, null, failure);
            yield break;
        }

        foreach (var (name, function) in cases)
            yield return new CaseResult(file, name, Try(owner, lua => RunCase(lua.State, function)));
    }

    // Lua errors come back as why it failed. What's caught here is this computer's trouble, such as a full disk.
    private string? Try(LuaOwner owner, Func<LuaInterpreter, string?> run)
    {
        string? failure = null;
        try
        {
            var hasFinished = owner.Run(lua => failure = run(lua), ScriptStop.After(Limit));
            return failure ?? (hasFinished ? null : "it didn't finish");
        }
        catch (Exception exception) when (exception is ProjectException or IOException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }

    private string? RunCase(ILuaState lua, int function)
    {
        using var system = SimulatedSystem.Start(project, version, Shell, Notice);
        if (!system.HasOpened)
            return $"the app didn't open: {project.WithFilesNamed(string.Join(' ', system.Printed))}";

        var known = system.Printed.Count;
        var problem = Call(lua, state =>
        {
            state.RawGetI(LuaDef.LUA_REGISTRYINDEX, function);
            TestLibrary.PushApp(state, system);
            return state.PCall(1, 0, 0);
        });

        // What the app did wrong explains a check that failed after it, so it comes first.
        return system.HasFailed
            ? $"the app failed: {project.WithFilesNamed(system.Printed.Skip(known).FirstOrDefault(line => line.StartsWith("Lua error", StringComparison.Ordinal)) ?? system.Printed.LastOrDefault() ?? "it printed nothing")}"
            : problem;
    }

    private static string? Call(ILuaState lua, Func<ILuaState, ThreadStatus> call)
    {
        if (call(lua) == ThreadStatus.LUA_OK)
            return null;

        var message = lua.ToString(-1) is { } text ? LuaText.Decode(text) : "the error isn't text";
        lua.Pop(1);
        return message;
    }

    // Every case opens the app again, and would say the same things.
    private void Notice(string line)
    {
        if (noticed.Add(line))
            output.WriteLine(line);
    }
}
