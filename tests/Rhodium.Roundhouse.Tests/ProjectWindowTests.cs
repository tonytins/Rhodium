using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.Projects;
using static Rhodium.Tests.Bench;

namespace Rhodium.Tests;

/// <summary>A project in the window: its files, its code, and what its app is.</summary>
public sealed class ProjectWindowTests : IDisposable
{
    private readonly Folder folder = new();
    private string root = "";

    public void Dispose() => folder.Dispose();

    [Fact]
    public Task Each_kind_of_file_has_the_panes_its_for() => With(window =>
    {
        Assert.Equal(["App", "Info.xml", "App/Lua", "main.lua", "App/Resources", "main.uix", "Tests", "opening.lua"], window.Files.Shown);
        Assert.Equal((true, false, true, true), PanesOf(window));

        Turn(window, "main.lua");
        Assert.IsType<OpenCode>(window.Current);
        Assert.Equal((false, false, false, true), PanesOf(window));
        Assert.Equal("main.lua in Dice", window.ShownTitle);
        Assert.False(window.Commands.Find("Dark").CanRun);
        Assert.Equal(0, window.Text.TranslatePoint(default, (Control)window.Text.Parent!)!.Value.Y);

        Turn(window, "Info.xml");
        Assert.Equal((false, true, false, false), PanesOf(window));
        Assert.True(window.Text.Bounds.Height > 100);
        Turn(window, "main.uix");
        Assert.Equal((true, false, true, true), PanesOf(window));
        Assert.Equal("", window.Status);
    });

    [Fact]
    public Task Turning_to_another_file_saves_and_comes_back_to_the_same_place() => With(window =>
    {
        Turn(window, "main.lua");
        window.Text.Editor.TextArea.Focus();
        window.Text.Editor.CaretOffset = 6;
        Type(window, "my");
        Turn(window, "opening.lua");
        Assert.Contains("local mywindow", File.ReadAllText(PathOf("App/Lua/main.lua")), StringComparison.Ordinal);
        Assert.False(window.Undo.IsEnabled);

        Turn(window, "main.lua");
        Assert.Equal(8, window.Text.Editor.CaretOffset);
        Press(window, Key.Z, KeyModifiers.Control);
        Assert.StartsWith("local window", window.Text.Editor.Text, StringComparison.Ordinal);
    });

    [Fact]
    public Task A_mistake_in_code_is_marked_and_said_from_every_file() => With(window =>
    {
        Turn(window, "main.lua");
        window.Text.Editor.TextArea.Focus();
        Type(window, "if ");
        Assert.StartsWith("Line 1: ", window.Status, StringComparison.Ordinal);
        Assert.Equal((1, 1, LineMark.Mistake), window.Text.Marked);
        Assert.True(window.Outline.List.IsEffectivelyEnabled);

        Turn(window, "main.uix");
        Assert.StartsWith("main.lua, line 1: ", window.Status, StringComparison.Ordinal);
        Assert.True(window.Canvas.IsEffectivelyEnabled);
        File.Delete(PathOf("App/Lua/main.lua"));
        window.LookOutside();
        window.LookOutside();
        Assert.StartsWith("Info.xml, line ", window.Status, StringComparison.Ordinal);
    });

    [Fact]
    public Task The_outline_of_code_goes_to_a_function() => With(window =>
    {
        File.WriteAllText(PathOf("App/Lua/main.lua"), "local a = 1\nlocal function roll()\nend\nfunction show() end\n");
        Turn(window, "main.lua");
        window.Outline.List.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(4, window.Text.Editor.TextArea.Caret.Line);
        window.Text.Editor.TextArea.Focus();
        Press(window, Key.Up);
        Assert.Equal(0, window.Outline.List.SelectedIndex);
    });

    [Fact]
    public Task Arrow_keys_go_past_folders_and_pictures() => With(window =>
    {
        folder.Write("Dice.rproj/App/Resources/AppIcon.png", "not really");
        window.LookOutside();
        Turn(window, "Info.xml");
        window.Files.TakeKeyboard();
        string[] seen = [.. Enumerable.Range(0, 4).Select(_ =>
        {
            Press(window, Key.Down);
            return window.Current.File.Name;
        })];
        Assert.Equal(["main.lua", "main.uix", "opening.lua", "opening.lua"], seen);
        Assert.True(window.Files.IsKeyboardFocusWithin);
    });

    [Fact]
    public Task Files_an_agent_adds_or_changes_show() => With(window =>
    {
        folder.Write("Dice.rproj/Tests/rolls.lua", "");
        File.WriteAllText(PathOf("App/Info.xml"), File.ReadAllText(PathOf("App/Info.xml")).Replace("\"Dice\"", "\"Rolls\"", StringComparison.Ordinal));
        window.LookOutside();
        Assert.Contains("rolls.lua", window.Files.Shown);
        Assert.Equal("main.uix in Rolls", window.ShownTitle);
        Assert.Equal("Info.xml was changed outside Roundhouse.", window.Status);
    });

    [Fact]
    public Task The_form_changes_the_text_and_the_text_the_form() => With(window =>
    {
        Turn(window, "Info.xml");
        TypeIn(window, "description", "Rolls \"two\".");
        Press(window, Key.Enter);
        Assert.Contains("description=\"Rolls &quot;two&quot;.\"", window.Text.Editor.Text, StringComparison.Ordinal);
        Check(window.Info.ControlFor("files"));
        Check(window.Info.ControlFor("desktop"));
        Assert.Contains("needs=\"files\"", window.Text.Editor.Text, StringComparison.Ordinal);
        Assert.Contains("desktop=\"true\"", window.Text.Editor.Text, StringComparison.Ordinal);

        for (var step = 0; step < 3; step++)
            Press(window, Key.Z, KeyModifiers.Control);
        Assert.False(window.Undo.IsEnabled);
        Assert.False(((CheckBox)window.Info.ControlFor("files")).IsChecked);
        Assert.Equal("", ((TextBox)window.Info.ControlFor("description")).Text);
    });

