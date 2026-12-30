using Rhodium.Airo.Simulation;
using Rhodium.Desktop.Automation;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Airo.Testing;

/// <summary>
/// Uses an app as a person would, for a test. Everything is done to the window in front, by <see cref="WindowUser"/>. What's here is
/// which one that is, and what's outside the windows: a status item, a shelf, and the commands that windows run.
/// </summary>
internal sealed class AppUser(SimulatedSystem system)
{
    // Less than a case has, so what's reported is the command that didn't finish.
    private static readonly TimeSpan LongestCommand = TimeSpan.FromSeconds(10);

    public string Title => FrontWindow.Title;

    private DesktopWindow FrontWindow => system.Front ?? throw new WindowUseException("no window is open");

    private WindowUser Front => new(FrontWindow, system.Hands);

    /// <summary>Clicks a button or the app's status item, or chooses a menu item.</summary>
    public void Press(string name)
    {
        if (system.StatusItem is { } item && !Has(name))
        {
            if (item.View.Document.Window.Status?.Name == name)
            {
                system.Hands.ClickStatusItem(item);
                return;
            }

            if (item.View.Document.FindMenuEntry(name) is not null)
            {
                new WindowUser(item, system.Hands).ChooseMenuItem(name);
                return;
            }
        }

        Front.Press(name);
    }

    /// <summary>Gives the app the desktop, and goes there.</summary>
    public void GoToDesktop()
    {
        if (system.GoToDesktop() is { } problem)
            throw new WindowUseException(problem);
    }

    public void ClickAt(string name, int x, int y) => Front.ClickAt(name, x, y);

    /// <summary>Types, wherever the keyboard is.</summary>
    public void Type(string text) => system.Hands.Type(text);

    public void Fill(string name, string text) => Front.Fill(name, text);

    /// <summary>Clicks something in a list or a grid, or double-clicks it. On a shelf, one click opens it.</summary>
    /// <param name="item">What it says, or its name.</param>
    public void Choose(string name, string item, bool opens)
    {
        if (Shelf(name) is not var (panel, shelf))
            Front.Choose(name, item, opens);
        else if (opens)
            OpenOnShelf(panel, shelf, item);
        else
            throw new WindowUseException($"\"{name}\" is a shelf, which only opens things");
    }

    public void Slide(string name, double value) => Front.Slide(name, value);

    /// <summary>Presses a key, such as <c>7</c>, <c>Enter</c>, or <c>Ctrl+W</c>.</summary>
    public void PressKey(string keys) => system.Hands.Press(keys);

    /// <summary>Whether the front window has something with a name, and it isn't in a pane that's out of sight.</summary>
    public bool Has(string name) => system.Front is not null && Front.Has(name);

    public string Text(string name) => Front.TextOf(name);

    public string Output(string name) => Front.OutputOf(name);

    /// <summary>Waits for the commands that windows are running.</summary>
    public void Wait()
    {
        if (!system.WaitForCommands(LongestCommand))
            throw new WindowUseException($"a command was still running after {LongestCommand.TotalSeconds:0} seconds");
    }

    public bool IsChecked(string name) => Front.IsChecked(name);

    public bool IsDisabled(string name) => Front.IsDisabled(name);

    /// <summary>What each thing in a list, a grid, or a shelf says.</summary>
    public IReadOnlyList<string> Items(string name) => Shelf(name) is var (panel, shelf)
        ? [.. panel.View.ItemsOf(shelf).Select(item => item.Text)]
        : [.. Front.ItemsOf(name).Select(item => item.Text)];

    /// <summary>What's chosen in a list or a grid, by what it says, or <see langword="null"/>.</summary>
    public string? Chosen(string name) => Front.ChosenIn(name)?.Text;

    public double Value(string name) => Front.ValueOf(name);

    // The one thing that isn't in the window in front.
    private (DesktopWindow Panel, ShelfElement Shelf)? Shelf(string name) =>
        system.Panel is { } panel && panel.View.Document.Find(name) is ShelfElement shelf ? (panel, shelf) : null;

    private void OpenOnShelf(DesktopWindow panel, ShelfElement shelf, string item)
    {
        var index = panel.View.ItemsOf(shelf).ToList().FindIndex(candidate => candidate.Text == item);
        if (index < 0)
            throw new WindowUseException($"there's no \"{item}\" on \"{shelf.Name}\"");
        if (panel.View.PlaceOf(shelf, index) is not { } place)
            throw new WindowUseException($"there's no room for \"{item}\" on \"{shelf.Name}\"");
        system.Hands.Click(panel.Content.X + place.X + (place.Width / 2), panel.Content.Y + place.Y + (place.Height / 2));
    }
}
