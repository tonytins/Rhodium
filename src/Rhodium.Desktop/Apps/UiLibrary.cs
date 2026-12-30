using Cosmos.Executable.Lua;
using Rhodium.Bundles;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Interface.Strings;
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
/// <para>What else a window can do is in <see cref="AppWindow"/>.</para>
/// <code>
/// foundation.notify("The download finished.")
/// foundation.ui.alert({ title = "Delete Notes?", text = "It can't be undone.", buttons = { "Delete", "Cancel" }, cancel = 2 },
///   function(button) if button == 1 then ... end end)
/// </code>
/// <para><c>foundation.ui.onShow(function(part) ... end)</c> hears when something opens the app at one of its parts, such as a page of
/// Settings. <c>foundation.ui.part</c> says which it was as the app starts, so that it needn't open anything else first.</para>
/// <para>With <c>field = "notes.txt"</c>, it also has a field that says that, and the function's second argument is what it
/// says in the end.</para>
/// <para>The document is a file in the app's <c>Contents/Resources</c>. The title is the app's name unless it's
/// given.</para>
/// <para>A name the document doesn't have, or a document that can't be read, is an error where it's used, so a typo shows at
/// once instead of quietly doing nothing.</para>
/// </remarks>
internal static class UiLibrary
{
    /// <param name="part">What the app was opened to show, or <see langword="null"/>.</param>
    public static void Open(LuaOwner owner, Bundle app, AppWindows host, string? part)
    {
        StringTables tables = new($"{app.Path}/Contents/Resources", host.StringsDirectory);
        var state = owner.Interpreter.State;
        FoundationLibrary.PushTable(state);
        state.NewTable();
        state.PushCSharpFunction(lua => OpenWindow(lua, owner, app, host, tables));
        state.SetField(-2, "open");
        state.PushCSharpFunction(lua => ShowAlert(lua, owner, host));
        state.SetField(-2, "alert");
        state.PushCSharpFunction(lua =>
        {
            if (lua.Type(1) != LuaType.LUA_TFUNCTION)
                return LuaArguments.Fail(lua, "foundation.ui.onShow needs a function");
            lua.PushValue(1);
            if (host.ListenForParts(owner, lua.L_Ref(LuaDef.LUA_REGISTRYINDEX)) is { } before)
                lua.L_Unref(LuaDef.LUA_REGISTRYINDEX, before);
            return 0;
        });
        state.SetField(-2, "onShow");
        if (part is not null)
        {
            state.PushString(LuaText.Encode(part));
            state.SetField(-2, "part");
        }

        state.SetField(-2, "ui");
        state.PushCSharpFunction(lua =>
        {
            var text = LuaText.Decode(lua.L_CheckString(1));
            if (string.IsNullOrWhiteSpace(text))
                return LuaArguments.Fail(lua, "foundation.notify needs something to say");
            host.Notify(owner, text);
            return 0;
        });
        state.SetField(-2, "notify");
        state.Pop(1);
    }

