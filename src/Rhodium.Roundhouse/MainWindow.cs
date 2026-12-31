using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rhodium.Desktop.Shells;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Files;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Logging;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Menus;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.TitleBars;
using DocumentKind = Rhodium.Interface.Documents.DocumentKind;

namespace Rhodium.Roundhouse;

/// <summary>
/// Roundhouse's window, with an interface open or nothing. It passes what someone does in one pane to the open interface, and shows what comes
/// of it in all of them. What an interface is, and how it's saved, are the kit's.
/// </summary>
public sealed class MainWindow : Window
{
    /// <summary>How long typing has to pause before it's saved.</summary>
    private static readonly TimeSpan SavePause = TimeSpan.FromMilliseconds(800);

    /// <summary>How often the disk is looked at.</summary>
    private static readonly TimeSpan LookPause = TimeSpan.FromMilliseconds(500);

    /// <summary>How long after a save that didn't work it's tried again.</summary>
    private static readonly TimeSpan RetryPause = TimeSpan.FromSeconds(5);

    private readonly SystemFiles system;
    private readonly WindowParts parts;
    private readonly AppMenu menu;
    private readonly DispatcherTimer saving = new() { Interval = SavePause };
    private readonly DispatcherTimer looking = new() { Interval = LookPause };

    private readonly StrongText title = MessageWindow.TitleOf(Words.Of("roundhouse"));
    private readonly TextBlock titleHome = new();
    private readonly ScrollViewer canvasRoom;
    private readonly TextBlock size = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly PopupKey screens;
    private readonly ChoiceKeys zoom;
    private readonly ChoiceKeys shells;
    private readonly ChoiceKeys appearances;
    private readonly Control panes;
    private readonly Control nothingOpen;
    private readonly TextBlock status = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock line = new() { VerticalAlignment = VerticalAlignment.Center };

    private CanvasOptions options = new();
    private InterfaceCanvas? shown;

    // What someone chose, or null while it goes by the room there is.
    private bool? chosenFit;
    private string? canvasProblem;
    private string? notice;

    // Why the last thing asked for wasn't done.
    private string? refusal;
    private long lastTry;
    private bool isDrawingDue;

    // What the palette was last worked out for.
    private (InterfaceReading? Reading, int? Chosen) offered;
    private bool isClosingAnyway;

    public MainWindow(SystemFiles system, WindowParts parts)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(parts);
        (this.system, this.parts) = (system, parts);
        Title = Words.Of("roundhouse");
        (Width, Height, MinWidth, MinHeight) = (1180, 760, 960, 540);
        Icon = new WindowIcon(new Bitmap(AssetLoader.Open(new Uri("avares://Roundhouse/Assets/Roundhouse.png"))));
        menu = new AppMenu(MakeMenus());

