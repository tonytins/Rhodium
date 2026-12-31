using System.Text.RegularExpressions;
using Cosmos.Executable.Lua;
using Rhodium.Scripting;

namespace Rhodium.Roundhouse.Documents;

/// <summary>Reads Lua with Rhodium's own, without running it.</summary>
internal static partial class LuaCheck
{
    /// <summary>What Rhodium would say is wrong with a script before it ran, or <see langword="null"/>.</summary>
    public static TextMistake? WhatsWrong(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using LuaInterpreter lua = new();
        if (lua.State.L_LoadBufferX(LuaText.Encode(text), "=text", "t") == ThreadStatus.LUA_OK)
            return null;
        var message = LuaText.Decode(lua.State.ToString(-1) ?? "");
        return Placed().Match(message) is { Success: true } placed
            ? new TextMistake(placed.Groups[2].Value, int.Parse(placed.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            : new TextMistake(message, 1);
    }

    [GeneratedRegex(@"^text:(\d+): (.*)$", RegexOptions.Singleline)]
    private static partial Regex Placed();
}
