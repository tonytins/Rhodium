using Cosmos.Executable.Lua;
using Rhodium.Scripting;

namespace Rhodium.Bundles;

/// <summary>
/// <c>foundation.app</c>: what an open app's code knows about its own bundle.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><c>name</c>, <c>identifier</c>, and <c>version</c> (or <c>nil</c>), from <c>Info.xml</c>.</description></item>
/// <item><description><c>path</c>: the bundle folder.</description></item>
/// <item><description><c>resource(path)</c>: the full path of a file in <c>Contents/Resources/</c>, such as
/// <c>foundation.app.resource("main.uix")</c>; a path that would leave that folder is an error.</description></item>
/// </list>
/// <para>It's there for every app, with no scope: an app always knows itself. Reading a resource still goes
/// through <c>foundation.files</c>, which needs <c>files</c>.</para>
/// </remarks>
public static class AppLibrary
{
    /// <summary>Puts <c>foundation.app</c> in the <c>foundation</c> table, creating the table if it's missing.</summary>
    /// <param name="root">Where Rhodium's <c>/</c> is when it runs inside another system, so the app's paths are
    /// given as scripts name them; <see langword="null"/> in the kernel.</param>
    public static void Open(ILuaState state, Bundle app, FileRoot? root = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(app);

        FoundationLibrary.PushTable(state);

        state.NewTable();
        SetString(state, "name", app.Name);
        SetString(state, "identifier", app.Identifier);
        var path = FileRoot.Script(root, app.Path);
        SetString(state, "path", path);
        if (app.Version is { } version)
            SetString(state, "version", version);

        var resources = $"{path}/Contents/Resources";
        state.PushCSharpFunction(lua =>
        {
            var relative = LuaText.Decode(lua.L_CheckString(1));
            if (!SystemDirectory.IsValidPath(relative))
            {
                lua.PushString(LuaText.Encode(
                    $"foundation.app.resource needs a path inside Contents/Resources, such as \"main.uix\", not \"{relative}\""));
                return lua.Error();
            }

            lua.PushString(LuaText.Encode($"{resources}/{relative}"));
            return 1;
        });
        state.SetField(-2, "resource");

        state.SetField(-2, "app");
        state.Pop(1);
    }

    private static void SetString(ILuaState state, string key, string value)
    {
        state.PushString(LuaText.Encode(value));
        state.SetField(-2, key);
    }
}
