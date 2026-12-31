using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Panes;

namespace Rhodium.Tests;

/// <summary>The inspector and the palette, in the window.</summary>
public sealed class DesignerTests : IDisposable
{
    private const string Stack = """
        <Interface version="1">
          <Window name="main" width="300" height="200"/>
          <VStack name="all" x="10" y="10" width="200">
            <Text name="one" text="One"/>
            <Button name="two" text="Two"/>
          </VStack>
          <Button name="ok" text="OK" x="20" y="150" width="80"/>
        </Interface>
        """;

    private readonly Folder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public Task Typing_in_a_field_is_one_step_and_counts_on_enter() => With(Stack, window =>
    {
        Choose(window, "ok");
        Assert.Equal("Button", window.Inspector.Heading);
        TypeIn(window, "text", "Fine");
        Assert.Equal(Stack, window.Open!.File.Text);

        Press(window, Key.Enter);
        Assert.Equal(Stack.Replace("text=\"OK\"", "text=\"Fine\"", StringComparison.Ordinal), window.Text.Editor.Text);
        Assert.True(window.Inspector.ControlFor("text").IsKeyboardFocusWithin);
        Press(window, Key.Z, RawInputModifiers.Control);
        Assert.Equal(Stack, window.Text.Editor.Text);
        Assert.Equal("OK", Box(window, "text").Text);
        Assert.False(window.Open.File.CanUndo);
    });

    [Fact]
    public Task Undo_and_escape_put_back_whats_half_typed_first() => With(Stack, window =>
    {
        Choose(window, "ok");
        TypeIn(window, "text", "Fine");
        Press(window, Key.Enter);
        foreach (var (key, more) in new[] { (Key.Z, RawInputModifiers.Control), (Key.Escape, RawInputModifiers.None) })
        {
            TypeIn(window, "text", "Half");
            Press(window, key, more);
            Assert.Equal("Fine", Box(window, "text").Text);
            Assert.Contains("text=\"Fine\"", window.Open!.File.Text, StringComparison.Ordinal);
        }
    });

    [Fact]
    public Task Whats_typed_counts_before_something_else_is_chosen_or_it_closes() => With(Stack, window =>
    {
        Choose(window, "ok");
        TypeIn(window, "text", "Fine");
        window.Outline.List.SelectedIndex = Element(window, "two");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Fine", window.Open!.Reading!.Xml.Children[Element(window, "ok")]["text"]);
        Assert.Equal(Element(window, "two"), window.Open.Chosen);

        TypeIn(window, "text", "Second");
        var path = window.Open.File.Path;
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("text=\"Second\"", File.ReadAllText(path), StringComparison.Ordinal);
    });