    [Fact]
    public Task What_Rhodium_would_refuse_is_said_and_the_field_marked() => With(window =>
    {
        Turn(window, "Info.xml");
        var before = window.Current.File.Text;
        TypeIn(window, "identifier", "dice");
        Press(window, Key.Enter);
        Assert.NotEqual("", window.Status);
        Assert.Equal(before, window.Current.File.Text);
        Press(window, Key.Escape);

        window.Text.Editor.TextArea.Focus();
        window.Text.Editor.SelectAll();
        Type(window, before.Replace("dev.example.dice", "dice", StringComparison.Ordinal));
        Assert.Contains("mistaken", window.Info.ControlFor("identifier").Classes);
        Assert.DoesNotContain("mistaken", window.Info.ControlFor("name").Classes);
        Assert.True(window.Info.IsEffectivelyEnabled);
        Turn(window, "main.uix");
        Assert.StartsWith("Info.xml, line 3: ", window.Status, StringComparison.Ordinal);

        Turn(window, "Info.xml");
        window.Text.Editor.TextArea.Focus();
        Type(window, "<");
        Assert.False(window.Info.IsEffectivelyEnabled);
        Assert.Equal("Dice", window.Info.Heading);
    });

    [Fact]
    public Task Whats_typed_in_the_form_counts_before_another_file() => With(window =>
    {
        Turn(window, "Info.xml");
        TypeIn(window, "name", "Two Dice");
        Turn(window, "main.uix");
        Assert.Equal("main.uix in Two Dice", window.ShownTitle);
        Assert.Contains("Two Dice", File.ReadAllText(PathOf("App/Info.xml")), StringComparison.Ordinal);
    });

    [Fact]
    public Task A_new_interface_opens_on_the_canvas() => With(window =>
    {
        window.Commands.Find("New Interface…").Run();
        Dispatcher.UIThread.RunJobs();
        var asks = Assert.IsType<NewInterfaceWindow>(Assert.Single(window.OwnedWindows));
        Assert.True(asks.NameBox.IsFocused);
        Assert.Equal("Makes App/Resources/window.uix", asks.Says);
        Type(asks, "main");
        Assert.False(asks.Create.IsEnabled);
        Press(asks, Key.Enter);
        Assert.True(asks.IsVisible);

        Press(asks, Key.A, KeyModifiers.Control);
        Type(asks, "rules");
        Press(asks, Key.Enter);
        Assert.Equal("rules.uix in Dice", window.ShownTitle);
        Assert.Equal("", window.Status);
        Assert.True(window.Canvas.IsEffectivelyEnabled);
        Assert.Contains("rules.uix", window.Files.Shown);
        Assert.True(window.Text.IsKeyboardFocusWithin);
    });

    [Fact]
    public Task Several_files_that_cant_be_saved_are_all_named() => With(window =>
    {
        foreach (var file in (string[])["App/Lua/main.lua", "Tests/opening.lua"])
        {
            File.SetAttributes(PathOf(file), FileAttributes.ReadOnly);
            Turn(window, Path.GetFileName(file));
            window.Text.Editor.TextArea.Focus();
            Type(window, " ");
        }

        window.Close();
        Dispatcher.UIThread.RunJobs();
        var question = Assert.IsType<MessageWindow>(Assert.Single(window.OwnedWindows));
        var words = string.Join(' ', question.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        Assert.Contains("main.lua", words, StringComparison.Ordinal);
        Assert.Contains("opening.lua", words, StringComparison.Ordinal);
        Click(question.Keep);
        Assert.True(window.IsVisible);
        foreach (var file in (string[])["App/Lua/main.lua", "Tests/opening.lua"])
            File.SetAttributes(PathOf(file), FileAttributes.Normal);
    });

    private static (bool Canvas, bool Form, bool Designer, bool Outline) PanesOf(MainWindow window) =>
        (window.Canvas.IsEffectivelyVisible, window.Info.IsEffectivelyVisible, window.Inspector.IsEffectivelyVisible, window.Outline.IsEffectivelyVisible);

    private static void Turn(MainWindow window, string name)
    {
        window.Files.List.SelectedIndex = window.Files.Shown.ToList().IndexOf(name);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(name, window.Current.File.Name);
    }

    private static void TypeIn(MainWindow window, string attribute, string words)
    {
        var box = (TextBox)window.Info.ControlFor(attribute);
        box.Focus();
        box.SelectAll();
        Type(window, words);
    }

    // A check box turns as it's clicked, which raising the event alone doesn't do.
    private static void Check(Control box)
    {
        box.Focus();
        var window = (Window)TopLevel.GetTopLevel(box)!;
        Press(window, Key.Space);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private string PathOf(string file) => Path.Combine(root, file);

    private Task With(Action<MainWindow> test) => OnWindows.Run(async () =>
    {
        root = new ProjectDraft("Dice", StartsWith.Window, "", folder.Path, ProjectDraft.FirstIdentifierStart).Make();
        Bench bench = new(folder);
        try
        {
            test(await bench.OpenAsync(root));
        }
        finally
        {
            bench.Close();
        }
    });
}
