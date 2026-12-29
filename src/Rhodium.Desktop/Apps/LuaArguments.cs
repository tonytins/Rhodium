using Cosmos.Executable.Lua;
using Rhodium.Interface.Documents;
using Rhodium.Scripting;

namespace Rhodium.Desktop.Apps;

/// <summary>Reads what an app's code passes to the desktop. Anything it can't use is an error on the line that passed it.</summary>
/// <param name="lua">The state the call is in.</param>
/// <param name="what">What was called, such as <c>window:setItems</c>, for its errors to start with.</param>
internal readonly struct LuaArguments(ILuaState lua, string what)
{
    /// <summary>Raises a Lua error, so it never returns.</summary>
    public static int Fail(ILuaState lua, string message)
    {
        // Pushed rather than passed to L_Error, which would treat the message as a format string.
        lua.PushString(LuaText.Encode(message));
        return lua.Error();
    }

    public int Fail(string reason) => Fail(lua, $"{what} {reason}");

    public string Text(int argument) => LuaText.Decode(lua.L_CheckString(argument));

    public bool Boolean(int argument)
    {
        if (lua.Type(argument) != LuaType.LUA_TBOOLEAN)
            Fail("needs true or false");
        return lua.ToBoolean(argument);
    }

    /// <summary>A number that isn't endless, or missing.</summary>
    public double Number(int argument)
    {
        var number = lua.Type(argument) == LuaType.LUA_TNUMBER ? lua.ToNumber(argument) : double.NaN;
        if (!double.IsFinite(number))
            Fail("needs a number");
        return number;
    }

    /// <summary>
    /// Goes through a table's entries from 1 until one is missing, with each on top of the stack while it's looked at.
    /// </summary>
    /// <param name="of">What it's a table of, such as <c>items</c>.</param>
    public void Each(int argument, int most, string of, Action<int> use)
    {
        if (lua.Type(argument) != LuaType.LUA_TTABLE)
            Fail($"needs a table of {of}");
        for (var index = 1; lua.RawGetI(argument, index) != LuaType.LUA_TNIL; index++)
        {
            if (index > most)
                Fail($"can have {most} {of}");
            use(index);
            lua.Pop(1);
        }

        lua.Pop(1);
    }

    /// <summary>Text in a field of the table on top of the stack, or <see langword="null"/> when it isn't there.</summary>
    public string? TextField(string name)
    {
        var type = lua.GetField(-1, name);
        var text = type is LuaType.LUA_TSTRING or LuaType.LUA_TNUMBER ? LuaText.Decode(lua.ToString(-1)) : null;
        lua.Pop(1);
        if (text is null && type != LuaType.LUA_TNIL)
            Fail($"needs {name} to be text");
        return text;
    }

    /// <summary>Whether a field of the table on top of the stack is <c>true</c>. It isn't when it's missing.</summary>
    public bool FlagField(string name)
    {
        var type = lua.GetField(-1, name);
        var value = type == LuaType.LUA_TBOOLEAN && lua.ToBoolean(-1);
        lua.Pop(1);
        if (type is not (LuaType.LUA_TBOOLEAN or LuaType.LUA_TNIL))
            Fail($"needs {name} to be true or false");
        return value;
    }

    /// <summary>A whole number of pixels in a field of the table on top of the stack.</summary>
    public int PixelsField(string name, int otherwise = 0)
    {
        var type = lua.GetField(-1, name);
        var number = type == LuaType.LUA_TNUMBER ? Math.Round(lua.ToNumber(-1)) : type == LuaType.LUA_TNIL ? otherwise : double.NaN;
        lua.Pop(1);
        if (!(Math.Abs(number) <= InterfaceReader.LargestNumber))
            Fail($"needs {name} to be a number of pixels, up to {InterfaceReader.LargestNumber}");
        return (int)number;
    }
}
