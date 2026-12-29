using Cosmos.Executable.Lua;
using Rhodium.Bundles;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>
/// <c>foundation.desktop</c>: how an app that shows others, such as one for files, finds and opens them. It needs the <c>system</c> scope.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><c>open(app)</c>: opens an app, by its name or its bundle's path, or brings its windows forward. It opens
/// once the function that asked has finished, and the system says so if it can't.</description></item>
/// <item><description><c>describe(path)</c>: what a bundle says about itself, <c>{name, icon, version, description}</c>, or
/// <c>nil</c> and why. <c>icon</c> is a full path.</description></item>
/// <item><description><c>apps()</c>: the system's apps, then the user's, each as <c>describe</c> has it, with <c>path</c>,
/// <c>identifier</c>, and <c>open</c>.</description></item>
/// <item><description><c>minimized()</c>: the windows that are, oldest first, each <c>{id, title, icon}</c>.</description></item>
/// <item><description><c>restore(id)</c>: brings one back, and gives whether it was still there.</description></item>
/// <item><description><c>onChange(function)</c>: calls it after either list changes.</description></item>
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
        Add("apps", lua =>
        {
            lua.NewTable();
            var count = 0;
            foreach (var listing in host.Opener.Available())
            {
                if (listing.Bundle is not { } bundle)
                    continue;
                Push(lua, bundle, host.Root);
                Set(lua, "path", FileRoot.Script(host.Root, listing.Path));
                Set(lua, "identifier", bundle.Identifier);
                lua.PushBoolean(host.Opener.IsOpen(bundle.Identifier));
                lua.SetField(-2, "open");
                lua.RawSetI(-2, ++count);
            }

            return 1;
        });
        Add("minimized", lua =>
        {
            lua.NewTable();
            var count = 0;
            foreach (var window in host.Windows.Minimized)
            {
                lua.NewTable();
                lua.PushInteger(window.Id);
                lua.SetField(-2, "id");
                Set(lua, "title", window.Title);
                Set(lua, "icon", window.App?.Icon is { } icon ? FileRoot.Script(host.Root, icon) : null);
                lua.RawSetI(-2, ++count);
            }

            return 1;
        });
        Add("restore", lua =>
        {
            var id = lua.L_CheckInteger(1);
            var window = host.Windows.Minimized.FirstOrDefault(window => window.Id == id);
            if (window is not null)
                host.Windows.Raise(window);
            lua.PushBoolean(window is not null);
            return 1;
        });
        Add("onChange", lua =>
        {
            if (lua.Type(1) != LuaType.LUA_TFUNCTION)
                return LuaArguments.Fail(lua, "foundation.desktop.onChange needs a function");
            lua.PushValue(1);
            if (host.Listen(owner, lua.L_Ref(LuaDef.LUA_REGISTRYINDEX)) is { } before)
                lua.L_Unref(LuaDef.LUA_REGISTRYINDEX, before);
            return 0;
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
        Set(lua, "name", bundle.Name);
        Set(lua, "icon", bundle.Icon is { } icon ? FileRoot.Script(root, icon) : null);
        Set(lua, "version", bundle.Version);
        Set(lua, "description", bundle.Description);
    }

    // A field with nothing in it is left out, which Lua reads as nil.
    private static void Set(ILuaState lua, string name, string? value)
    {
        if (value is null)
            return;
        lua.PushString(LuaText.Encode(value));
        lua.SetField(-2, name);
    }
}
