using System.Diagnostics;
using Cosmos.Executable.Lua;
using Rhodium.Bundles;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Windows;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Vdb;

namespace Rhodium.Desktop.Apps;

/// <summary>
/// <c>foundation.desktop</c>: how an app that shows others, such as one for files, finds and opens them, and how Settings changes the
/// desktop itself. It needs the <c>system</c> scope.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><c>open(app, part)</c>: opens an app, by its name or its bundle's path, or brings its windows forward, then tells it
/// which part of it to show, if one is given. It opens
/// once the function that asked has finished, and the system says so if it can't.</description></item>
/// <item><description><c>describe(path)</c>: what a bundle says about itself, <c>{name, icon, version, description}</c>, or
/// <c>nil</c> and why. <c>icon</c> is a full path.</description></item>
/// <item><description><c>apps()</c>: the system's apps, then the user's, each as <c>describe</c> has it, with <c>path</c>,
/// <c>identifier</c>, and <c>open</c>.</description></item>
/// <item><description><c>windows()</c>: the ones someone could go to, in the order they were opened, each <c>{id, title, icon, front,
/// minimized}</c>.</description></item>
/// <item><description><c>raise(id)</c>: brings one forward, or back if it's minimized, and gives whether it was still there.</description></item>
/// <item><description><c>minimize(id)</c>: takes one off the screen, and gives whether it could.</description></item>
/// <item><description><c>shell()</c>, and <c>setShell(name)</c>: how the desktop is arranged, <c>dock</c> or <c>taskbar</c>. Someone is asked
/// whether to keep a new one.</description></item>
/// <item><description><c>look()</c>: how the desktop looks, each setting's value by its name, as <c>appearance</c> has them.</description></item>
/// <item><description><c>choices(setting)</c>: what one can be, each <c>{name}</c>, with the <c>color</c> an accent, or no wallpaper, has in this
/// theme, or the <c>picture</c> a wallpaper is.</description></item>
/// <item><description><c>setLook(setting, value)</c>: changes one, giving <c>true</c>, or <c>nil</c> and why.</description></item>
/// <item><description><c>restoreLook()</c>: puts all but the wallpaper back as they were at first.</description></item>
/// <item><description><c>desktops()</c>: the apps that can have the desktop, each <c>{name, path, icon, chosen}</c>.</description></item>
/// <item><description><c>setDesktop(path)</c>: gives it to one, giving <c>true</c>, or <c>nil</c> and why.</description></item>
/// <item><description><c>vdb()</c>: <c>{on, address, port, problem, computers}</c>, where each computer is <c>{name, builtIn,
/// connected}</c>, or <c>nil</c> where none can connect.</description></item>
/// <item><description><c>setVdb(on)</c>, and <c>forget(name)</c>, which gives whether that computer was trusted.</description></item>
/// <item><description><c>onChange(function)</c>: calls it with what changed: <c>apps</c>, <c>windows</c>, <c>look</c>, <c>shell</c>, <c>vdb</c>,
/// or <c>clock</c>, as each minute starts.</description></item>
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
            var part = lua.IsNoneOrNil(2) ? null : LuaText.Decode(lua.L_CheckString(2));
            if (part == AppWindows.DesktopPart)
                return LuaArguments.Fail(lua, "foundation.desktop.open can't ask for an app's desktop. Use foundation.desktop.setDesktop");
            host.Ask(target, Directory(), part);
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
                if (listing.Bundle is not { HasPanel: false } bundle)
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
        Add("windows", lua =>
        {
            lua.NewTable();
            var count = 0;
            var front = host.Windows.FrontListed;
            foreach (var window in host.Windows.Listed)
            {
                lua.NewTable();
                lua.PushInteger(window.Id);
                lua.SetField(-2, "id");
                Set(lua, "title", window.Title);
                Set(lua, "icon", window.App?.Icon is { } icon ? FileRoot.Script(host.Root, icon) : null);
                SetFlag(lua, "front", window == front);
                SetFlag(lua, "minimized", host.Windows.Minimized.Contains(window));
                lua.RawSetI(-2, ++count);
            }

            return 1;
        });
        Add("raise", lua =>
        {
            var window = Listed(lua);
            if (window is not null)
                host.Windows.Raise(window);
            lua.PushBoolean(window is not null);
            return 1;
        });
        Add("minimize", lua =>
        {
            lua.PushBoolean(Listed(lua) is { } window && host.Windows.Minimize(window));
            return 1;
        });
        Add("shell", lua =>
        {
            lua.PushString(NameOf(host.Shell?.Shell ?? ShellKind.Dock));
            return 1;
        });
        Add("setShell", lua =>
        {
            var name = LuaText.Decode(lua.L_CheckString(1));
            if (host.Shell is not { } shell)
                return LuaArguments.Fail(lua, "foundation.desktop.setShell: there's no desktop to arrange");
            foreach (var kind in Enum.GetValues<ShellKind>())
            {
                if (NameOf(kind) != name)
                    continue;
                shell.ChooseShell(kind);
                return 0;
            }

            return LuaArguments.Fail(lua, $"foundation.desktop.setShell: there's no shell called \"{name}\". They're dock and taskbar");
        });
        Add("look", lua =>
        {
            lua.NewTable();
            foreach (var setting in host.Look.All())
                Set(lua, setting.Name, setting.Now);
            return 1;
        });
        Add("choices", lua =>
        {
            var setting = Setting(lua, "choices");
            lua.NewTable();
            for (var index = 0; index < setting.Choices.Count; index++)
            {
                var name = setting.Choices[index];
                lua.NewTable();
                Set(lua, "name", name);
                if (setting.Name == "accent")
                    Set(lua, "color", Accent.From(Accent.ReadyMade[index].Color, host.Look.Current.IsDark).Middle.ToString());
                if (setting.Name == "wallpaper" && name == LookSettings.NoWallpaper)
                    Set(lua, "color", new DesktopLook(host.Look.Current).Backdrop.ToString());
                else if (setting.Name == "wallpaper")
                    Set(lua, "picture", FileRoot.Script(host.Root, host.Look.Wallpapers.SmallPathOf(name)));
                lua.RawSetI(-2, index + 1);
            }

            return 1;
        });
        Add("setLook", lua =>
        {
            var setting = Setting(lua, "setLook");
            var value = LuaText.Decode(lua.L_CheckString(2));
            if (host.Look.Set(setting, value))
            {
                lua.PushBoolean(true);
                return 1;
            }

            lua.PushNil();
            lua.PushString(LuaText.Encode($"{setting.Name} can't be {value}"));
            return 2;
        });
        Add("restoreLook", _ =>
        {
            host.Look.Restore();
            return 0;
        });
        Add("desktops", lua =>
        {
            lua.NewTable();
            if (host.Shell is not { } shell)
                return 1;
            var count = 0;
            var isListed = false;
            foreach (var listing in host.Opener.Available())
            {
                if (listing.Bundle is not { HasDesktop: true } bundle)
                    continue;
                var path = FileRoot.Script(host.Root, listing.Path);
                isListed |= path == shell.ChosenDesktop;
                Push(lua, bundle, host.Root);
                Set(lua, "path", path);
                SetFlag(lua, "chosen", path == shell.ChosenDesktop);
                lua.RawSetI(-2, ++count);
            }

            // One that was deleted keeps the desktop for as long as it's open.
            if (!isListed)
            {
                lua.NewTable();
                Set(lua, "name", AppWindows.NameOf(shell.ChosenDesktop));
                Set(lua, "path", shell.ChosenDesktop);
                SetFlag(lua, "chosen", true);
                lua.RawSetI(-2, ++count);
            }

            return 1;
        });
        Add("setDesktop", lua =>
        {
            var path = LuaText.Decode(lua.L_CheckString(1));
            if (host.Shell is null)
                return LuaArguments.Fail(lua, "foundation.desktop.setDesktop: there's no desktop to give");
            if (host.Opener.Available().Any(listing => listing.Bundle is { HasDesktop: true } && FileRoot.Script(host.Root, listing.Path) == path))
            {
                host.Shell.ChooseDesktop(path);
                lua.PushBoolean(true);
                return 1;
            }

            lua.PushNil();
            lua.PushString(LuaText.Encode($"there's no app with a desktop at {path}"));
            return 2;
        });
        Add("vdb", lua =>
        {
            if (host.Vdb is not var (access, address))
            {
                lua.PushNil();
                return 1;
            }

            lua.NewTable();
            SetFlag(lua, "on", access.IsOn);
            Set(lua, "address", address());
            lua.PushInteger(VdbProtocol.Port);
            lua.SetField(-2, "port");
            Set(lua, "problem", access.Problem);
            lua.NewTable();
            for (var index = 0; index < access.Computers.Count; index++)
            {
                var computer = access.Computers[index];
                lua.NewTable();
                Set(lua, "name", computer.Name);
                SetFlag(lua, "builtIn", computer.IsBuiltIn);
                SetFlag(lua, "connected", access.Connected.Contains(computer));
                lua.RawSetI(-2, index + 1);
            }

            lua.SetField(-2, "computers");
            return 1;
        });
        Add("setVdb", lua =>
        {
            if (lua.Type(1) != LuaType.LUA_TBOOLEAN)
                return LuaArguments.Fail(lua, "foundation.desktop.setVdb needs true or false");
            if (host.Vdb is not var (access, _))
                return LuaArguments.Fail(lua, "foundation.desktop.setVdb: no computer can connect to this system");
            if (lua.ToBoolean(1))
                access.TurnOn();
            else
                access.TurnOff();
            return 0;
        });
        Add("forget", lua =>
        {
            var name = LuaText.Decode(lua.L_CheckString(1));
            var access = host.Vdb?.Access;
            var computer = access?.Computers.FirstOrDefault(computer => computer.Name == name);
            lua.PushBoolean(computer is not null && access!.Forget(computer));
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

        LookSetting Setting(ILuaState lua, string function)
        {
            var name = LuaText.Decode(lua.L_CheckString(1));
            if (host.Look.Find(name) is { } setting)
                return setting;
            LuaArguments.Fail(lua, $"foundation.desktop.{function}: there's no setting called \"{name}\"");
            throw new UnreachableException("Lua's own error should have been thrown.");
        }

        DesktopWindow? Listed(ILuaState lua)
        {
            var id = lua.L_CheckInteger(1);
            return host.Windows.Listed.FirstOrDefault(window => window.Id == id);
        }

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

    private static string NameOf(ShellKind shell) => shell == ShellKind.Dock ? "dock" : "taskbar";

    private static void SetFlag(ILuaState lua, string name, bool value)
    {
        lua.PushBoolean(value);
        lua.SetField(-2, name);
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