    [Fact]
    public Task A_refused_value_says_why_and_changes_nothing() => With(Stack, window =>
    {
        Choose(window, "ok");
        TypeIn(window, "width", "wide");
        Press(window, Key.Enter);
        Assert.NotEqual("", window.Status);
        Assert.Equal(Stack, window.Open!.File.Text);
        Assert.Equal("wide", Box(window, "width").Text);

        window.Outline.TakeKeyboard();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Outline.IsKeyboardFocusWithin);
        Assert.NotEqual("", window.Status);
        Assert.Equal("80", Box(window, "width").Text);
        Assert.Equal(Stack, window.Open.File.Text);
    });

    [Fact]
    public Task Holding_it_by_both_sides_moves_the_numbers_and_turns_the_width_off() => With(Stack, window =>
    {
        Choose(window, "ok");
        Assert.Equal(0, window.Inspector.HoldKeys(across: true).Chosen);
        Assert.False(Box(window, "right").IsEnabled);
        Click(window.Inspector.HoldKeys(across: true).Buttons[1]);

        var button = window.Open!.Reading!.Xml.Children[Element(window, "ok")];
        Assert.Null(button["width"]);
        Assert.NotNull(button["right"]);
        Assert.False(Box(window, "width").IsEnabled);
        Assert.Equal("80", Box(window, "width").Text);
        Assert.True(Box(window, "right").IsEnabled);

        Click(window.Inspector.HoldKeys(across: true).Buttons[0]);
        Press(window, Key.Z, RawInputModifiers.Control);
        Press(window, Key.Z, RawInputModifiers.Control);
        Assert.Equal(Stack, window.Text.Editor.Text);
    });

    [Fact]
    public Task A_stack_is_as_tall_as_what_it_holds() => With(Stack, window =>
    {
        Choose(window, "all");
        Assert.False(window.Inspector.HoldKeys(across: false).Buttons[1].IsEnabled);
        Assert.False(Box(window, "height").IsEnabled);
        Assert.Equal(Words.Of("stackHeight"), ToolTip.GetTip(window.Inspector.HoldKeys(across: false).Buttons[1]));
    });

    [Fact]
    public Task Moving_stops_at_the_ends_and_keeps_it_chosen() => With(Stack, window =>
    {
        Choose(window, "one");
        Assert.Equal("1 of 2 in the vertical stack", window.Inspector.Where);
        Assert.Equal([false, true], window.Inspector.MoveKeys.Select(key => key.IsEnabled));
        Click(window.Inspector.MoveKeys[1]);

        Assert.Equal(Element(window, "one"), window.Open!.Chosen);
        Assert.Equal("2 of 2 in the vertical stack", window.Inspector.Where);
        Assert.Equal([true, false], window.Inspector.MoveKeys.Select(key => key.IsEnabled));
    });

    [Fact]
    public Task The_palette_adds_and_chooses_and_undo_takes_it_away() => With(Stack, window =>
    {
        Choose(window, "one");
        Click(window.Palette.KeyFor("Button"));

        var open = window.Open!;
        var added = open.Reading!.Xml.Children[open.Chosen!.Value];
        Assert.Equal("Button", added.Name);
        Assert.Equal(Element(window, "all"), added.Parent);
        Assert.Equal("Button", window.Inspector.Heading);
        Press(window, Key.Z, RawInputModifiers.Control);
        Assert.Equal(Stack, window.Text.Editor.Text);
    });

    [Fact]
    public Task Whats_in_the_palette_and_cant_go_there_is_off_and_says_why() => With("<Interface version=\"1\"><Panel/><Shelf name=\"shelf\"/></Interface>", window =>
    {
        window.Outline.List.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        var key = window.Palette.KeyFor("Button");
        Assert.False(key.IsEffectivelyEnabled);
        Assert.False(string.IsNullOrEmpty(ToolTip.GetTip(key) as string));
    });

    [Theory]
    [InlineData(true, Key.Delete)]
    [InlineData(true, Key.Back)]
    [InlineData(false, Key.Delete)]
    [InlineData(false, Key.Back)]
    public Task Delete_works_on_the_canvas_and_the_outline(bool inOutline, Key key) => With(Stack, window =>
    {
        Choose(window, "ok");
        if (inOutline)
            window.Outline.TakeKeyboard();
        else
            window.Canvas.Focus();
        Press(window, key);

        Assert.DoesNotContain("name=\"ok\"", window.Text.Editor.Text, StringComparison.Ordinal);
        Assert.Equal(inOutline, window.Outline.IsKeyboardFocusWithin);
        Assert.NotNull(window.Open!.Chosen);
        Press(window, Key.Z, RawInputModifiers.Control);
        Assert.Equal(Stack, window.Text.Editor.Text);
    });

    [Fact]
    public Task Delete_in_a_field_is_the_fields() => With(Stack, window =>
    {
        Choose(window, "ok");
        TypeIn(window, "text", "Fine");
        Press(window, Key.Back);
        Assert.Equal("Fin", Box(window, "text").Text);
        Assert.False(window.Commands.Find("Delete").CanRun);
        Assert.Contains("name=\"ok\"", window.Open!.File.Text, StringComparison.Ordinal);
    });

    [Fact]
    public Task The_window_itself_cant_be_deleted() => With(Stack, window =>
    {
        window.Outline.List.SelectedIndex = window.Open!.Reading!.KindElement;
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.Inspector.Delete.IsVisible);
        Assert.False(window.Commands.Find("Delete").CanRun);
        window.Canvas.Focus();
        Press(window, Key.Delete);
        Assert.Equal(Stack, window.Open.File.Text);
    });

    [Fact]
    public Task A_mistake_turns_them_off_and_leaves_what_they_say() => With(Stack, window =>
    {
        Choose(window, "ok");
        window.Text.Editor.TextArea.Focus();
        window.Text.Editor.CaretOffset = 0;
        window.KeyTextInput("<");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Button", window.Inspector.Heading);
        Assert.Equal("OK", Box(window, "text").Text);
        Assert.False(Box(window, "text").IsEffectivelyEnabled);
        Assert.False(window.Palette.KeyFor("Button").IsEffectivelyEnabled);
        Press(window, Key.Z, RawInputModifiers.Control);
        Assert.True(Box(window, "text").IsEffectivelyEnabled);
    });

    [Fact]
    public Task Every_kind_of_element_can_be_shown() => OnWindows.Run(async () =>
    {
        MainWindow window = new(Repository.System, new WindowParts(IsBarMerged: false, HasMenuBar: false));
        window.Show();
        foreach (var path in Repository.FindInterfaces())
        {
            // A copy, since a window saves what it changes.
            var home = Path.Combine(Repository.Root, Path.GetDirectoryName(path)!);
            foreach (var file in Directory.GetFiles(home, "*", SearchOption.AllDirectories))
            {
                var copy = Path.Combine(folder.Path, Path.GetRelativePath(Repository.Root, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy, overwrite: true);
            }

            Assert.True(await window.OpenAsync(Path.Combine(folder.Path, path)));
            var before = window.Open!.File.Text;
            var elements = window.Open.Reading!.Xml.Children;
            HashSet<string> seen = [];
            for (var element = 0; element < elements.Count; element++)
            {
                // One of each in each place is enough.
                if (!seen.Add($"{elements[element].Name} in {(elements[element].Parent is >= 0 and var parent ? elements[parent].Name : "")}"))
                    continue;
                window.Outline.List.SelectedIndex = element;
                Assert.Equal(element, window.Open.Chosen);
                Assert.NotEqual("", window.Inspector.Heading);
            }

            Dispatcher.UIThread.RunJobs();
            Assert.Equal(before, window.Open.File.Text);
        }

        window.Close();
    });

    private Task With(string text, Action<MainWindow> test) => OnWindows.Run(async () =>
    {
        MainWindow window = new(Repository.System, new WindowParts(IsBarMerged: false, HasMenuBar: false));
        window.Show();
        Assert.True(await window.OpenAsync(folder.Write("main.uix", text)));
        Dispatcher.UIThread.RunJobs();
        test(window);
        window.Close();
    });

    private static int Element(MainWindow window, string name) => window.Open!.Reading!.Xml.Children.ToList().FindIndex(child => child["name"] == name);

    private static void Choose(MainWindow window, string name)
    {
        window.Outline.List.SelectedIndex = Element(window, name);
        Dispatcher.UIThread.RunJobs();
    }

    private static TextBox Box(MainWindow window, string attribute) => (TextBox)window.Inspector.ControlFor(attribute);

    private static void TypeIn(MainWindow window, string attribute, string words)
    {
        Box(window, attribute).Focus();
        Box(window, attribute).SelectAll();
        window.KeyTextInput(words);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Button key)
    {
        var window = (Window)TopLevel.GetTopLevel(key)!;
        key.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        var at = key.TranslatePoint(new Point(key.Bounds.Width / 2, key.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, Key key, RawInputModifiers more = RawInputModifiers.None)
    {
        window.KeyPress(key, more, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }
}
