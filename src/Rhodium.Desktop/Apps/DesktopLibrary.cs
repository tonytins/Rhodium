using Cosmos.Executable.Lua;
using Rhodium.Bundles;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>
/// <c>foundation.desktop</c>: how an app that shows others, such as one for files, opens them. It needs the <c>system</c> scope.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><c>open(app)</c>: opens an app, by its name or its bundle's path, or brings its windows forward. It opens
/// once the function that asked has finished, and the system says so if it can't.</description></item>
/// <item><description><c>describe(path)</c>: what a bundle says about itself, <c>{name, icon, version, description}</c>, or
/// <c>nil</c> and why. <c>icon</c> is a full path.</description></item>
/// </list>
/// </remarks>
internal static class DesktopLibrary
{
    public static void Open(LuaOwner owner, Bundle app, AppWindows host)
    {
        var state = owner.Interpreter.State;
        FoundationLibrary.PushTable(state);
        state.NewTable();
        Add("open", lua =>
        {
            var target = LuaText.Decode(lua.L_CheckString(1));
            if (string.IsNullOrWhiteSpace(target))
                return LuaArguments.Fail(lua, "foundation.desktop.open needs an app's name, or the path of one");
            host.Ask(target, Directory());
            return 0;
        });
        Add("describe", lua =>
        {
            var path = ShellPaths.Resolve(Directory(), LuaText.Decode(lua.L_CheckString(1)));
            try
            {
                Push(lua, Bundle.Read(FileRoot.Host(host.Root, path)), host.Root);
                return 1;
            }
            catch (Exception exception) when (exception is BundleException or UnauthorizedAccessException)
            {
                lua.PushNil();
                lua.PushString(LuaText.Encode(exception.Message));
                return 2;
            }
        });
        state.SetField(-2, "desktop");
        state.Pop(1);

        string Directory() => owner.Interpreter.WorkingDirectory ?? "/";

        void Add(string name, Func<ILuaState, int> function)
        {
            var isAllowed = (app.Needs & ScriptScopes.System) != 0;
            state.PushCSharpFunction(lua => isAllowed
                ? function(lua)
                : LuaArguments.Fail(lua, FoundationLibrary.UndeclaredMessage($"desktop.{name}", ScriptScopes.System)));
            state.SetField(-2, name);
        }
    }

    private static void Push(ILuaState lua, Bundle bundle, FileRoot? root)
    {
        lua.NewTable();
        Set("name", bundle.Name);
        Set("icon", bundle.Icon is { } icon ? FileRoot.Script(root, icon) : null);
        Set("version", bundle.Version);
        Set("description", bundle.Description);

        void Set(string name, string? value)
        {
            if (value is null)
                return;
            lua.PushString(LuaText.Encode(value));
            lua.SetField(-2, name);
        }
    }
}
