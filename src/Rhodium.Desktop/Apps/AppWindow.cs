using System.Diagnostics;
using Cosmos.Executable.Lua;
using Rhodium.Bundles;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>An app's open window as its Lua code has it, and the app's functions waiting to hear from it.</summary>
/// <remarks>
/// <code>
/// window:on("files", function(event) if event.kind == "opened" then open(event.index) end end)
/// window:setItems("files", { "One", { text = "Two", name = "two", detail = "4 KB", icon = "two.png" } })
/// window:setChosen("files", 1)
/// window:setValue("volume", 0.5)
/// window:setChecked("motion", true)            -- a checkbox, a button, or a menu item
/// window:checked("motion")
/// window:draw("chart", { { x = 0, y = 10, width = 20, height = 30, color = "accent" } })
/// window:focus("search")
/// window:append("log", { { text = "ls: ", role = "warning" }, { text = "there's no folder there\n" } })
/// window:clear("log")
/// window:fits("icons")                         -- how many a grid that flows down has room for
/// window:setTitle("Sheep")
/// window:isInFront()                           -- whether it has the keyboard
/// window:onClose(function() return false end)   -- stays open
/// </code>
/// </remarks>
internal sealed class AppWindow
{
    /// <summary>The most a list or a grid can be given, and the most shapes a region can.</summary>
    public const int MostThings = 10_000;

    private readonly LuaOwner owner;
    private readonly AppWindows host;
    private readonly Bundle app;
    private readonly string path;
    private readonly DesktopWindow window;
    private readonly LuaOwner.Undo undo;
    private readonly string workingDirectory;
    private readonly Dictionary<string, int> handlers = new(StringComparer.Ordinal);
    private int? closing;
    private bool isClosed;

    /// <param name="path">The document's file, for errors to name.</param>
    public AppWindow(LuaOwner owner, AppWindows host, Bundle app, string title, InterfaceDocument document, string path)
    {
        this.owner = owner;
        this.host = host;
        this.app = app;
        this.path = path;
        workingDirectory = owner.Interpreter.WorkingDirectory ?? "/";
        window = new DesktopWindow(title, new InterfaceView(document, host.Typeface, LoadPicture))
        {
            App = host.Shown(owner),
            Reported = Report,
            Closing = MayClose,
            Closed = Release,
        };
        host.Add(owner, window);
        undo = owner.AddUndo(() => host.Windows.Close(window));
    }

    private InterfaceView View => window.View;

