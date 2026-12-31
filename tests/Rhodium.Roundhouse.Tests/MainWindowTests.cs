using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rhodium.Desktop.Shells;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Panes;

namespace Rhodium.Tests;

public sealed class MainWindowTests : IDisposable
{
    private readonly Folder folder = new();
    private string path = "";

    public void Dispose() => folder.Dispose();

    [Fact]
    public Task Choosing_in_any_pane_chooses_in_all_of_them() => WithCalculator(window =>
    {
        var open = window.Open!;
        var five = FindElement(window, "name=\"d5\"");
        window.Text.Editor.CaretOffset = open.Reading!.SpanOf(five).Start + 3;
        AssertChosen(window, five);

        var equals = FindElement(window, "name=\"equals\"");
        window.Outline.List.SelectedIndex = equals;
        AssertChosen(window, equals);

        var canvas = open.Draw(new()).Canvas!;
        var place = window.Canvas.OnView(canvas.PlaceOf(five));
        window.MouseDown(window.Canvas.TranslatePoint(place.Center, window)!.Value, MouseButton.Left);
        AssertChosen(window, five);
        Press(window, Key.Right);
        AssertChosen(window, five + 1);
        Press(window, Key.Escape);
        AssertChosen(window, open.Reading.Xml.Children[five].Parent);
        Assert.True(open.File.IsSaved);
        Assert.False(open.File.CanUndo);
    });

    [Fact]
    public Task A_mistake_turns_the_panes_off_and_says_which_line() => WithCalculator(window =>
    {
        window.Text.Editor.CaretOffset = 0;
        Type(window, "<");

        Assert.StartsWith("Line 1: ", window.Status, StringComparison.Ordinal);
        Assert.False(window.Canvas.IsEffectivelyEnabled);
        Assert.False(window.Outline.List.IsEffectivelyEnabled);
        Assert.True(window.Outline.List.ItemCount > 10);
        Assert.Equal((1, 1, LineMark.Mistake), window.Text.Marked);

        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal("", window.Status);
        Assert.True(window.Canvas.IsEffectivelyEnabled);
        Assert.Equal(window.Open!.File.Text, window.Text.Editor.Text);
    });

    [Fact]
    public Task Typing_undo_and_redo_are_the_files() => WithCalculator(window =>
    {
        var before = window.Open!.File.Text;
        window.Text.Editor.CaretOffset = before.Length;
        Type(window, " ");
        Type(window, " ");
        Assert.Equal(before + "  ", window.Open.File.Text);
        Assert.True(window.Undo.IsEffectivelyEnabled);

        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal(before, window.Open.File.Text);
        Assert.Equal(before, window.Text.Editor.Text);
        Assert.False(window.Undo.IsEffectivelyEnabled);
        Press(window, Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Equal(before + "  ", window.Text.Editor.Text);
        window.Save();
        Assert.Equal(before + "  ", File.ReadAllText(path));
    });

    [Fact]
    public Task A_change_from_outside_shows_everywhere_and_can_be_undone() => WithCalculator(window =>
    {
        var before = window.Open!.File.Text;
        File.WriteAllText(path, before.Replace("name=\"d5\"", "name=\"five\"", StringComparison.Ordinal));
        window.LookOutside();

        Assert.Contains("name=\"five\"", window.Text.Editor.Text, StringComparison.Ordinal);
        Assert.Contains(window.Open.Reading!.Xml.Children, child => child["name"] == "five");
        Assert.Contains("changed outside", window.Status, StringComparison.Ordinal);
        Press(window, Key.Z, KeyModifiers.Control);
        Assert.Equal(before, window.Text.Editor.Text);
    });

    [Fact]
    public Task A_deleted_file_stays_and_says_so() => WithCalculator(window =>
    {
        File.Delete(path);
        window.LookOutside();

        Assert.Contains("deleted", window.Status, StringComparison.Ordinal);
        window.Text.Editor.CaretOffset = window.Text.Editor.Text.Length;
        Type(window, " ");
        window.Save();
        Assert.True(File.Exists(path));
        Assert.Equal("", window.Status);
    });

    [Fact]
    public Task Closing_what_cant_be_saved_asks_and_cancel_keeps_it() => WithCalculator(window =>
    {
        File.SetAttributes(path, FileAttributes.ReadOnly);
        window.Text.Editor.CaretOffset = window.Text.Editor.Text.Length;
        Type(window, " ");
        window.Close();
        Dispatcher.UIThread.RunJobs();

        var question = Assert.IsType<MessageWindow>(Assert.Single(window.OwnedWindows));
        Assert.True(question.Keep.IsFocused);
        Press(question, Key.Escape);
        Assert.True(window.IsVisible);
        Assert.Contains("couldn't be saved", window.Status, StringComparison.Ordinal);

        // It closes by itself once it can be saved.
        File.SetAttributes(path, FileAttributes.Normal);
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IsVisible);
        Assert.EndsWith(" ", File.ReadAllText(path), StringComparison.Ordinal);
    });