    private static int OpenWindow(ILuaState lua, LuaOwner owner, Bundle app, AppWindows host, StringTables tables)
    {
        var path = LuaText.Decode(lua.L_CheckString(1));
        if (!SystemDirectory.IsValidPath(path))
            return LuaArguments.Fail(lua, $"foundation.ui.open needs a file in Contents/Resources, such as \"main.uix\", not \"{path}\"");

        string? title = null;
        if (lua.Type(2) == LuaType.LUA_TTABLE)
        {
            if (lua.GetField(2, "title") == LuaType.LUA_TSTRING)
                title = LuaText.Decode(lua.ToString(-1));
            lua.Pop(1);
        }
        else if (!lua.IsNoneOrNil(2))
        {
            return LuaArguments.Fail(lua, "foundation.ui.open's options are a table, such as { title = \"Counter\" }");
        }

        InterfaceDocument document;
        var knownProblems = tables.Problems.Count;
        try
        {
            document = InterfaceReader.Load($"{app.Path}/Contents/Resources/{path}", tables.Find);
        }
        catch (InterfaceException exception)
        {
            return LuaArguments.Fail(lua, $"{path}, {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return LuaArguments.Fail(lua, $"{path} couldn't be read: {exception.Message}");
        }

        foreach (var skipped in document.Skipped)
            host.Log($"{app.Name}: {path}, {skipped}");
        foreach (var missing in document.MissingStrings)
            host.Log($"{app.Name}: {path}, there's no text for {missing}.");
        foreach (var problem in tables.Problems.Skip(knownProblems))
            host.Log($"{app.Name}: {problem}");

        if (document.Window.Kind is DocumentKind.Window or DocumentKind.Shell && host.IsFull(owner, alerts: false))
        {
            host.RefuseWindow(owner);
            return LuaArguments.Fail(lua, $"foundation.ui.open: {AppWindows.MostWindows} windows are open, which is the most an app can have");
        }

        if (document.Window.Kind == DocumentKind.Shell && host.IsAskedForDesktop(owner) && host.Windows.Desktop is not null)
            return LuaArguments.Fail(lua, $"{path}: {app.Name} has the desktop already, and there's only one");

        // One that lands on someone's work, and takes the keyboard, isn't an app's to spring on them.
        if (document.Window.Kind == DocumentKind.Drawer && !host.IsAnswering)
            return LuaArguments.Fail(lua, $"{path}: a <Drawer> only opens in answer to something someone did, such as pressing a button");
        if (document.Window.Kind == DocumentKind.StatusItem && host.HasStatusItem(owner))
            return LuaArguments.Fail(lua, $"{path}: {app.Name} already has a <StatusItem>, and an app has one");
        if (document.Window.Kind == DocumentKind.Panel)
        {
            // It's over every window, so it's for an app that's trusted with the system.
            if ((app.Needs & ScriptScopes.System) == 0)
                return LuaArguments.Fail(lua, FoundationLibrary.UndeclaredMessage("ui.open with a <Panel>", ScriptScopes.System));
            if (host.Windows.Panel is { } already)
                return LuaArguments.Fail(lua, $"{path}: {already.Title} already has the panel, and there's only one");
        }

        new AppWindow(owner, host, app, title ?? document.Window.Status?.Title ?? app.Name, document, path).PushTable(lua);
        return 1;
    }

    private static int ShowAlert(ILuaState lua, LuaOwner owner, AppWindows host)
    {
        if (host.IsFull(owner, alerts: true))
            return LuaArguments.Fail(lua, $"foundation.ui.alert: {AppWindows.MostWindows} alerts are open, which is the most an app can have");
        if (lua.Type(1) != LuaType.LUA_TTABLE)
            return LuaArguments.Fail(lua, "foundation.ui.alert needs a table, such as { title = \"Delete Notes?\" }");
        if (!lua.IsNoneOrNil(2) && lua.Type(2) != LuaType.LUA_TFUNCTION)
            return LuaArguments.Fail(lua, "foundation.ui.alert's second argument is the function to call with the answer");

        var title = Field(lua, "title");
        if (string.IsNullOrWhiteSpace(title))
            return LuaArguments.Fail(lua, "foundation.ui.alert needs a title");

        var buttons = Buttons(lua);
        if (buttons.Count > Dialogs.MostButtons)
            return LuaArguments.Fail(lua, $"foundation.ui.alert can have {Dialogs.MostButtons} buttons");
        if (buttons.Count == 0)
            buttons.Add(host.Dialogs.Text["ok"]);

        // With a choice to make, a guess at the harmless one could be wrong.
        var cancel = 1;
        var given = lua.GetField(1, "cancel");
        if (given == LuaType.LUA_TNUMBER)
            cancel = lua.ToInteger(-1) is >= 1 and var number && number <= buttons.Count ? (int)number : 0;
        else if (given != LuaType.LUA_TNIL || buttons.Count > 1)
            cancel = 0;
        lua.Pop(1);
        if (cancel == 0)
            return LuaArguments.Fail(lua, "foundation.ui.alert needs cancel, the number of the button Escape presses");

        int? reference = null;
        if (lua.Type(2) == LuaType.LUA_TFUNCTION)
        {
            lua.PushValue(2);
            reference = lua.L_Ref(LuaDef.LUA_REGISTRYINDEX);
        }

        var directory = owner.Interpreter.WorkingDirectory ?? "/";
        var isEnding = false;
        DesktopWindow? window = null;
        LuaOwner.Undo? undo = null;
        window = host.Dialogs.ShowAlert(host.Shown(owner), title, Field(lua, "text") ?? "", buttons, cancel - 1, (answer, typed) =>
        {
            host.Remove(owner, window!);

            // When its app is ending, nobody answered.
            if (isEnding)
                return;
            undo!.Run();
            if (reference is not { } function)
                return;

            host.IsAnswering = true;
            owner.Call(function, state =>
            {
                state.PushInteger(answer + 1);
                if (typed is null)
                    return 1;
                state.PushString(LuaText.Encode(typed));
                return 2;
            }, host.Output, directory, ScriptStop.After(AppWindows.HandlerLimit));
            host.IsAnswering = false;
            if (!owner.IsDisposed)
                owner.Interpreter.State.L_Unref(LuaDef.LUA_REGISTRYINDEX, function);
        }, Field(lua, "field"));
        undo = owner.AddUndo(() =>
        {
            isEnding = true;
            host.Windows.Close(window);
        });
        host.Add(owner, window);
        return 0;
    }

    // The words in one of an alert's fields, or null when it hasn't any.
    private static string? Field(ILuaState lua, string name)
    {
        var type = lua.GetField(1, name);
        var words = type is LuaType.LUA_TSTRING or LuaType.LUA_TNUMBER ? LuaText.Decode(lua.ToString(-1)) : null;
        lua.Pop(1);
        if (words is null && type != LuaType.LUA_TNIL)
            LuaArguments.Fail(lua, $"foundation.ui.alert's {name} has to be text");
        return words;
    }

    private static List<string> Buttons(ILuaState lua)
    {
        List<string> buttons = [];
        var type = lua.GetField(1, "buttons");
        if (type != LuaType.LUA_TNIL && type != LuaType.LUA_TTABLE)
            LuaArguments.Fail(lua, "foundation.ui.alert's buttons are a table, such as { \"Cancel\", \"Open\" }");

        // One past the most is enough to know there are too many.
        for (var index = 1; type == LuaType.LUA_TTABLE && index <= Dialogs.MostButtons + 1; index++)
        {
            var kind = lua.RawGetI(-1, index);
            var label = kind == LuaType.LUA_TSTRING ? LuaText.Decode(lua.ToString(-1)) : null;
            lua.Pop(1);
            if (kind == LuaType.LUA_TNIL)
                break;
            if (string.IsNullOrWhiteSpace(label))
                LuaArguments.Fail(lua, "foundation.ui.alert's buttons have to be text");
            buttons.Add(label!);
        }

        lua.Pop(1);
        return buttons;
    }
}
