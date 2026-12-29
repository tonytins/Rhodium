using Cosmos.Executable.Lua;
using Rhodium.Interface.Documents;
using Rhodium.Shell;

namespace Rhodium.Scripting;

/// <summary>
/// <c>foundation.write(text, role)</c>: writes text as <c>io.write</c> does, saying what it's for, such as <c>"warning"</c>.
/// </summary>
/// <remarks>
/// Where output has colours, the role decides which. Everywhere else, such as the console, it's plain text, so a command never
/// has to ask. There are no escape codes, and nothing to strip from output that's caught.
/// </remarks>
internal static class OutputLibrary
{
    public static void Open(LuaInterpreter lua)
    {
        var state = lua.State;
        FoundationLibrary.PushTable(state);
        state.PushCSharpFunction(caller => Write(caller, lua));
        state.SetField(-2, "write");
        state.Pop(1);
    }

    private static int Write(ILuaState state, LuaInterpreter lua)
    {
        var text = LuaText.Decode(state.L_CheckString(1));
        ColorRole? role = null;
        if (!state.IsNoneOrNil(2))
        {
            var name = LuaText.Decode(state.L_CheckString(2));
            role = ColorValue.Parse(name)?.Role;
            if (role is null)
            {
                state.PushString(LuaText.Encode($"foundation.write doesn't know the role \"{name}\""));
                return state.Error();
            }
        }

        if (lua.Output is ShellOutputWriter writer)
            writer.Write(text, role);
        else
            lua.Output?.Write(text);
        return 0;
    }
}
