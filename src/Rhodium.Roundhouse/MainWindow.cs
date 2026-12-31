using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Files;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Logging;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Menus;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Running;
using Rhodium.Roundhouse.TitleBars;

namespace Rhodium.Roundhouse;

/// <summary>
/// The window with something open: a project, or an interface by itself. It passes what someone does in one pane to the file that's shown, and shows
/// what comes of it in all of them. What a file is, and how it's saved, are the kit's. Which panes there are goes by the file.
/// </summary>
public sealed partial class MainWindow : Window
{
    /// <summary>How long typing has to pause before it's saved.</summary>
    private static readonly TimeSpan SavePause = TimeSpan.FromMilliseconds(800);

    /// <summary>How often the disk is looked at.</summary>
    private static readonly TimeSpan LookPause = TimeSpan.FromMilliseconds(500);

    /// <summary>How long after a save that didn't work it's tried again.</summary>
    private static readonly TimeSpan RetryPause = TimeSpan.FromSeconds(5);

    private readonly WindowParts parts;
    private readonly AppMenu menu;
    private readonly DispatcherTimer saving = new() { Interval = SavePause };
    private readonly DispatcherTimer looking = new() { Interval = LookPause };

    private readonly StrongText title = SmallWindow.TitleOf("");
    private readonly TextBlock titleHome = new();
    private readonly CanvasPane canvas = new();
    private readonly DesignerPane designer = new();
    private readonly EditorLayout layout;
    private readonly TextBlock status = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock line = new() { VerticalAlignment = VerticalAlignment.Center };

    private OpenProject project;

    // The files whose changes the text follows, and where each was left.
    private readonly Dictionary<OpenDocument, int> carets = [];
    private string? notice;

    // Why the last thing asked for wasn't done.
    private string? refusal;
    private long lastTry;
    private bool isClosingAnyway;