    public void PushTable(ILuaState lua)
    {
        lua.NewTable();
        Add(lua, "on", On);
        Add(lua, "focus", (_, call) =>
        {
            var element = Find<InterfaceElement>(call);
            if (!CanUse(element) || element is ProgressBarElement or RegionElement or ShelfElement)
                return call.Fail($"can't give \"{element.Name}\" the keyboard");
            View.Focus(element);
            return 0;
        });

        Add(lua, "text", (state, call) => Push(state, View.TextOf(Find<LabelledElement>(call, "has no text"))));
        Add(lua, "setText", (_, call) =>
        {
            View.SetText(Find<LabelledElement>(call, "has no text"), call.Text(3));
            return 0;
        });

        Add(lua, "append", Append);
        Add(lua, "clear", (_, call) =>
        {
            View.ClearOutput(FindOutput(call));
            return 0;
        });

        Add(lua, "setTitle", (_, call) =>
        {
            host.Windows.Rename(window, call.Text(2));
            return 0;
        });
        Add(lua, "isInFront", (state, _) =>
        {
            state.PushBoolean(host.Windows.Front == window);
            return 1;
        });
        Add(lua, "onClose", (state, call) =>
        {
            if (state.Type(2) != LuaType.LUA_TFUNCTION)
                return call.Fail("needs a function");
            state.PushValue(2);
            var reference = state.L_Ref(LuaDef.LUA_REGISTRYINDEX);
            if (closing is { } previous)
                state.L_Unref(LuaDef.LUA_REGISTRYINDEX, previous);
            closing = reference;
            return 0;
        });

        Add(lua, "checked", (state, call) =>
        {
            state.PushBoolean(MenuEntry(call) is MenuItem item ? View.IsMenuChecked(item.Name)
                : View.Document.Find(call.Text(2)) is CheckboxElement checkbox ? View.IsChecked(checkbox)
                : View.IsChecked(Find<ButtonElement>(call, "isn't a checkbox, a button, or a menu item")));
            return 1;
        });
        Add(lua, "setChecked", (_, call) =>
        {
            var value = call.Boolean(3);
            if (MenuEntry(call) is MenuItem item)
                View.SetMenuChecked(item.Name, value);
            else if (View.Document.Find(call.Text(2)) is CheckboxElement checkbox)
                View.SetChecked(checkbox, value);
            else if (Find<ButtonElement>(call, "isn't a checkbox, a button, or a menu item") is var button
                && (value || button.Pane is null || !View.IsChecked(button)))
                View.SetChecked(button, value);
            else
                call.Fail($"can't uncheck \"{button.Name}\", since its pane shows. Check another");
            return 0;
        });
        Add(lua, "setDisabled", (_, call) =>
        {
            var value = call.Boolean(3);
            if (MenuEntry(call) is not null)
                View.SetMenuDisabled(call.Text(2), value);
            else if (Find<InterfaceElement>(call) is var element && CanUse(element) && element is not ShelfElement)
                View.SetDisabled(element, value);
            else
                call.Fail($"can't turn off \"{element.Name}\" in {path}");
            return 0;
        });

        Add(lua, "items", PushItems);
        Add(lua, "setItems", SetItems);
        Add(lua, "chosen", (state, call) =>
        {
            var list = FindItems(call);
            if (View.ChosenIn(list) is not { } index)
                return 0;
            state.PushInteger(index + 1);
            PushOrNil(state, View.ItemsOf(list)[index].Name);
            return 2;
        });
        Add(lua, "setChosen", SetChosen);

        Add(lua, "value", (state, call) =>
        {
            state.PushNumber(View.ValueOf(Find<RangeElement>(call, "has no value")));
            return 1;
        });
        Add(lua, "setValue", (_, call) =>
        {
            View.SetValue(Find<RangeElement>(call, "has no value"), call.Number(3));
            return 0;
        });

        Add(lua, "draw", Draw);
        Add(lua, "size", (state, call) =>
        {
            var (width, height) = View.SizeOf(Find<RegionElement>(call, "isn't a region"));
            state.PushInteger(width);
            state.PushInteger(height);
            return 2;
        });

        Add(lua, "fits", (state, call) =>
        {
            const string Otherwise = "isn't a grid with flow=\"down\"";
            var grid = Find<GridElement>(call, Otherwise);
            if (!grid.FlowsDown)
                return call.Fail($"can't use \"{grid.Name}\" in {path}, which {Otherwise}");
            state.PushInteger(View.FitsIn(grid));
            return 1;
        });

        // Closing twice is harmless, so it's the one thing a closed window still answers.
        lua.PushCSharpFunction(_ =>
        {
            host.Windows.Close(window);
            return 0;
        });
        lua.SetField(-2, "close");
    }

    private void Add(ILuaState lua, string name, Func<ILuaState, LuaArguments, int> function)
    {
        lua.PushCSharpFunction(state =>
        {
            if (state.Type(1) != LuaType.LUA_TTABLE)
                return LuaArguments.Fail(state, $"use window:{name}(...), with a colon");
            LuaArguments call = new(state, $"window:{name}");
            return isClosed ? LuaArguments.Fail(state, $"window:{name}: the window is closed") : function(state, call);
        });
        lua.SetField(-2, name);
    }

    private int On(ILuaState lua, LuaArguments call)
    {
        // A status item that opens nothing is a button itself.
        var isItem = View.Document.Window.Status?.Name == call.Text(2);
        var name = isItem ? call.Text(2) : MenuEntry(call) is MenuItem item ? item.Name : Find<InterfaceElement>(call).Name!;
        if (!isItem && MenuEntry(call) is null && (!CanUse(View.Document.Find(name)!) || View.Document.Find(name) is ProgressBarElement))
            return call.Fail($"never hears from \"{name}\" in {path}");
        if (lua.Type(3) != LuaType.LUA_TFUNCTION)
            return call.Fail($"needs a function for \"{name}\"");

        lua.PushValue(3);
        var reference = lua.L_Ref(LuaDef.LUA_REGISTRYINDEX);
        if (handlers.Remove(name, out var previous))
            lua.L_Unref(LuaDef.LUA_REGISTRYINDEX, previous);
        handlers[name] = reference;
        return 0;
    }