    [Fact]
    public Task What_cant_be_saved_can_be_let_go() => WithCalculator(window =>
    {
        File.SetAttributes(path, FileAttributes.ReadOnly);
        window.Text.Editor.CaretOffset = 0;
        Type(window, " ");
        window.Close();
        Dispatcher.UIThread.RunJobs();
        var question = Assert.IsType<MessageWindow>(Assert.Single(window.OwnedWindows));
        question.GoAhead!.RaiseEvent(new(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.False(window.IsVisible);
        File.SetAttributes(path, FileAttributes.Normal);
    });

    [Fact]
    public Task A_file_that_cant_be_opened_says_why_and_keeps_whats_open() => WithCalculator(async window =>
    {
        Assert.False(await window.OpenAsync(Path.Combine(folder.Path, "none.uix")));

        Assert.Equal("none.uix couldn't be opened: it isn't there.", window.Status);
        Assert.Equal(path, window.Open!.File.Path);
    });

    [Fact]
    public Task With_nothing_open_only_opening_can_be_chosen() => OnWindows.Run(() =>
    {
        MainWindow window = new(Repository.System, new WindowParts(false, false));
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Roundhouse", window.ShownTitle);
        Assert.True(window.Commands.Find("Open…").CanRun);
        Assert.False(window.Commands.Find("Close").CanRun);
        Assert.False(window.Commands.Find("Dark").CanRun);
        Assert.False(window.Undo.IsEffectivelyVisible);
        Press(window, Key.F6);
        window.Close();
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_view_menu_and_the_strip_are_one_choice() => WithCalculator(window =>
    {
        Assert.Equal("main.uix in Calculator", window.ShownTitle);
        Assert.True(window.Commands.Find("Dock").IsChecked!());
        window.Commands.Find("Taskbar").Run();
        window.Commands.Find("Dark").Run();
        Dispatcher.UIThread.RunJobs();

        var chosen = window.GetVisualDescendants().OfType<RadioButton>().Where(key => key.IsChecked == true && key.IsEffectivelyVisible)
            .Select(key => key.GetVisualDescendants().OfType<TextBlock>().First().Text);
        Assert.Equal(["Dark", "Taskbar"], chosen.Order());
        Assert.False(window.Commands.Find("1280 × 800").CanRun);
    });

    [Fact]
    public Task A_screen_fits_until_someone_wants_its_full_size() => WithCalculator(async window =>
    {
        Assert.False(window.Canvas.IsFit);
        Assert.True(await window.OpenAsync(Path.Combine(Repository.Root, "samples/Sampler.rproj/App/Resources/drawer-left.uix")));
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Canvas.IsFit);
        Assert.InRange(window.Canvas.Scale, 0.1, 0.9);

        window.Commands.Find("Full Size").Run();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, window.Canvas.Scale);
        Assert.Equal(new Size(1024, 768), window.Canvas.Bounds.Size);
    });

    [Fact]
    public Task F6_goes_around_the_panes() => WithCalculator(window =>
    {
        Assert.True(window.Text.IsKeyboardFocusWithin);
        Press(window, Key.F6);
        Assert.True(window.Inspector.IsKeyboardFocusWithin);
        Press(window, Key.F6);
        Assert.True(window.Palette.IsKeyboardFocusWithin);
        Press(window, Key.F6);
        Assert.True(window.Outline.IsKeyboardFocusWithin);
        Press(window, Key.F6);
        Assert.True(window.Canvas.IsFocused);
        Press(window, Key.F6, KeyModifiers.Shift);
        Assert.True(window.Outline.IsKeyboardFocusWithin);
    });

    [Fact]
    public Task A_window_that_fills_the_screen_has_paint_only_in_its_bar() => WithCalculator(window =>
    {
        double LeftOfPanes() => window.Outline.TranslatePoint(default, window)!.Value.X;
        Assert.True(LeftOfPanes() > 0);
        foreach (var state in (WindowState[])[WindowState.Maximized, WindowState.FullScreen])
        {
            window.WindowState = state;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, LeftOfPanes());
        }

        window.WindowState = WindowState.Normal;
        Dispatcher.UIThread.RunJobs();
        Assert.True(LeftOfPanes() > 0);
    });

    [Fact]
    public Task Something_nobody_expected_is_said_and_the_window_carries_on() => WithCalculator(window =>
    {
        window.Report(new InvalidOperationException("Test."));

        Assert.Contains("Test.", window.Status, StringComparison.Ordinal);
        Assert.True(window.IsVisible);
    });

    private Task WithCalculator(Action<MainWindow> test) => WithCalculator(window =>
    {
        test(window);
        return Task.CompletedTask;
    });

    // A copy, since these change it.
    private Task WithCalculator(Func<MainWindow, Task> test) => OnWindows.Run(async () =>
    {
        folder.Write("Calculator.rproj/App/Info.xml", """<Package><Info name="Calculator"/></Package>""");
        path = folder.Write("Calculator.rproj/App/Resources/main.uix", File.ReadAllText(Path.Combine(Repository.Root, "apps/Calculator.rproj/App/Resources/main.uix")));
        MainWindow window = new(Repository.System, new WindowParts(IsBarMerged: false, HasMenuBar: false));
        window.Show();
        try
        {
            Assert.True(await window.OpenAsync(path));
            Dispatcher.UIThread.RunJobs();
            await test(window);
        }
        finally
        {
            if (File.Exists(path))
                File.SetAttributes(path, FileAttributes.Normal);
            foreach (var question in window.OwnedWindows.ToList())
                question.Close();
            window.Close();
        }
    });

    private static int FindElement(MainWindow window, string words) =>
        window.Open!.Reading!.ElementAt(window.Open.File.Text.IndexOf(words, StringComparison.Ordinal))!.Value;

    private static void AssertChosen(MainWindow window, int element)
    {
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(element, window.Open!.Chosen);
        Assert.Equal(element, window.Outline.List.SelectedIndex);
        Assert.Equal(element, window.Canvas.Chosen);
        var line = window.Text.Editor.Document.GetLineByOffset(window.Open.Reading!.SpanOf(element).Start).LineNumber;
        Assert.Equal((line, LineMark.Chosen), (window.Text.Marked!.Value.First, window.Text.Marked.Value.Kind));
    }

    private static void Type(MainWindow window, string words)
    {
        window.KeyTextInput(words);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, Key key, KeyModifiers more = KeyModifiers.None)
    {
        window.KeyPress(key, more switch
        {
            KeyModifiers.Control => RawInputModifiers.Control,
            KeyModifiers.Shift => RawInputModifiers.Shift,
            KeyModifiers.Control | KeyModifiers.Shift => RawInputModifiers.Control | RawInputModifiers.Shift,
            _ => RawInputModifiers.None,
        }, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }
}