    internal MainWindow(OpenProject project, FileCommands commands, RhodiumPlace rhodium, WindowParts parts)
    {
        (this.project, this.parts) = (project, parts);
        (Width, Height, MinWidth, MinHeight) = (1180, 760, 960, 540);
        Icon = new WindowIcon(new Bitmap(AssetLoader.Open(new Uri("avares://Roundhouse/Assets/Roundhouse.png"))));
        menu = new AppMenu(MakeMenus(commands));

        Undo = Keys.Make(Words.Of("undo"), () => OnUndo(undo: true));
        Redo = Keys.Make(Words.Of("redo"), () => OnUndo(undo: false));
        LiveryBar bar = new() { Title = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, titleHome } } };
        titleHome.Classes.Add("title");
        bar.AddStart(Keys.Join(Undo, Redo));
        Test = Keys.Make(Words.Of("test"), () => _ = TestAsync());
        Test.MinWidth = 58;
        bar.AddEnd(Test);
        Run = Keys.Make(Words.Of("run"), () => _ = RunAsync());
        Run.MinWidth = 58;
        bar.AddEnd(Run);
        runner = new AppRunner(rhodium);
        runner.Changed += OnRunnerChanged;
        runner.Ended += OnRunnerEnded;
        layout = new EditorLayout(Files, Outline, canvas, Info, Text, designer, Results);
        Content = Assemble(bar);
        bar.Attach(this, parts.IsBarMerged);

        Files.Chose += file => TurnTo(this.project.PathOf(file));
        Canvas.Chose += Choose;
        Canvas.Stepped += Step;
        Canvas.SteppedOut += () => Choose(Open?.Reading is { } reading && Open.Chosen is { } chosen ? reading.Xml.Children[chosen].Parent : -1);
        Canvas.Deleted += Remove;
        Outline.Chose += Choose;
        Outline.Deleted += Remove;
        Inspector.Asked += (attribute, value) => Change((reading, chosen) => InterfaceEdit.Set(reading, chosen, attribute, value));
        Inspector.Held += Hold;
        Inspector.Moved += by => Change((reading, chosen) => InterfaceEdit.Move(reading, chosen, by));
        Inspector.Deleted += Remove;
        Palette.Added += item => Change((reading, chosen) => InterfaceEdit.Add(reading, chosen, item));
        Info.Asked += ChangeInfo;
        canvas.Changed += Refresh;
        canvas.Drawn += RefreshStatus;
        Text.Typed += OnTyped;
        Text.CaretMoved += OnCaretMoved;
        Results.Chose += ShowPlace;
        Results.Entered += line =>
        {
            ShowPlace(line);
            Text.Editor.TextArea.Focus();
        };
        Results.Closed += CloseResults;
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
        Show(project);
        looking.Start();
    }

    /// <summary>What's open.</summary>
    public OpenProject Project => project;

    /// <summary>The file that's shown.</summary>
    public OpenDocument Current => project.Current;

    /// <summary>The interface that's shown, or <see langword="null"/> when it's another kind of file.</summary>
    public OpenInterface? Open => Current as OpenInterface;

    /// <summary>Whether it's closing because Roundhouse is.</summary>
    internal bool IsQuitting { get; private set; }

    /// <summary>Whether closing had to wait for an answer.</summary>
    internal bool HadToAsk { get; private set; }

    internal InterfaceCanvasView Canvas => canvas.View;

    internal FilesPane Files { get; } = new();

    internal OutlinePane Outline { get; } = new();

    internal TextPane Text { get; } = new();

    internal InfoPane Info { get; } = new();

    internal InspectorPane Inspector => designer.Inspector;

    internal PalettePane Palette => designer.Palette;

    internal Button Undo { get; }

    internal Button Redo { get; }

    internal AppMenu Commands => menu;

    /// <summary>What the status line says, or nothing.</summary>
    internal string Status => status.Text ?? "";

    internal string ShownTitle => title.Text + titleHome.Text;

    /// <summary>Shows another project, or another file by itself. Whoever calls it has made sure that this one can be left.</summary>
    public void Show(OpenProject opened)
    {
        ArgumentNullException.ThrowIfNull(opened);
        saving.Stop();
        ForgetTests();
        ForgetRun();
        project = opened;
        carets.Clear();
        ShowCurrent();

        // There's nothing to focus until the pane has been laid out for the first time.
        Dispatcher.UIThread.Post(() => Text.Editor.TextArea.Focus(), DispatcherPriority.Loaded);
    }

    /// <summary>Shows another file of the project.</summary>
    /// <returns>Whether it could be opened. If it couldn't, the status line says why.</returns>
    public bool TurnTo(string path)
    {
        if (path == Current.File.Path)
            return true;
        FinishFields();
        Save();
        carets[Current] = Text.Editor.CaretOffset;
        try
        {
            project.Turn(path);
        }
        catch (OpenFileException exception)
        {
            RoundhouseLog.For("Files").Warn(exception, "{Path} couldn't be opened.", path);
            Say(exception.Message);

            // The list goes back to what's still open.
            Refresh();
            return false;
        }

        ShowCurrent();
        return true;
    }

    /// <summary>Says something in the status line, until something else happens.</summary>
    public void Say(string words)
    {
        notice = words;
        RefreshStatus();
    }

    /// <summary>Whether what's open can be left. If something can't be saved, that's asked, with what would be lost.</summary>
    /// <param name="action">What the button that leaves it anyway says.</param>
    public async Task<bool> CanLeaveAsync(string action)
    {
        FinishFields();
        Save();
        var unsaved = project.Documents.Where(document => !document.File.IsSaved).Select(document => document.File).ToList();
        if (unsaved.Count == 0)
            return true;
        var (heading, details) = unsaved is [var only]
            ? (Words.With("unsavedHeading", only.Name), Words.With("unsavedDetails", only.SaveProblem ?? ""))
            : (Words.With("unsavedSeveral", $"{unsaved.Count}"), Words.With("unsavedSeveralDetails", string.Join(", ", unsaved.Select(file => file.Name))));
        return await new MessageWindow(Words.Of("roundhouse"), heading, details, action, parts).ShowDialog<bool>(this);
    }

    /// <summary>Puts everything that was typed on the disk.</summary>
    internal void Save()
    {
        saving.Stop();
        foreach (var document in project.Documents.Where(document => !document.File.IsSaved).ToList())
        {
            lastTry = Stopwatch.GetTimestamp();
            var file = document.File;
            var (before, asTyped) = (file.SaveProblem, file.Text);
            if (!file.Save() && file.SaveProblem != before)
                RoundhouseLog.For("Files").Warn("{Path} couldn't be saved: {Problem}.", file.Path, file.SaveProblem);
            if (file.Text != asTyped)
                OnChangedOutside(document);
        }

        RefreshStatus();
    }

    /// <summary>Takes what changed on the disk.</summary>
    internal void LookOutside()
    {
        var hasNews = false;
        foreach (var document in project.Documents.ToList())
        {
            var change = document.File.LookOutside();
            hasNews |= change != OutsideChange.None;
            if (change == OutsideChange.Changed)
                OnChangedOutside(document);
            if (document.HasChangedAround())
            {
                hasNews = true;
                document.Read();
                if (document == Current)
                    canvas.Draw();
            }
        }

        if (project.LookAtFiles() | tested.LookAt(project.Project) | ran.LookAt(project.Project) || hasNews)
            Refresh();
        if (Stopwatch.GetElapsedTime(lastTry) >= RetryPause && project.Documents.Any(document => document.File is { SaveProblem: not null, IsSaved: false }))
            Save();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnClosing(e);
        if (isClosingAnyway || e.Cancel)
            return;
        IsQuitting = e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown;
        FinishFields();
        Save();
        if (project.Documents.All(document => document.File.IsSaved))
            return;

        // There's no waiting for an answer in here, so it's closed again once there is one.
        e.Cancel = true;
        try
        {
            if (await CanLeaveAsync(Words.Of("closeAnyway")))
            {
                (isClosingAnyway, HadToAsk) = (true, true);
                Close();
            }
        }
        catch (InvalidOperationException exception)
        {
            RoundhouseLog.For("Roundhouse").Error(exception, "Nothing could be asked before closing.");
            Say(Words.With("wentWrong", exception.Message));
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        saving.Stop();
        looking.Stop();
        ForgetTests();
        ForgetRun();
        base.OnClosed(e);
    }

    private void ShowCurrent()
    {
        var current = Current;
        (notice, refusal) = (null, null);
        if (!carets.TryGetValue(current, out var caret))
        {
            caret = current is { Mistake: null, Chosen: { } chosen } ? current.PlaceOf(chosen) : 0;
            carets.Add(current, caret);
            current.File.Edited += edit =>
            {
                if (current != Current)
                    return;
                Text.Apply(edit);
                current.ChooseAt(Text.Editor.CaretOffset);
            };
        }

        Text.Load(current.File.Text, Math.Min(caret, current.File.Text.Length));
        layout.Arrange(current, project.Project is not null);
        canvas.Open(Open);
        Refresh();
    }

    private async Task NewInterfaceAsync()
    {
        if (project.Project is not { } home)
            return;
        NewInterfaceWindow asks = new(home, project.Info?.Needs.Contains("system", StringComparer.OrdinalIgnoreCase) == true, parts);
        if (await asks.ShowDialog<string?>(this) is not { } made)
            return;
        project.LookAtFiles();
        TurnTo(made);
        Text.Editor.TextArea.Focus();
    }

    private void OnTyped(string text, int caret)
    {
        Current.Type(text, caret, TimeSpan.FromMilliseconds(Environment.TickCount64));
        canvas.DrawSoon();
        OnEdited();
        Refresh();
    }

    private void OnCaretMoved(int offset)
    {
        // While it's being typed in, the caret moves before the text has been read.
        if (Current.File.Text.Length != Text.Editor.Document.TextLength)
            return;
        var before = Current.Chosen;
        Current.ChooseAt(offset);
        if (Current.Chosen != before)
            Reveal();
        else
            RefreshStatus();
    }

    private void OnUndo(bool undo)
    {
        // What's half typed in a form isn't a step yet.
        if (Inspector.PutBack() || Info.PutBack())
            return;
        if (undo)
            Current.File.Undo();
        else
            Current.File.Redo();
        OnEdited();
        canvas.Draw();
        Refresh();
    }

    // It's saved once there's a pause.
    private void OnEdited()
    {
        (notice, refusal) = (null, null);
        tested.Change();
        ran.Change();
        saving.Stop();
        saving.Start();
    }

    private void OnChangedOutside(OpenDocument document)
    {
        RoundhouseLog.For("Files").Info("{Path} was changed outside Roundhouse.", document.File.Path);
        notice = Words.With("changedOutside", document.File.Name);
        tested.Change();
        ran.Change();
        if (document == Current)
            canvas.Draw();
        Refresh();
    }

    /// <summary>Asks for what's been typed in a form and not taken yet.</summary>
    private void FinishFields()
    {
        Inspector.Finish();
        Info.Finish();
    }

    /// <summary>Chooses a part of the file from the canvas or the outline, and goes to it in the text.</summary>
    private void Choose(int part)
    {
        // What was typed belongs to the one that was chosen until now. If it's refused, that's still said.
        refusal = null;
        Inspector.Finish();
        if (part < 0 || Open is { Mistake: not null } or { Reading: null })
            return;
        Current.Choose(part);
        Text.GoTo(Current.PlaceOf(part));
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
            return Refuse(edit.Refusal);

        OnEdited();
        Text.GoTo(open.PlaceOf(edit.Chosen));
        Reveal();
        return true;
    }

    private bool ChangeInfo(Func<OpenInfo, string?> change)
    {
        if (Current is not OpenInfo info)
            return false;
        if (change(info) is { } refused)
            return Refuse(refused);
        OnEdited();
        Refresh();
        return true;
    }

    private bool Refuse(string? why)
    {
        refusal = why;
        RefreshStatus();
        return false;
    }

    private bool Hold(bool across, Hold hold) => Change((reading, chosen) =>
        canvas.Shown?.MeasuresOf(chosen) is not { } place ? null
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

    // It may be on a tab that isn't showing, so the canvas is drawn again.
    private void Reveal()
    {
        canvas.Draw();
        Refresh();
        Canvas.RevealChosen();
    }

    /// <summary>Brings everything but the canvas's picture up to date.</summary>
    private void Refresh()
    {
        var current = Current;
        title.Text = current.File.Name;
        titleHome.Text = project.Project is null ? "" : Words.With("titleHome", project.Name);
        Title = ShownTitle;
        (Undo.IsEnabled, Redo.IsEnabled) = (current.File.CanUndo, current.File.CanRedo);
        Files.Show(project);

        // A mistake turns things off where they are. Nothing goes away.
        Canvas.IsEnabled = Open is { Reading: not null, Mistake: null };
        Outline.List.IsEnabled = Open is null || Canvas.IsEnabled;
        Outline.Show(current.Outline ?? [], current.Chosen);
        canvas.Refresh();
        designer.Show(Open, canvas.Shown);
        if (current is OpenInfo info)
            Info.Show(info, project);
        if (current.Pieces is { } pieces)
            Text.Colour(pieces);
        MarkText(current);
        RefreshResults();
    }

    private void MarkText(OpenDocument current)
    {
        var document = Text.Editor.Document;
        if (current.Mistake is { } mistake)
            Text.Mark((mistake.Line, mistake.Line, LineMark.Mistake));
        else if (current.ChosenText is { } chosen)
            Text.Mark((document.GetLineByOffset(chosen.Start).LineNumber, document.GetLineByOffset(chosen.End).LineNumber, LineMark.Chosen));
        else
            Text.Mark(null);
    }

    private void RefreshStatus()
    {
        var (words, isWarning) = StatusNow();

        // What's read there comes from many places, some of which end their sentences. A line by itself has no full stop.
        if (words.EndsWith('.') && !words.EndsWith("..", StringComparison.Ordinal) && !words.Contains(". ", StringComparison.Ordinal))
            words = words[..^1];
        status.Text = words;
        status.Classes.Set("warning", isWarning);
        ToolTip.SetTip(status, words.Length > 0 ? words : null);
        line.Text = Words.With("line", $"{Text.Editor.TextArea.Caret.Line}");
    }

    // There's room for one thing, so it's the most serious, and what's shown comes before the rest.
    private (string Words, bool IsWarning) StatusNow()
    {
        var file = Current.File;
        if (project.Documents.Select(document => document.File).FirstOrDefault(one => one is { SaveProblem: not null, IsSaved: false }) is { } unsaved)
            return (Words.With("notSaved", unsaved.Name, unsaved.SaveProblem!), true);
        if (file.Refusal is { } unreadable)
            return (Words.With("notReadable", file.Name, unreadable.TrimEnd('.')), true);
        if (Current.Mistake is { } mistake)
            return (Words.With("mistake", $"{mistake.Line}", mistake.Reason), true);
        if (refusal is not null)
            return (refusal, true);
        if (notice is not null)
            return (notice, false);
        if (file.IsMissing)
            return (Words.With("deletedOutside", file.Name), true);
        if (project.Trouble is var (document, elsewhere))
            return (Words.With("mistakeIn", document.File.Name, $"{elsewhere.Line}", elsewhere.Reason), true);
        if (canvas.Problem is not null)
            return (canvas.Problem, true);

        // Once it's out of date, how testing or running it went comes after what's worth knowing about the file.
        var resultWords = Results.IsVisible ? "" : ResultWords();
        if (resultWords.Length > 0 && (isTesting || IsRunning || !(showsRun ? ran : tested).IsOld))
            return (resultWords, false);
        if (Current.Notes is [var note, ..] notes)
            return (notes.Count == 1 ? note : Words.With("andMore", note, $"{notes.Count - 1}"), false);
        return (resultWords, false);
    }

    private void OnKeys(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F6)
        {
            MovePane(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
            e.Handled = true;
        }
        else if (!parts.HasMenuBar && e is { Key: Key.F10, KeyModifiers: KeyModifiers.None })
        {
            menu.OpenFirst();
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
        Control[] order = [Files.List, Outline.List, Canvas, Info, Text.Editor.TextArea, Results.List, Inspector, Palette];
        var at = Array.FindIndex(order, pane => pane.IsKeyboardFocusWithin);
        for (var step = 1; step <= order.Length; step++)
        {
            var next = order[(((at < 0 ? -by : at) + (by * step)) % order.Length + order.Length) % order.Length];
            if (!next.IsEffectivelyEnabled || !next.IsEffectivelyVisible)
                continue;
            if (next == Files.List)
                Files.TakeKeyboard();
            else if (next == Outline.List)
                Outline.TakeKeyboard();
            else if (next == Results.List)
                Results.TakeKeyboard();
            else if (next.Focusable)
                next.Focus(NavigationMethod.Tab);
            else if (!FocusFirstIn(next))
                continue;
            return;
        }
    }

    private static bool FocusFirstIn(Control pane) => pane.GetVisualDescendants().OfType<InputElement>()
        .FirstOrDefault(control => control is { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true })?.Focus(NavigationMethod.Tab) == true;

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
            var holder = Fill.With("Chrome", new Border { Child = row, BorderThickness = new Thickness(0, 0, 0, 1) });
            DockPanel.SetDock(holder, Dock.Top);
            inside.Children.Add(holder);
        }

        DockPanel.SetDock(line, Dock.Right);
        line.Classes.Add("header");
        status.Classes.Add("header");
        AutomationProperties.SetName(status, Words.Of("status"));
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var bottom = Fill.With("Chrome", new Border
        {
            Height = 24,
            Padding = new Thickness(12, 0),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel { Children = { line, status } },
        });
        DockPanel.SetDock(bottom, Dock.Bottom);
        inside.Children.AddRange([bottom, layout.All]);
        all.Children.Add(inside);
        return all;
    }
}