    // Text with a role for all of it, or a table of parts that each have their own.
    private int Append(ILuaState lua, LuaArguments call)
    {
        var area = FindOutput(call);
        List<(string, ColorRole?)> parts = [];
        if (lua.Type(3) == LuaType.LUA_TTABLE)
        {
            call.Each(3, MostThings, "parts", index =>
            {
                if (lua.Type(-1) != LuaType.LUA_TTABLE || call.TextField("text") is not { } text)
                    call.Fail($"needs part {index} to be a table with text in it");
                else
                    parts.Add((text, Role(call.TextField("role"))));
            });
        }
        else
        {
            parts.Add((call.Text(3), Role(lua.IsNoneOrNil(4) ? null : call.Text(4))));
        }

        View.Append(area, parts);
        return 0;

        ColorRole? Role(string? name)
        {
            if (name is null)
                return null;
            var role = ColorValue.Parse(name)?.Role;
            if (role is null)
                call.Fail($"doesn't know the role \"{name}\"");
            return role;
        }
    }

    private TextAreaElement FindOutput(LuaArguments call)
    {
        const string Otherwise = "isn't an area with output=\"true\"";
        var area = Find<TextAreaElement>(call, Otherwise);
        if (!area.ShowsOutput)
            call.Fail($"can't use \"{area.Name}\" in {path}, which {Otherwise}");
        return area;
    }

    private int PushItems(ILuaState lua, LuaArguments call)
    {
        var items = View.ItemsOf(FindItems(call));
        lua.NewTable();
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            lua.NewTable();
            SetField("text", item.Text);
            SetField("name", item.Name);
            SetField("detail", item.Detail);
            SetField("icon", item.Icon);
            SetField("color", item.Color?.ToString());
            lua.RawSetI(-2, index + 1);
        }

        return 1;