        Undo = Keys.Make(Words.Of("undo"), () => OnUndo(undo: true));
        Redo = Keys.Make(Words.Of("redo"), () => OnUndo(undo: false));
        LiveryBar bar = new() { Title = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, titleHome } } };
        titleHome.Classes.Add("title");
        bar.AddStart(Keys.Join(Undo, Redo));

        screens = new PopupKey(Words.Of("screen"), chosen => Look(options with { Screen = CanvasOptions.Screens[chosen] }));
        (screens.Button.Height, screens.Button.FontSize) = (23, 12);
        zoom = new ChoiceKeys(chosen => Zoom(chosen == 0), Words.Of("fit"), Words.Of("fullSize"));
        shells = new ChoiceKeys(chosen => Look(options with { Shell = (ShellKind)chosen }), Words.Of("dock"), Words.Of("taskbar"));
        appearances = new ChoiceKeys(chosen => Look(options with { IsDark = chosen == 1 }), Words.Of("light"), Words.Of("dark"));

        canvasRoom = new ScrollViewer { Content = Canvas, Focusable = false };
        canvasRoom.SizeChanged += (_, _) => FitCanvas();
        panes = MakePanes();
        nothingOpen = MakeNothingOpen();
        Content = Assemble(bar);
        bar.Attach(this, parts.IsBarMerged);

        Canvas.Chose += element => Choose(element);
        Canvas.Stepped += Step;
        Canvas.SteppedOut += () => Choose(Open?.Reading is { } reading && Open.Chosen is { } chosen ? reading.Xml.Children[chosen].Parent : -1);
        Canvas.Deleted += Remove;
        Outline.Chose += element => Choose(element);
        Outline.Deleted += Remove;
        Inspector.Asked += (attribute, value) => Change((reading, chosen) => InterfaceEdit.Set(reading, chosen, attribute, value));
        Inspector.Held += Hold;
        Inspector.Moved += by => Change((reading, chosen) => InterfaceEdit.Move(reading, chosen, by));
        Inspector.Deleted += Remove;
        Palette.Added += item => Change((reading, chosen) => InterfaceEdit.Add(reading, chosen, item));
        Text.Typed += OnTyped;
        Text.CaretMoved += OnCaretMoved;
        saving.Tick += (_, _) => Save();
        looking.Tick += (_, _) => LookOutside();
        AddHandler(KeyDownEvent, OnKeys, RoutingStrategies.Tunnel);
        Activated += (_, _) =>
        {
            Classes.Remove("behind");
            LookOutside();
        };
        Deactivated += (_, _) =>
        {
            Classes.Add("behind");
            Save();
        };
        Refresh();
    }

    /// <summary>The interface that's open, or <see langword="null"/>.</summary>
    public OpenInterface? Open { get; private set; }

    internal InterfaceCanvasView Canvas { get; } = new();

    internal OutlinePane Outline { get; } = new();

    internal TextPane Text { get; } = new();

    internal InspectorPane Inspector { get; } = new();

    internal PalettePane Palette { get; } = new();

    internal Button Undo { get; }

    internal Button Redo { get; }

    internal AppMenu Commands => menu;

    /// <summary>What the status line says, or nothing.</summary>
    internal string Status => status.Text ?? "";

    internal string ShownTitle => title.Text + titleHome.Text;

    /// <summary>Opens an interface in place of the one that's open.</summary>
    /// <returns>Whether it did. If it couldn't, the status line says why.</returns>
    public async Task<bool> OpenAsync(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (!await CanLeaveAsync(Words.Of("openAnyway")))
            return false;

        OpenInterface opened;
        try
        {
            opened = OpenInterface.Open(path, system);
        }
        catch (OpenFileException exception)
        {
            RoundhouseLog.For("Files").Warn(exception, "{Path} couldn't be opened.", path);
            notice = exception.Message;
            Refresh();
            return false;
        }

        RoundhouseLog.For("Files").Info("Opened {Path}.", opened.File.Path);
        saving.Stop();
        Open = opened;
        (notice, refusal, chosenFit, canvasProblem) = (null, null, null, null);
        opened.File.Edited += edit =>
        {
            Text.Apply(edit);
            opened.ChooseAt(Text.Editor.CaretOffset);
        };
        Text.Load(opened.File.Text, opened is { Mistake: null, Reading: { } reading, Chosen: { } chosen } ? reading.SpanOf(chosen).Start + 1 : 0);
        Draw();
        Refresh();
        looking.Start();

        // There's nothing to focus until the pane has been laid out for the first time.
        Dispatcher.UIThread.Post(() => Text.Editor.TextArea.Focus(), DispatcherPriority.Loaded);
        return true;
    }

    /// <summary>Says that something went wrong which nothing expected, and carries on.</summary>
    public void Report(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        RoundhouseLog.For("Roundhouse").Error(exception, "Nothing caught this.");
        notice = Words.With("wentWrong", exception.Message);
        RefreshStatus();
    }

    public void ShowAbout() =>
        _ = new MessageWindow(Words.Of("about"), Words.With("aboutHeading", Program.Version.Number),
                Program.Version.IsModified ? Words.With("aboutDetailsModified", Program.Version.Commit) : Words.With("aboutDetails", Program.Version.Commit), null, parts)
            .ShowDialog(this);

    /// <summary>Puts what was typed on the disk.</summary>
    internal void Save()
    {
        saving.Stop();
        if (Open is not { } open || open.File.IsSaved)
            return;
        lastTry = Stopwatch.GetTimestamp();
        var before = open.File.SaveProblem;
        var asTyped = open.File.Text;
        if (!open.File.Save() && open.File.SaveProblem != before)
            RoundhouseLog.For("Files").Warn("{Path} couldn't be saved: {Problem}.", open.File.Path, open.File.SaveProblem);
        if (open.File.Text != asTyped)
            OnChangedOutside(open);
        else
            RefreshStatus();
    }

    /// <summary>Takes what changed on the disk.</summary>
    internal void LookOutside()
    {
        if (Open is not { } open)
            return;
        var change = open.File.LookOutside();
        if (change == OutsideChange.Changed)
            OnChangedOutside(open);
        else if (change != OutsideChange.None)
            RefreshStatus();

        if (open.Home.HasChanged())
        {
            open.Read();
            Draw();
            Refresh();
        }

        if (open.File.SaveProblem is not null && Stopwatch.GetElapsedTime(lastTry) >= RetryPause)
            Save();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnClosing(e);
        if (isClosingAnyway || e.Cancel)
            return;
        Inspector.Finish();
        Save();
        if (Open is null or { File.IsSaved: true })
            return;

        // There's no waiting for an answer in here, so it's closed again once there is one.
        e.Cancel = true;
        try
        {
            if (await CanLeaveAsync(Words.Of("closeAnyway")))
            {
                isClosingAnyway = true;
                Close();
            }
        }
        catch (InvalidOperationException exception)
        {
            Report(exception);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        saving.Stop();
        looking.Stop();
        base.OnClosed(e);
    }

    /// <summary>Whether what's open can be left. If it can't be saved, that's asked, with what would be lost.</summary>
    private async Task<bool> CanLeaveAsync(string action)
    {
        Inspector.Finish();
        Save();
        if (Open is null or { File.IsSaved: true })
            return true;
        MessageWindow question = new(Words.Of("roundhouse"), Words.With("unsavedHeading", Open.File.Name), Words.With("unsavedDetails", Open.File.SaveProblem ?? ""), action, parts);
        return await question.ShowDialog<bool>(this);
    }

    private async Task CloseFileAsync()
    {
        if (!await CanLeaveAsync(Words.Of("closeAnyway")))
            return;
        looking.Stop();
        (Open, notice, refusal, canvasProblem) = (null, null, null, null);
        Canvas.Show(null, null, options.IsDark);
        Refresh();
    }

    private async Task AskWhichAsync()
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Words.Of("openTitle"),
            FileTypeFilter = [new FilePickerFileType(Words.Of("interfaces")) { Patterns = ["*.uix"] }],
        });
        if (files is [var file, ..] && file.TryGetLocalPath() is { } path)
            await OpenAsync(path);
    }

    private void OnTyped(string text, int caret)
    {
        if (Open is not { } open)
            return;
        open.Type(text, caret, TimeSpan.FromMilliseconds(Environment.TickCount64));
        (notice, refusal) = (null, null);
        saving.Stop();
        saving.Start();
        DrawSoon();
        Refresh();
    }

    private void OnCaretMoved(int offset)
    {
        // While it's being typed in, the caret moves before the text has been read.
        if (Open is not { } open || open.File.Text.Length != Text.Editor.Document.TextLength)
            return;
        var before = open.Chosen;
        open.ChooseAt(offset);
        if (open.Chosen != before)
            Reveal();
    }

    private void OnUndo(bool undo)
    {
        // What's half typed in the inspector isn't a step yet.
        if (Open is not { } open || Inspector.PutBack())
            return;
        refusal = null;
        if (undo)
            open.File.Undo();
        else
            open.File.Redo();
        saving.Stop();
        saving.Start();
        Draw();
        Refresh();
    }

    private void OnChangedOutside(OpenInterface open)
    {
        RoundhouseLog.For("Files").Info("{Path} was changed outside Roundhouse.", open.File.Path);
        notice = Words.With("changedOutside", open.File.Name);
        Draw();
        Refresh();
    }

    /// <summary>Chooses an element from the canvas or the outline, and goes to it in the text.</summary>
    private void Choose(int element)
    {
        // What was typed belongs to the one that was chosen until now. If it's refused, that's still said.
        refusal = null;
        Inspector.Finish();
        if (Open is not { Mistake: null, Reading: { } reading } open || element < 0)
            return;
        open.Choose(element);
        Text.GoTo(reading.SpanOf(element).Start + 1);
        Reveal();
    }

    /// <summary>Makes an edit to what's chosen, as one step to undo.</summary>
    /// <param name="make">Works it out, or gives <see langword="null"/> when there's nothing to do.</param>
    /// <returns>Whether it was made. If it wasn't, the status line says why.</returns>
    private bool Change(Func<InterfaceReading, int, InterfaceEdit?> make)
    {
        if (Open is not { Mistake: null, Reading: { } reading, Chosen: { } chosen } open || make(reading, chosen) is not { } edit)
            return false;
        if (!open.Make(edit))
        {
            refusal = edit.Refusal;
            RefreshStatus();
            return false;
        }

        (notice, refusal) = (null, null);
        saving.Stop();
        saving.Start();
        Text.GoTo(open.Reading!.SpanOf(edit.Chosen).Start + 1);
        Reveal();
        return true;
    }

    private bool Hold(bool across, Hold hold) => Change((reading, chosen) =>
        shown?.MeasuresOf(chosen) is not { } place ? null
            : across ? InterfaceEdit.HoldAcross(reading, chosen, place, hold)
            : InterfaceEdit.HoldDown(reading, chosen, place, hold));

    private void Remove()
    {
        var isFromOutline = Outline.IsKeyboardFocusWithin;
        if (Change(InterfaceEdit.Remove) && isFromOutline)
            Outline.TakeKeyboard();
    }

    private void Step(int by)
    {
        if (Open is { Reading: { } reading } open)
            Choose(Math.Clamp((open.Chosen ?? 0) + by, 0, reading.Xml.Children.Count - 1));
    }

    // It may be on a pane that isn't showing, so the canvas is drawn again.
    private void Reveal()
    {
        Draw();
        Refresh();
        Canvas.RevealChosen();
    }

    private void Look(CanvasOptions changed)
    {
        options = changed;
        Draw();
        Refresh();
    }

    private void Zoom(bool isFit)
    {
        chosenFit = isFit;
        FitCanvas();
        Refresh();
    }

    // Once for everything typed before there's time to draw.
    private void DrawSoon()
    {
        if (isDrawingDue)
            return;
        isDrawingDue = true;
        Dispatcher.UIThread.Post(() =>
        {
            if (isDrawingDue)
                Draw();
            RefreshStatus();
        }, DispatcherPriority.Background);
    }

    private void Draw()
    {
        isDrawingDue = false;
        if (Open is not { } open)
            return;
        var (canvas, problem) = open.Draw(options);
        (shown, canvasProblem) = (canvas, problem);
        Canvas.Show(canvas, open.Chosen, options.IsDark);
        FitCanvas();
    }

    private void FitCanvas()
    {
        var isFit = chosenFit ?? !Canvas.FitsIn(canvasRoom.Bounds.Size);
        var bars = isFit ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        (canvasRoom.HorizontalScrollBarVisibility, canvasRoom.VerticalScrollBarVisibility) = (bars, bars);
        Canvas.IsFit = isFit;
        zoom.Chosen = isFit ? 0 : 1;

        // There's nothing to choose for a window with room to spare.
        zoom.Row.IsVisible = Open?.Reading?.Document.Window.Kind is { } kind && (kind != DocumentKind.Window || !Canvas.FitsIn(canvasRoom.Bounds.Size));
        menu.Refresh();
    }

    /// <summary>Brings everything but the canvas's picture up to date.</summary>
    private void Refresh()
    {
        var open = Open;
        (panes.IsVisible, nothingOpen.IsVisible) = (open is not null, open is null);
        ShowTitle(open);
        (Undo.IsEnabled, Redo.IsEnabled) = (open?.File.CanUndo == true, open?.File.CanRedo == true);
        Undo.IsVisible = Redo.IsVisible = open is not null;

        // A mistake turns things off where they are. Nothing goes away.
        var works = open is { Reading: not null, Mistake: null };
        Canvas.IsEnabled = Outline.List.IsEnabled = Inspector.IsEnabled = Palette.IsEnabled = works;
        Inspector.Show(open?.Reading, open?.Chosen, shown);
        OfferSoon();
        if (open?.Reading is { } reading)
        {
            Outline.Show(OutlineRow.For(reading), open.Chosen);
            if (works)
                Text.Colour(TextPiece.In(reading));
            var window = reading.Document.Window;
            var isWindow = window.Kind == DocumentKind.Window;
            size.Text = Words.With("size", $"{window.Width}", $"{window.Height}");
            size.IsVisible = isWindow;
            screens.Button.IsVisible = !isWindow;
        }
        else
        {
            Outline.Show([], null);
            size.IsVisible = screens.Button.IsVisible = false;
        }

        screens.Show([.. CanvasOptions.Screens.Select(NameOf)], CanvasOptions.Screens.ToList().IndexOf(options.Screen));
        (shells.Chosen, appearances.Chosen) = ((int)options.Shell, options.IsDark ? 1 : 0);
        MarkText(open);
        RefreshStatus();
        menu.Refresh();
    }

    // It tries everything in the palette on Rhodium's reader, so it waits until there's time, and is only done again when it has to be.
    private void OfferSoon() => Dispatcher.UIThread.Post(() =>
    {
        if (Open is not { Mistake: null, Reading: { } reading, Chosen: { } chosen } || offered == (reading, chosen))
            return;
        offered = (reading, chosen);
        Palette.Show(item => InterfaceEdit.Add(reading, chosen, item).Refusal);
        var stays = InterfaceEdit.Remove(reading, chosen).Refusal;
        Inspector.Delete.IsEnabled = stays is null;
        ToolTip.SetTip(Inspector.Delete, stays);
    }, DispatcherPriority.Background);

    private void MarkText(OpenInterface? open)
    {
        if (open?.Mistake is { } mistake)
        {
            Text.Mark((mistake.Line, mistake.Line, LineMark.Mistake));
        }
        else if (open is { Reading: { } reading, Chosen: { } chosen })
        {
            // The whole of its opening tag, which can be on several lines.
            var source = reading.Xml.Children[chosen].Source!;
            var document = Text.Editor.Document;
            var end = source.Attributes.Count > 0 ? source.Attributes[^1].Span.End : source.NameEnd;
            Text.Mark((document.GetLineByOffset(source.Span.Start).LineNumber, document.GetLineByOffset(end).LineNumber, LineMark.Chosen));
        }
        else
        {
            Text.Mark(null);
        }
    }

    private void RefreshStatus()
    {
        var (words, isWarning) = StatusOf(Open);
        status.Text = words;
        status.Classes.Set("warning", isWarning);
        ToolTip.SetTip(status, words.Length > 0 ? words : null);
        line.Text = Open is null ? "" : Words.With("line", $"{Text.Editor.TextArea.Caret.Line}");
    }

    // There's room for one thing, so it's the most serious.
    private (string Words, bool IsWarning) StatusOf(OpenInterface? open)
    {
        if (open is null)
            return (notice ?? "", true);
        var file = open.File;
        if (file is { SaveProblem: { } problem, IsSaved: false })
            return (Words.With("notSaved", file.Name, problem), true);
        if (file.Refusal is { } unreadable)
            return (Words.With("notReadable", file.Name, unreadable.TrimEnd('.')), true);
        if (open.Mistake is { } mistake)
            return (Words.With("mistake", $"{mistake.Line}", mistake.Reason), true);
        if (refusal is not null)
            return (refusal, true);
        if (notice is not null)
            return (notice, false);
        if (file.IsMissing)
            return (Words.With("deletedOutside", file.Name), true);
        if (canvasProblem is not null)
            return (canvasProblem, true);
        if (open.Reading?.Notes is [var note, ..] notes)
            return (notes.Count == 1 ? note : Words.With("andMore", note, $"{notes.Count - 1}"), false);
        return ("", false);
    }

    private void ShowTitle(OpenInterface? open)
    {
        title.Text = open?.File.Name ?? Words.Of("roundhouse");
        titleHome.Text = open?.Home.Project is null ? "" : Words.With("titleHome", open.Home.Owner.Name);
        Title = ShownTitle;
    }

    private static string NameOf((int Width, int Height) screen) => Words.With("size", $"{screen.Width}", $"{screen.Height}");

    private void OnKeys(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F6)
        {
            MovePane(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
            e.Handled = true;
        }
        else if (!parts.HasMenuBar && menu.Run(e))
        {
            // The computer's own menu bar has these when there is one.
            e.Handled = true;
        }
    }

    private void MovePane(int by)
    {
        if (Open is null)
            return;
        Control[] order = [Outline.List, Canvas, Text.Editor.TextArea, Inspector, Palette];
        var at = Array.FindIndex(order, pane => pane.IsKeyboardFocusWithin);
        for (var step = 1; step <= order.Length; step++)
        {
            var next = order[(((at < 0 ? -by : at) + (by * step)) % order.Length + order.Length) % order.Length];
            if (!next.IsEffectivelyEnabled)
                continue;
            if (next == Outline.List)
                Outline.TakeKeyboard();
            else if (next.Focusable)
                next.Focus(NavigationMethod.Tab);
            else if (!FocusFirstIn(next))
                continue;
            return;
        }
    }

    private static bool FocusFirstIn(Control pane) => pane.GetVisualDescendants().OfType<InputElement>()
        .FirstOrDefault(control => control is { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true })?.Focus(NavigationMethod.Tab) == true;

    private List<MenuGroup> MakeMenus()
    {
        var command = Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control;
        KeyGesture With(Key key, KeyModifiers more = KeyModifiers.None) => new(key, command | more);
        bool IsOpen() => Open is not null;

        // The same commands work in the text and in the inspector's fields.
        TextBox? Field() => FocusManager?.GetFocusedElement() as TextBox;
        bool IsTyping() => Open is not null && (Field() is not null || Text.Editor.TextArea.IsKeyboardFocusWithin);
        bool HasSelection() => IsTyping() && (Field() is { } field ? field.SelectionStart != field.SelectionEnd : Text.Editor.SelectionLength > 0);
        void Edit(Action<TextBox> inField, Action inText)
        {
            if (Field() is { } field)
                inField(field);
            else
                inText();
        }

        List<MenuEntry> file =
        [
            new MenuCommand(Words.Of("openMenu"), () => _ = AskWhichAsync(), With(Key.O)),
            new MenuCommand(Words.Of("close"), () => _ = CloseFileAsync(), With(Key.W), IsOpen),
        ];
        List<MenuGroup> menus =
        [
            new(Words.Of("file"), file),
            new(Words.Of("edit"),
            [
                new MenuCommand(Words.Of("undo"), () => OnUndo(undo: true), With(Key.Z), () => Open?.File.CanUndo == true),
                new MenuCommand(Words.Of("redo"), () => OnUndo(undo: false), With(Key.Z, KeyModifiers.Shift), () => Open?.File.CanRedo == true),
                new MenuSeparator(),
                new MenuCommand(Words.Of("cut"), () => Edit(field => field.Cut(), () => Text.Editor.Cut()), With(Key.X), HasSelection),
                new MenuCommand(Words.Of("copy"), () => Edit(field => field.Copy(), () => Text.Editor.Copy()), With(Key.C), HasSelection),
                new MenuCommand(Words.Of("paste"), () => Edit(field => field.Paste(), () => Text.Editor.Paste()), With(Key.V), IsTyping),
                new MenuCommand(Words.Of("delete"), Remove, null, () => !IsTyping() && Inspector.Delete is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }),
                new MenuCommand(Words.Of("selectAll"), () => Edit(field => field.SelectAll(), () => Text.Editor.SelectAll()), With(Key.A), IsTyping),
            ]),
            new(Words.Of("view"),
            [
                new MenuCommand(Words.Of("dock"), () => Look(options with { Shell = ShellKind.Dock }), null, IsOpen, () => options.Shell == ShellKind.Dock),
                new MenuCommand(Words.Of("taskbar"), () => Look(options with { Shell = ShellKind.Taskbar }), null, IsOpen, () => options.Shell == ShellKind.Taskbar),
                new MenuSeparator(),
                new MenuCommand(Words.Of("light"), () => Look(options with { IsDark = false }), null, IsOpen, () => !options.IsDark),
                new MenuCommand(Words.Of("dark"), () => Look(options with { IsDark = true }), null, IsOpen, () => options.IsDark),
                new MenuSeparator(),
                new MenuCommand(Words.Of("fit"), () => Zoom(isFit: true), With(Key.D9), IsOpen, () => Canvas.IsFit),
                new MenuCommand(Words.Of("fullSize"), () => Zoom(isFit: false), With(Key.D0), IsOpen, () => !Canvas.IsFit),
                new MenuSeparator(),
                .. CanvasOptions.Screens.Select(screen => new MenuCommand(NameOf(screen), () => Look(options with { Screen = screen }), null,
                    () => Open?.Reading is { } reading && reading.Document.Window.Kind != DocumentKind.Window, () => options.Screen == screen)),
            ]),
        ];
        if (!parts.HasMenuBar)
        {
            // macOS has these in the app's own menu.
            file.AddRange([new MenuSeparator(), new MenuCommand(Words.Of("quit"), Close, With(Key.Q))]);
            menus.Add(new(Words.Of("help"), [new MenuCommand(Words.Of("about"), ShowAbout)]));
        }

        return menus;
    }

    private DockPanel Assemble(LiveryBar bar)
    {
        DockPanel all = new();
        DockPanel.SetDock(bar, Dock.Top);
        all.Children.Add(bar);

        DockPanel inside = new();
        inside.Classes.Add("inside");
        if (parts.HasMenuBar)
        {
            NativeMenu.SetMenu(this, menu.MakeNative());
        }
        else
        {
            var row = menu.MakeRow();
            row.Height = 24;
            Border holder = Fill(new Border { Child = row, BorderThickness = new Thickness(0, 0, 0, 1) }, "Chrome");
            DockPanel.SetDock(holder, Dock.Top);
            inside.Children.Add(holder);
        }

        DockPanel.SetDock(line, Dock.Right);
        line.Classes.Add("header");
        status.Classes.Add("header");
        AutomationProperties.SetName(status, Words.Of("status"));
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        Border bottom = Fill(new Border
        {
            Height = 24,
            Padding = new Thickness(12, 0),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel { Children = { line, status } },
        }, "Chrome");
        DockPanel.SetDock(bottom, Dock.Bottom);
        inside.Children.AddRange([bottom, new Panel { Children = { panes, nothingOpen } }]);
        all.Children.Add(inside);
        return all;
    }

    // The palette is always all there when there's room, and the inspector scrolls over it.
    private Border MakeDesigner()
    {
        ScrollViewer palette = new() { Content = Palette, Focusable = false };
        Border below = Fill(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = palette }, "Chrome");
        Grid designer = new() { RowDefinitions = new RowDefinitions("*,Auto"), Children = { Inspector, below } };
        Grid.SetRow(below, 1);
        designer.SizeChanged += (_, size) => below.MaxHeight = Math.Max(80, size.NewSize.Height - 170);
        return Fill(new Border { BorderThickness = new Thickness(1, 0, 0, 0), Child = designer }, "Chrome");
    }

    private Grid MakePanes()
    {
        Border left = Fill(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = Outline }, "Sidebar");
        StackPanel looks = new() { Orientation = Orientation.Horizontal, Spacing = 8, Children = { shells.Row, appearances.Row } };
        DockPanel.SetDock(looks, Dock.Right);
        size.Classes.Add("header");
        Border strip = Fill(new Border
        {
            Height = 34,
            Padding = new Thickness(10, 0),
            BorderThickness = new Thickness(0, 1),
            Child = new DockPanel
            {
                Children = { looks, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { size, screens.Button, zoom.Row } } },
            },
        }, "Chrome");

        GridSplitter beside = Splitter(GridResizeDirection.Columns);
        GridSplitter between = Splitter(GridResizeDirection.Rows);
        Grid middle = new() { RowDefinitions = new RowDefinitions("*,Auto,250") };
        middle.RowDefinitions[0].MinHeight = 120;
        middle.RowDefinitions[2].MinHeight = 80;
        Grid.SetRow(strip, 1);
        Grid.SetRow(between, 1);
        Grid.SetRow(Text, 2);
        middle.Children.AddRange([canvasRoom, strip, Text, between]);

        Grid all = new() { ColumnDefinitions = new ColumnDefinitions("208,*,272") };
        all.ColumnDefinitions[0].MinWidth = 140;
        all.ColumnDefinitions[1].MinWidth = 460;
        var designer = MakeDesigner();
        Grid.SetColumn(middle, 1);
        Grid.SetColumn(designer, 2);
        all.Children.AddRange([left, middle, designer, beside]);
        return all;
    }

    // It's on the line between two panes, and takes no room.
    private static GridSplitter Splitter(GridResizeDirection direction)
    {
        var isColumns = direction == GridResizeDirection.Columns;
        GridSplitter splitter = new()
        {
            ResizeDirection = direction,
            Background = Brushes.Transparent,
            Focusable = false,
            HorizontalAlignment = isColumns ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            VerticalAlignment = isColumns ? VerticalAlignment.Stretch : VerticalAlignment.Bottom,
        };
        if (isColumns)
            splitter.Width = 5;
        else
            splitter.Height = 4;
        return splitter;
    }

    private Border MakeNothingOpen()
    {
        var key = Keys.Make(Words.Of("openMenu"), () => _ = AskWhichAsync());
        key.HorizontalAlignment = HorizontalAlignment.Center;
        return Fill(new Border { Child = key }, "Chrome");
    }

    private static Border Fill(Border border, string color)
    {
        border[!Border.BackgroundProperty] = new DynamicResourceExtension(color);
        border[!Border.BorderBrushProperty] = new DynamicResourceExtension("Line");
        return border;
    }
}
