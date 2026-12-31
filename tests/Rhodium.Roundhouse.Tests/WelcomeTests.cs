using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Projects;
using static Rhodium.Tests.Bench;

namespace Rhodium.Tests;

/// <summary>The window with nothing open, and making a project from it.</summary>
public sealed class WelcomeTests : IDisposable
{
    private readonly Folder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public Task Enter_goes_on_with_the_last_project_and_closing_it_comes_back() => With(async bench =>
    {
        var (first, last) = (Make("First"), Make("Last"));
        bench.Memory.Add(first);
        bench.Memory.Add(last);
        await bench.Work.StartAsync(null);
        var welcome = Showing(bench);
        Assert.Equal(["Last", "First"], welcome.List.Items.Cast<RecentPlace>().Select(place => place.Name));
        Assert.True(welcome.List.IsKeyboardFocusWithin);

        Press(welcome, Key.Down);
        Press(welcome, Key.Enter);
        Assert.False(welcome.IsVisible);
        Assert.Equal(first, bench.Main.Project.Location);
        Assert.Equal(0, bench.Quits);

        bench.Main.Close();
        Dispatcher.UIThread.RunJobs();
        welcome = Showing(bench);
        Assert.Equal("First", ((RecentPlace)welcome.List.SelectedItem!).Name);
        welcome.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, bench.Quits);
    });

    [Fact]
    public Task A_missing_project_stays_until_its_removed() => With(async bench =>
    {
        var there = Make("There");
        bench.Memory.Add(there);
        bench.Memory.Add(Path.Combine(folder.Path, "Gone.rproj"));
        await bench.Work.StartAsync(null);
        var welcome = Showing(bench);
        Assert.False(welcome.Open.IsEnabled);
        Press(welcome, Key.Enter);
        Assert.Null(bench.Work.Main);

        Press(welcome, Key.Delete);
        Assert.Equal("There", ((RecentPlace)welcome.List.SelectedItem!).Name);
        Assert.True(welcome.Open.IsEnabled);
        Assert.True(welcome.List.IsKeyboardFocusWithin);
        Click(welcome.Remove);
        Assert.False(welcome.Remove.IsEnabled);
        Assert.True(welcome.NewProject.IsFocused);
        Assert.True(Directory.Exists(there));
        Press(welcome, Key.Delete);
    });

    [Fact]
    public Task What_cant_be_opened_is_said_over_the_welcome_window() => With(async bench =>
    {
        await bench.Work.StartAsync(Path.Combine(folder.Path, "none.uix"));
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<MessageWindow>(Assert.Single(Showing(bench).OwnedWindows));
        Assert.Empty(bench.Memory.Recent);
    });

    [Fact]
    public Task A_project_is_made_from_nothing_and_opens() => With(async bench =>
    {
        Make("Taken");
        bench.Memory.Made(new ProjectDraft("Any", StartsWith.Window, "dev.example.any", folder.Path, "dev.example"));
        await bench.Work.StartAsync(null);
        var asks = AskForProject(bench);
        Assert.True(asks.NameBox.IsFocused);
        Assert.Equal("", asks.Says);
        Assert.False(asks.Create.IsEnabled);

        Type(asks, "Taken");
        Assert.Contains("already", asks.Says, StringComparison.Ordinal);
        Assert.Contains("mistaken", asks.NameBox.Classes);
        Type(asks, " Field.");
        Assert.DoesNotContain("mistaken", asks.NameBox.Classes);
        Assert.False(asks.Create.IsEnabled);
        Press(asks, Key.Enter);
        Assert.Contains("mistaken", asks.NameBox.Classes);
        Press(asks, Key.Back);
        Assert.StartsWith("Makes ", asks.Says, StringComparison.Ordinal);
        Assert.Equal("dev.example.taken-field", asks.IdentifierBox.PlaceholderText);

        // An identifier is only wrong once it's been left.
        asks.IdentifierBox.Focus();
        Type(asks, "dev");
        Assert.DoesNotContain("mistaken", asks.IdentifierBox.Classes);
        asks.NameBox.Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("mistaken", asks.IdentifierBox.Classes);
        asks.IdentifierBox.Text = "ca.example.rail.guide";
        Press(asks, Key.Enter);

        Assert.Equal("main.uix in Taken Field", bench.Main.ShownTitle);
        Assert.Equal("", bench.Main.Status);
        Assert.Equal("ca.example.rail", bench.Memory.NextProject.IdentifierStart);
        Assert.Equal("Taken Field", bench.Memory.Recent[0].Name);
    });

    [Fact]
    public Task Escape_makes_nothing() => With(async bench =>
    {
        await bench.Work.StartAsync(null);
        var asks = AskForProject(bench);
        Type(asks, "Nothing");
        Press(asks, Key.Escape);
        Assert.False(asks.IsVisible);
        Assert.True(Showing(bench).IsVisible);
        Assert.Empty(Directory.GetDirectories(folder.Path));
    });

    [Fact]
    public Task Opening_a_file_of_the_project_thats_open_keeps_its_undo() => With(async bench =>
    {
        var root = Make("Dice");
        var window = await bench.OpenAsync(root);
        window.Text.Editor.CaretOffset = window.Text.Editor.Text.Length;
        Type(window, " ");
        await bench.OpenAsync(Path.Combine(root, "App/Lua/main.lua"));
        Assert.Same(window, bench.Main);
        Assert.Equal("main.lua", window.Current.File.Name);
        Assert.Equal(2, window.Project.Documents.Count(document => document.File.Name.StartsWith("main", StringComparison.Ordinal)));
        Assert.Single(bench.Memory.Recent);
    });

    private static WelcomeWindow Showing(Bench bench)
    {
        Dispatcher.UIThread.RunJobs();
        Assert.True(bench.Work.Welcome!.IsVisible);
        return bench.Work.Welcome;
    }

    private static NewProjectWindow AskForProject(Bench bench)
    {
        var welcome = Showing(bench);
        Click(welcome.NewProject);
        return Assert.IsType<NewProjectWindow>(Assert.Single(welcome.OwnedWindows));
    }

    private string Make(string name) => new ProjectDraft(name, StartsWith.Window, "", folder.Path, ProjectDraft.FirstIdentifierStart).Make();

    private Task With(Func<Bench, Task> test) => OnWindows.Run(async () =>
    {
        Bench bench = new(folder);
        try
        {
            await test(bench);
        }
        finally
        {
            bench.Close();
        }
    });
}
