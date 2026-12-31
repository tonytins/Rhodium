using Cosmos.Executable.Lua;
using Rhodium.Storage;

namespace Rhodium.Scripting;

/// <summary>Loads a script under a name that says which file it is in few characters.</summary>
/// <remarks>
/// Lua cuts what it calls a script to about 60 characters, and keeps the end. An app's file has a long way to it, so its
/// errors would start partway through a folder's name.
/// </remarks>
internal static class ScriptFile
{
    // The global that hands a loaded script to the chunk that runs it, which clears it first.
    private const string MainHandoff = "__foundation_main";

    /// <summary>What errors call the script: from its app's folder on, such as <c>Notes.app/Contents/Lua/main.lua</c>, or its whole path.</summary>
    internal static string NameOf(string path)
    {
        var inApp = path.LastIndexOf(".app/Contents/", StringComparison.OrdinalIgnoreCase);
        return inApp < 0 ? path : path[(path.LastIndexOf('/', inApp) + 1)..];
    }

    /// <summary>Loads the script, without running it, and leaves it on the stack.</summary>
    /// <returns>Why it couldn't, with nothing left on the stack, or <see langword="null"/>.</returns>
    internal static string? Load(ILuaState state, string path)
    {
        var name = NameOf(path);
        string code;
        try
        {
            code = LuaString(WithoutPreamble(LargeArray.OfFile(path)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OutOfMemoryException)
        {
            return $"cannot read {name}: {exception.Message}";
        }

        if (state.L_LoadBufferX(code, LuaText.Encode("@" + name), "t") == ThreadStatus.LUA_OK)
            return null;
        var problem = state.ToString(-1) is { } text ? LuaText.Decode(text) : $"cannot load {name}";
        state.Pop(1);
        return problem;
    }

    /// <summary>Runs the script.</summary>
    /// <exception cref="LuaException">It can't be read, has a mistake in it, or raised an error it didn't catch.</exception>
    /// <exception cref="LuaExitException">It called <c>os.exit</c>.</exception>
    internal static void Run(LuaInterpreter lua, string path)
    {
        if (Load(lua.State, path) is { } problem)
            throw new LuaException(problem, "");

        // Through DoString, whose errors say how the script got there.
        lua.State.SetGlobal(MainHandoff);
        lua.DoString($"local main = {MainHandoff} {MainHandoff} = nil return main()", "=main");
    }

    // As Lua's own loadfile has it: a byte order mark, then a first line for a Unix shell, which keeps its line break so
    // the lines after it count the same.
    private static ReadOnlySpan<byte> WithoutPreamble(ReadOnlySpan<byte> code)
    {
        if (code.StartsWith("\uFEFF"u8))
            code = code[3..];
        if (code.IsEmpty || code[0] != '#')
            return code;
        var lineBreak = code.IndexOf((byte)'\n');
        return lineBreak < 0 ? [] : code[lineBreak..];
    }

    // A character for each byte, as Lua's strings are here, so bytes that aren't text reach the script as they were.
    private static string LuaString(ReadOnlySpan<byte> bytes)
    {
        var characters = LargeArray.Of<char>(bytes.Length);
        for (var index = 0; index < bytes.Length; index++)
            characters[index] = (char)bytes[index];
        return new string(characters);
    }
}
