using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rhodium.Desktop.Look;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Panes;
using static Rhodium.Tests.Bench;

namespace Rhodium.Tests;

/// <summary>Controls work as the guidelines say, from the keyboard, and have names for a screen reader.</summary>
public sealed class ControlTests : IDisposable
{
    private readonly Folder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public Task F10_opens_the_first_menu_and_a_letter_goes_to_what_starts_with_it() => With(async window =>
    {
        Press(window, Key.F10);
        var file = Assert.IsType<MenuItem>(window.FocusManager!.GetFocusedElement());
        Assert.True(file.IsSubMenuOpen);

        Letter(window, Key.O, "o");
        Assert.Equal("Open Project…", Chosen(window));
        Letter(window, Key.O, "o");
        Assert.Equal("Open Interface…", Chosen(window));
        Letter(window, Key.Q, "q");
        Assert.Equal("Quit", Chosen(window));
        Letter(window, Key.X, "x");
        Assert.Equal("Quit", Chosen(window));

        Press(window, Key.Escape);
        Press(window, Key.Escape);
        Assert.False(file.IsSubMenuOpen);
        await Task.CompletedTask;
    });

    [Theory]
    [InlineData(Key.Down)]
    [InlineData(Key.Up)]
    [InlineData(Key.Space)]
    public Task A_popup_opens_at_whats_chosen_and_Escape_changes_nothing(Key key)
    {
        List<int> chosen = [];
        return WithPopup(["Ash", "Birch", "Cedar"], 1, chosen.Add, (window, popup) =>
        {
            Press(window, key);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Birch", Chosen(window));
            Press(window, Key.Escape);
            Assert.Empty(chosen);
            Assert.True(popup.Button.IsFocused);

            Press(window, Key.Down);
            Letter(window, Key.C, "c");
            Press(window, Key.Enter);
            Assert.Equal([2], chosen);
        });
    }

    [Fact]
    public Task A_long_popup_shows_16_and_the_chosen_one_is_among_them() =>
        WithPopup([.. Enumerable.Range(1, 40).Select(number => $"Choice {number}")], 29, _ => { }, (window, _) =>
        {
            Press(window, Key.Down);
            Assert.Equal("Choice 30", Chosen(window));
            var item = (MenuItem)window.FocusManager!.GetFocusedElement()!;
            var menu = item.FindAncestorOfType<ScrollViewer>()!;
            Assert.Equal(16 * 22, menu.Viewport.Height);
            Assert.InRange(item.TranslatePoint(default, menu)!.Value.Y, 0, 15 * 22);
        });

    // The first two are the guidelines' numbers, which the desktop's tests hold to its own.
    [Fact]
    public Task Checkboxes_menus_and_scroll_bars_are_the_systems_size() => With(async window =>
    {
        var box = window.GetVisualDescendants().OfType<CheckBox>().First(box => box.IsEffectivelyVisible);
        Assert.Equal(new Size(15, 15), box.GetVisualDescendants().OfType<Border>().First(part => part.Name == "Box").Bounds.Size);
        Assert.Equal(13, window.Text.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>()
            .First(bar => bar.Orientation == Avalonia.Layout.Orientation.Vertical).Bounds.Width);
        Press(window, Key.F10);
        Press(window, Key.Down);
        Assert.Equal(DesktopLook.MenuRowHeight, ((MenuItem)window.FocusManager!.GetFocusedElement()!).Bounds.Height);
        await Task.CompletedTask;
    });

    [Fact]
    public Task Everything_the_keyboard_reaches_has_a_name() => With(async window =>
    {
        foreach (var file in (string[])["App/Resources/main.uix", "App/Info.xml", "App/Lua/main.lua"])
        {
            window.TurnTo(Path.Combine(folder.Path, "Calculator.rproj", file));
            AssertNamed(window);
        }

        window.Commands.Find("New Interface…").Run();
        AssertNamed(window.OwnedWindows[0]);
        window.OwnedWindows[0].Close();
        await Task.CompletedTask;
    });

    private static void AssertNamed(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        var reached = window.GetVisualDescendants().OfType<Control>()
            .Where(control => control is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true, TemplatedParent: null }).ToList();
        Assert.True(reached.Count > 3);
        foreach (var control in reached)
        {
            var name = ControlAutomationPeer.CreatePeerForElement(control).GetName();
            Assert.False(string.IsNullOrWhiteSpace(name) || name.Contains("Avalonia.", StringComparison.Ordinal) || name.Contains("Rhodium.", StringComparison.Ordinal),
                $"A {control.GetType().Name} is called \"{name}\".");
        }
    }

    private static Task WithPopup(IReadOnlyList<string> words, int chosen, Action<int> choose, Action<Window, PopupKey> test) => OnWindows.Run(() =>
    {
        PopupKey popup = new("Tree", choose);
        popup.Show(words, chosen);
        popup.Button.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        Window window = new() { Width = 400, Height = 600, Content = popup.Button };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.True(popup.Button.Focus(NavigationMethod.Tab));
        test(window, popup);
        window.Close();
        return Task.CompletedTask;
    });

    private static string? Chosen(Window window) => window.FocusManager!.GetFocusedElement() is MenuItem item
        ? AutomationProperties.GetName(item) ?? item.Header as string : null;

    private static void Letter(Window window, Key key, string letter)
    {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, letter);
        Dispatcher.UIThread.RunJobs();
    }

    private Task With(Func<MainWindow, Task> test) => OnWindows.Run(async () =>
    {
        folder.Write("Calculator.rproj/App/Info.xml", """<App><Info identifier="dev.example.calculator" name="Calculator"/></App>""");
        folder.Write("Calculator.rproj/App/Lua/main.lua", "foundation.ui.open(\"main.uix\")\n");
        var path = folder.Write("Calculator.rproj/App/Resources/main.uix",
            File.ReadAllText(Path.Combine(Repository.Root, "apps/Calculator.rproj/App/Resources/main.uix")));
        Bench bench = new(folder);
        try
        {
            await test(await bench.OpenAsync(path));
        }
        finally
        {
            bench.Close();
        }
    });
}
