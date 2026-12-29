using System.Diagnostics;
using Cosmos.Executable.Lua;
using Rhodium.Bundles;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Scripting;

namespace Rhodium.Desktop.Apps;

/// <summary><c>foundation.ui</c>: how an app opens windows, and what it can do with them.</summary>
/// <remarks>
/// <code>
/// local window = foundation.ui.open("main.uix", { title = "Counter" })
/// window:on("add", function(event) window:setText("count", "1") end)
/// window:text("count")
/// window:setChecked("add", true)
/// window:setDisabled("add", true)
/// window:close()
/// </code>
/// <para>The document is a file in the app's <c>Contents/Resources</c>. The title is the app's name unless it's
/// given.</para>
/// <para>A name the document doesn't have, or a document that can't be read, is an error where it's used, so a typo shows at
/// once instead of quietly doing nothing.</para>
/// </remarks>
internal static class UiLibrary
{
    public static void Open(LuaOwner owner, Bundle app, AppWindows host)
    {
        var state = owner.Interpreter.State;
        FoundationLibrary.PushTable(state);
        state.NewTable();
        state.PushCSharpFunction(lua => OpenWindow(lua, owner, app, host));
        state.SetField(-2, "open");
        state.SetField(-2, "ui");
        state.Pop(1);
    }

    private static int OpenWindow(ILuaState lua, LuaOwner owner, Bundle app, AppWindows host)
    {
        var path = LuaText.Decode(lua.L_CheckString(1));
        if (!SystemDirectory.IsValidPath(path))
            return Fail(lua, $"foundation.ui.open needs a file in Contents/Resources, such as \"main.uix\", not \"{path}\"");

        var title = app.Name;
        if (lua.Type(2) == LuaType.LUA_TTABLE)
        {
            if (lua.GetField(2, "title") == LuaType.LUA_TSTRING)
                title = LuaText.Decode(lua.ToString(-1));
            lua.Pop(1);
        }
        else if (!lua.IsNoneOrNil(2))
        {
            return Fail(lua, "foundation.ui.open's options are a table, such as { title = \"Counter\" }");
        }

        InterfaceDocument document;
        try
        {
            document = InterfaceReader.Load($"{app.Path}/Contents/Resources/{path}");
        }
        catch (InterfaceException exception)
        {
            return Fail(lua, $"{path}, {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Fail(lua, $"{path} couldn't be read: {exception.Message}");
        }

        foreach (var skipped in document.Skipped)
            host.Log($"{app.Name}: {path}, {skipped}");

        new AppWindow(owner, host, title, document, path).PushTable(lua);
        return 1;
    }

    private static int Fail(ILuaState lua, string message)
    {
        // Pushed rather than passed to L_Error, which would treat the message as a format string.
        lua.PushString(LuaText.Encode(message));
        return lua.Error();
    }

    /// <summary>One open window, and the app's functions waiting to hear from it.</summary>
    private sealed class AppWindow
    {
        private readonly LuaOwner owner;
        private readonly AppWindows host;
        private readonly string path;
        private readonly DesktopWindow window;
        private readonly LuaOwner.Undo undo;
        private readonly string workingDirectory;
        private readonly Dictionary<string, int> handlers = new(StringComparer.Ordinal);
        private bool isClosed;

        public AppWindow(LuaOwner owner, AppWindows host, string title, InterfaceDocument document, string path)
        {
            this.owner = owner;
            this.host = host;
            this.path = path;
            workingDirectory = owner.Interpreter.WorkingDirectory ?? "/";
            window = new DesktopWindow(title, new InterfaceView(document, host.Typeface)) { Pressed = Report, Closed = Release };
            host.Add(owner, window);
            undo = owner.AddUndo(() => host.Windows.Close(window));
        }

        public void PushTable(ILuaState lua)
        {
            lua.NewTable();
            Add(lua, "on", On);
            Add(lua, "text", state =>
            {
                state.PushString(LuaText.Encode(window.View.TextOf(Labelled(state, "text"))));
                return 1;
            });
            Add(lua, "setText", state =>
            {
                var element = Labelled(state, "setText");
                window.View.SetText(element, LuaText.Decode(state.L_CheckString(3)));
                return 0;
            });
            Add(lua, "setChecked", state =>
            {
                window.View.SetChecked(Button(state, "setChecked"), Boolean(state, "setChecked"));
                return 0;
            });
            Add(lua, "setDisabled", state =>
            {
                window.View.SetDisabled(Button(state, "setDisabled"), Boolean(state, "setDisabled"));
                return 0;
            });

            // Closing twice is harmless, so it's the one thing a closed window still answers.
            lua.PushCSharpFunction(_ =>
            {
                host.Windows.Close(window);
                return 0;
            });
            lua.SetField(-2, "close");
        }

        private void Add(ILuaState lua, string name, Func<ILuaState, int> function)
        {
            lua.PushCSharpFunction(state =>
            {
                if (state.Type(1) != LuaType.LUA_TTABLE)
                    return Fail(state, $"use window:{name}(...), with a colon");
                return isClosed ? Fail(state, $"window:{name}: the window is closed") : function(state);
            });
            lua.SetField(-2, name);
        }

        private int On(ILuaState lua)
        {
            var name = Button(lua, "on").Name!;
            if (lua.Type(3) != LuaType.LUA_TFUNCTION)
                return Fail(lua, $"window:on needs a function for \"{name}\"");

            lua.PushValue(3);
            var reference = lua.L_Ref(LuaDef.LUA_REGISTRYINDEX);
            if (handlers.Remove(name, out var previous))
                lua.L_Unref(LuaDef.LUA_REGISTRYINDEX, previous);
            handlers[name] = reference;
            return 0;
        }

        private LabelledElement Labelled(ILuaState lua, string function) => Find<LabelledElement>(lua, function, "has no text");

        private ButtonElement Button(ILuaState lua, string function) => Find<ButtonElement>(lua, function, "isn't a button");

        private T Find<T>(ILuaState lua, string function, string otherwise)
            where T : InterfaceElement
        {
            var name = LuaText.Decode(lua.L_CheckString(2));
            var element = window.View.Document.Find(name);
            if (element is T found)
                return found;

            Fail(lua, $"window:{function}: " + (element is null
                ? $"there's nothing called \"{name}\" in {path}"
                : $"\"{name}\" in {path} {otherwise}"));
            throw new UnreachableException("Lua's own error should have been thrown.");
        }

        private static bool Boolean(ILuaState lua, string function)
        {
            if (lua.Type(3) != LuaType.LUA_TBOOLEAN)
                Fail(lua, $"window:{function} needs true or false");
            return lua.ToBoolean(3);
        }

        // An error in the app's code is reported on the output, and the desktop carries on.
        private void Report(string name)
        {
            if (isClosed || owner.IsDisposed || !handlers.TryGetValue(name, out var reference))
                return;

            owner.Call(reference, lua =>
            {
                lua.NewTable();
                lua.PushString(LuaText.Encode(name));
                lua.SetField(-2, "name");
                return 1;
            }, host.Output, workingDirectory, ScriptStop.After(AppWindows.HandlerLimit));
        }

        private void Release()
        {
            isClosed = true;
            host.Remove(owner, window);
            foreach (var reference in handlers.Values)
                owner.Interpreter.State.L_Unref(LuaDef.LUA_REGISTRYINDEX, reference);
            handlers.Clear();
            undo.Run();
        }
    }
}