        void SetField(string name, string? value)
        {
            PushOrNil(lua, value);
            lua.SetField(-2, name);
        }
    }

    private int SetItems(ILuaState lua, LuaArguments call)
    {
        if (View.Document.Find(call.Text(2)) is ShelfElement shelf)
            return SetShelfItems(lua, call, shelf);

        var list = FindItems(call);
        List<InterfaceItem> items = [];
        HashSet<string> names = new(StringComparer.Ordinal);
        call.Each(3, MostThings, "items", index =>
        {
            var type = lua.Type(-1);
            var text = type == LuaType.LUA_TTABLE ? call.TextField("text")
                : type is LuaType.LUA_TSTRING ? LuaText.Decode(lua.ToString(-1)) : null;
            if (string.IsNullOrEmpty(text))
                call.Fail($"needs item {index} to be text, or a table with text in it");
            if (type != LuaType.LUA_TTABLE)
            {
                items.Add(new InterfaceItem(null, text!));
                return;
            }

            var name = call.TextField("name");
            if (name is not null && !names.Add(name))
                call.Fail($"has more than one item called \"{name}\"");
            var colorName = call.TextField("color");
            var color = colorName is null ? null : ColorValue.Parse(colorName);
            if (colorName is not null && color is null)
                call.Fail($"doesn't know the colour \"{colorName}\"");
            items.Add(new InterfaceItem(name, text!, call.TextField("detail") ?? "", Icon(call)) { Color = color });
        });
        if (list is SwatchesElement && items.Exists(item => item.Color is null))
            return call.Fail($"needs a color for everything in \"{list.Name}\"");

        if (list is TabsElement)
            return call.Fail($"can't replace what's in \"{list.Name}\", since its tabs are in the document");
        if (View.ItemsOf(list).Any(item => item.Pane is not null))
            return call.Fail($"can't replace what's in \"{list.Name}\", since it chooses the pane");
        View.SetItems(list, items);
        return 0;
    }

    private int SetShelfItems(ILuaState lua, LuaArguments call, ShelfElement shelf)
    {
        List<ShelfItem> items = [];
        call.Each(3, MostThings, "items", index =>
        {
            if (lua.Type(-1) != LuaType.LUA_TTABLE || call.TextField("text") is not { Length: > 0 } text)
                call.Fail($"needs item {index} to be a table with text in it");
            else
                items.Add(new ShelfItem(call.TextField("name"), text, Icon(call))
                {
                    IsOpen = call.FlagField("open"),
                    IsWindow = call.FlagField("window"),
                    IsFront = call.FlagField("front"),
                    IsMinimized = call.FlagField("minimized"),
                    Group = call.TextField("group"),
                });
        });
        View.SetItems(shelf, items);
        return 0;
    }

    private string? Icon(LuaArguments call)
    {
        var icon = call.TextField("icon");
        if (icon is not null && !SystemDirectory.IsValidPath(icon) && !IsElsewhere(icon))
            call.Fail($"needs icons in Contents/Resources, such as \"folder.png\", or, with the files scope, a full path, not \"{icon}\"");
        return icon;
    }

    // Goes by the item's place, or by its name. Without either, nothing is chosen.
    private int SetChosen(ILuaState lua, LuaArguments call)
    {
        var list = FindItems(call);
        var items = View.ItemsOf(list);
        int? index = null;
        if (lua.Type(3) == LuaType.LUA_TSTRING)
        {
            var name = call.Text(3);
            index = items.ToList().FindIndex(item => item.Name == name);
            if (index < 0)
                return call.Fail($"found no item called \"{name}\" in \"{list.Name}\"");
        }
        else if (!lua.IsNoneOrNil(3))
        {
            var number = call.Number(3);
            if (number != Math.Floor(number) || number < 1 || number > items.Count)
                return call.Fail($"found no item {number} in \"{list.Name}\", which has {items.Count}");
            index = (int)number - 1;
        }
        else if (items.Any(item => item.Pane is not null))
        {
            return call.Fail($"needs an item, since \"{list.Name}\" chooses the pane");
        }
        else if (list is PopupElement or TabsElement && items.Count > 0)
        {
            return call.Fail($"needs an item, since \"{list.Name}\" is {(list is PopupElement ? "a popup" : "a row of tabs")}, and one always has something chosen");
        }

        View.SetChosen(list, index);
        return 0;
    }

    private int Draw(ILuaState lua, LuaArguments call)
    {
        var region = Find<RegionElement>(call, "isn't a region");
        List<RegionShape> shapes = [];
        call.Each(3, MostThings, "shapes", index =>
        {
            if (lua.Type(-1) != LuaType.LUA_TTABLE)
                call.Fail($"needs shape {index} to be a table");

            Rect place = new(call.PixelsField("x"), call.PixelsField("y"), call.PixelsField("width"), call.PixelsField("height"));
            if (place.Width < 0 || place.Height < 0)
                call.Fail($"needs shape {index} to have a size of 0 or more");
            var picture = call.TextField("picture");
            if (picture is not null && !SystemDirectory.IsValidPath(picture))
                call.Fail($"needs pictures in Contents/Resources, such as \"map.png\", not \"{picture}\"");

            var colorName = call.TextField("color") ?? "text";
            var color = ColorValue.Parse(colorName);
            if (color is null)
                call.Fail($"doesn't know the colour \"{colorName}\"");
            var sizeName = call.TextField("size") ?? "body";
            var size = SizeValue.Parse(sizeName);
            if (size is null)
                call.Fail($"doesn't know the size \"{sizeName}\"");
            shapes.Add(new RegionShape(place, color!.Value)
            {
                Corners = Math.Max(0, call.PixelsField("corners")),
                Text = call.TextField("text"),
                Size = size,
                Picture = picture is null ? null : View.FindPicture(picture),
            });
        });
        View.Draw(region, shapes);
        return 0;
    }

    // A menu item, or a submenu, with the name it was given.
    private MenuEntry? MenuEntry(LuaArguments call) => View.Document.FindMenuEntry(call.Text(2));

    private ChoiceElement FindItems(LuaArguments call) => Find<ChoiceElement>(call, "isn't a list, a grid, a popup, swatches, or tabs");

    private T Find<T>(LuaArguments call, string otherwise = "isn't a control")
        where T : InterfaceElement
    {
        var name = call.Text(2);
        var element = View.Document.Find(name);
        if (element is T found)
            return found;

        call.Fail(element is null && View.Document.FindMenuEntry(name) is null
            ? $"found nothing called \"{name}\" in {path}"
            : $"can't use \"{name}\" in {path}, which {otherwise}");
        throw new UnreachableException("Lua's own error should have been thrown.");
    }

    // Words and stacks are only looked at.
    private static bool CanUse(InterfaceElement element) => element is not (TextElement or StackElement or PaneElement or FormElement or RowElement
        or ScrollElement or TabElement);

    // A full path reaches past the app's own files, so it takes the scope that lets it read them.
    private bool IsElsewhere(string icon) => icon.StartsWith('/') && (app.Needs & ScriptScopes.Files) != 0;

    private Picture? LoadPicture(string icon)
    {
        if (IsElsewhere(icon))
        {
            try
            {
                return host.LoadPicture?.Invoke(FileRoot.Host(host.Root, ShellPaths.Resolve("/", icon)));
            }
            catch (UnauthorizedAccessException exception)
            {
                host.Log($"{app.Name}: {path}, {exception.Message}");
                return null;
            }
        }

        if (SystemDirectory.IsValidPath(icon))
            return host.LoadPicture?.Invoke($"{app.Path}/Contents/Resources/{icon}");
        host.Log($"{app.Name}: {path}, the icon {icon} isn't in Contents/Resources.");
        return null;
    }

    private static int Push(ILuaState lua, string text)
    {
        lua.PushString(LuaText.Encode(text));
        return 1;
    }

    private static void PushOrNil(ILuaState lua, string? text)
    {
        if (text is null)
            lua.PushNil();
        else
            Push(lua, text);
    }

    // An error in the app's code is reported on the output, and the desktop carries on.
    private void Report(ViewEvent happened)
    {
        if (isClosed || owner.IsDisposed || !handlers.TryGetValue(happened.Name, out var reference))
            return;

        // A region changes size without anyone touching it.
        host.IsAnswering = happened.Kind != ViewEventKind.Resized;
        owner.Call(reference, lua =>
        {
            PushEvent(lua, happened);
            return 1;
        }, host.Output, workingDirectory, ScriptStop.After(AppWindows.HandlerLimit));
        host.IsAnswering = false;
    }

    // One that fails doesn't keep its window open, or a mistake would leave no way to close it.
    private bool MayClose() =>
        closing is not { } reference || owner.IsDisposed
        || owner.Ask(reference, host.Output, workingDirectory, ScriptStop.After(AppWindows.HandlerLimit)) != false;

    private static void PushEvent(ILuaState lua, ViewEvent happened)
    {
        lua.NewTable();
        Push(lua, happened.Name);
        lua.SetField(-2, "name");
        Push(lua, KindName(happened.Kind));
        lua.SetField(-2, "kind");
        PushOrNil(lua, happened.Text);
        lua.SetField(-2, "text");
        PushOrNil(lua, happened.Key);
        lua.SetField(-2, "key");
        PushOrNil(lua, happened.Item);
        lua.SetField(-2, "item");
        if (happened.Value is { } value)
        {
            lua.PushNumber(value);
            lua.SetField(-2, "value");
        }

        if (happened.IsChecked is { } isChecked)
        {
            lua.PushBoolean(isChecked);
            lua.SetField(-2, "checked");
        }

        SetWhole("index", happened.Index + 1);
        SetWhole("x", happened.Point?.X);
        SetWhole("y", happened.Point?.Y);
        SetWhole("width", happened.Size?.Width);
        SetWhole("height", happened.Size?.Height);

        void SetWhole(string name, int? number)
        {
            if (number is not { } known)
                return;
            lua.PushInteger(known);
            lua.SetField(-2, name);
        }
    }

    private static string KindName(ViewEventKind kind) => kind switch
    {
        ViewEventKind.Pressed => "pressed",
        ViewEventKind.Changed => "changed",
        ViewEventKind.Submitted => "submitted",
        ViewEventKind.Key => "key",
        ViewEventKind.Pasted => "pasted",
        ViewEventKind.Settled => "settled",
        ViewEventKind.Chosen => "chosen",
        ViewEventKind.Opened => "opened",
        ViewEventKind.Moved => "moved",
        ViewEventKind.Released => "released",
        ViewEventKind.Resized => "resized",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "There's no such kind."),
    };

    private void Release()
    {
        isClosed = true;
        host.Remove(owner, window);
        foreach (var reference in handlers.Values)
            owner.Interpreter.State.L_Unref(LuaDef.LUA_REGISTRYINDEX, reference);
        handlers.Clear();
        if (closing is { } asked)
            owner.Interpreter.State.L_Unref(LuaDef.LUA_REGISTRYINDEX, asked);
        undo.Run();
    }
}
