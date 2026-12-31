using Avalonia.Controls;
using Avalonia.Input;
using Rhodium.Desktop.Shells;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Menus;
using Rhodium.Roundhouse.Panes;
using DocumentKind = Rhodium.Interface.Documents.DocumentKind;

namespace Rhodium.Roundhouse;

/// <summary>The window's menus.</summary>
public sealed partial class MainWindow
{
    private List<MenuGroup> MakeMenus(FileCommands commands)
    {
        List<MenuEntry> file =
        [
            commands.NewProject,
            new MenuCommand(Words.Of("newInterfaceMenu"), () => _ = NewInterfaceAsync(), FileCommands.With(Key.N), () => project.Project is not null),
            new MenuSeparator(),
            commands.OpenProject,
            commands.OpenInterface,
            new MenuSeparator(),
            new MenuCommand(Words.Of("close"), Close, FileCommands.With(Key.W)),
        ];
        List<MenuGroup> menus = [new(Words.Of("file"), file), new(Words.Of("edit"), MakeEditMenu()), new(Words.Of("view"), MakeViewMenu()), new(Words.Of("project"), MakeProjectMenu())];
        if (!parts.HasMenuBar)
        {
            // macOS has these in the app's own menu.
            file.Add(commands.Quit);
            menus.Add(new(Words.Of("help"), [commands.About]));
        }

        return menus;
    }

    private List<MenuEntry> MakeEditMenu()
    {
        // The same commands work in the text and in a form's fields.
        TextBox? Field() => FocusManager?.GetFocusedElement() as TextBox;
        bool IsTyping() => Field() is not null || Text.Editor.TextArea.IsKeyboardFocusWithin;
        bool HasSelection() => IsTyping() && (Field() is { } field ? field.SelectionStart != field.SelectionEnd : Text.Editor.SelectionLength > 0);
        void Edit(Action<TextBox> inField, Action inText)
        {
            if (Field() is { } field)
                inField(field);
            else
                inText();
        }

        return
        [
            new MenuCommand(Words.Of("undo"), () => OnUndo(undo: true), FileCommands.With(Key.Z), () => Current.File.CanUndo),
            new MenuCommand(Words.Of("redo"), () => OnUndo(undo: false), FileCommands.With(Key.Z, KeyModifiers.Shift), () => Current.File.CanRedo),
            new MenuSeparator(),
            new MenuCommand(Words.Of("cut"), () => Edit(field => field.Cut(), () => Text.Editor.Cut()), FileCommands.With(Key.X), HasSelection),
            new MenuCommand(Words.Of("copy"), () => Edit(field => field.Copy(), () => Text.Editor.Copy()), FileCommands.With(Key.C), HasSelection),
            new MenuCommand(Words.Of("paste"), () => Edit(field => field.Paste(), () => Text.Editor.Paste()), FileCommands.With(Key.V), IsTyping),
            new MenuCommand(Words.Of("delete"), Remove, null, () => !IsTyping() && Inspector.Delete is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }),
            new MenuCommand(Words.Of("selectAll"), () => Edit(field => field.SelectAll(), () => Text.Editor.SelectAll()), FileCommands.With(Key.A), IsTyping),
        ];
    }

    private List<MenuEntry> MakeProjectMenu() =>
    [
        new MenuCommand(Words.Of("test"), () => _ = TestAsync(), FileCommands.With(Key.T), () => !isTesting && !IsRunning && CanTest),
        new MenuCommand(Words.Of("run"), () => _ = RunAsync(), FileCommands.With(Key.R), () => !isTesting && !IsRunning && CanTest),
        new MenuCommand(Words.Of("stop"), () => _ = IsRunning ? RunAsync() : TestAsync(), FileCommands.With(Key.OemPeriod), () => isTesting || IsRunning),
    ];

    private List<MenuEntry> MakeViewMenu()
    {
        bool IsDrawn() => Open is not null;
        return
        [
            new MenuCommand(Words.Of("dock"), () => canvas.Look(canvas.Options with { Shell = ShellKind.Dock }), null, IsDrawn, () => canvas.Options.Shell == ShellKind.Dock),
            new MenuCommand(Words.Of("taskbar"), () => canvas.Look(canvas.Options with { Shell = ShellKind.Taskbar }), null, IsDrawn, () => canvas.Options.Shell == ShellKind.Taskbar),
            new MenuSeparator(),
            new MenuCommand(Words.Of("light"), () => canvas.Look(canvas.Options with { IsDark = false }), null, IsDrawn, () => !canvas.Options.IsDark),
            new MenuCommand(Words.Of("dark"), () => canvas.Look(canvas.Options with { IsDark = true }), null, IsDrawn, () => canvas.Options.IsDark),
            new MenuSeparator(),
            new MenuCommand(Words.Of("fit"), () => canvas.Zoom(isFit: true), FileCommands.With(Key.D9), IsDrawn, () => Canvas.IsFit),
            new MenuCommand(Words.Of("fullSize"), () => canvas.Zoom(isFit: false), FileCommands.With(Key.D0), IsDrawn, () => !Canvas.IsFit),
            new MenuSeparator(),
            new MenuCommand(Words.Of("nextPane"), () => MovePane(1), new KeyGesture(Key.F6)),
            new MenuCommand(Words.Of("previousPane"), () => MovePane(-1), new KeyGesture(Key.F6, KeyModifiers.Shift)),
            new MenuSeparator(),
            .. CanvasOptions.Screens.Select(screen => new MenuCommand(CanvasPane.NameOf(screen), () => canvas.Look(canvas.Options with { Screen = screen }), null,
                () => Open?.Reading is { } reading && reading.Document.Window.Kind != DocumentKind.Window, () => canvas.Options.Screen == screen)),
        ];
    }
}
