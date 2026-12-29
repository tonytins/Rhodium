using Rhodium.Airo.Simulation;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Airo.Testing;

/// <summary>Something a test asked for that a person couldn't have done or read, and why.</summary>
internal sealed class AppUseException(string message) : Exception(message);

/// <summary>
/// Uses an app as a person would, for a test: everything is done to the window in front, and nothing can be pressed that
/// a person couldn't press.
/// </summary>
/// <remarks>
/// Things are named as they are in the window's document. The system writes an alert's document itself, so an alert's
/// buttons go by what they say, and its field is <c>field</c>.
/// </remarks>
internal sealed class AppUser(SimulatedSystem system)
{
    private static readonly Dictionary<string, KeyPress> NamedKeys = new(StringComparer.Ordinal)
    {
        ["Backspace"] = new(DesktopKey.Backspace),
        ["Delete"] = new(DesktopKey.Delete),
        ["Enter"] = new(DesktopKey.Enter),
        ["Escape"] = new(DesktopKey.Escape),
        ["Tab"] = new(DesktopKey.Tab),
        ["Left"] = new(DesktopKey.Left),
        ["Right"] = new(DesktopKey.Right),
        ["Up"] = new(DesktopKey.Up),
        ["Down"] = new(DesktopKey.Down),
        ["Home"] = new(DesktopKey.Home),
        ["End"] = new(DesktopKey.End),
        ["PageUp"] = new(DesktopKey.PageUp),
        ["PageDown"] = new(DesktopKey.PageDown),
        ["F10"] = new(DesktopKey.F10),
        ["Space"] = new(DesktopKey.Character, ' '),
    };

    // Less than a case has, so what's reported is the command that didn't finish.
    private static readonly TimeSpan LongestCommand = TimeSpan.FromSeconds(10);

    private DesktopWindow Front => system.Front ?? throw new AppUseException("no window is open");

    public string Title => Front.Title;

    /// <summary>Clicks a button or the app's status item, or chooses a menu item.</summary>
    public void Press(string name)
    {
        if (system.StatusItem is { } item && !Has(name))
        {
            if (item.View.Document.Window.Status?.Name == name)
            {
                system.ClickStatusItem(item);
                return;
            }

            if (item.View.Document.FindMenuEntry(name) is not null)
            {
                ChooseMenuItem(item, name);
                return;
            }
        }

        var window = Front;
        if (window.View.Document.FindMenuEntry(name) is not null)
        {
            ChooseMenuItem(window, name);
            return;
        }

        ClickOn(window, name, Button(window, name));
    }

    /// <summary>Clicks a point in a region, measured from its top left corner.</summary>
    public void ClickAt(string name, int x, int y)
    {
        var window = Front;
        var region = Existing(window, name) as RegionElement ?? throw new AppUseException($"\"{name}\" isn't a region");
        var (width, height) = window.View.SizeOf(region);
        if (x < 0 || x >= width || y < 0 || y >= height)
            throw new AppUseException($"{x}, {y} is outside \"{name}\", which is {width} by {height}");
        var edge = region.HasFrame ? 1 : 0;
        var area = window.View.AreaOf(region);
        ClickOn(window, name, region, (area.X + edge + x, area.Y + edge + y));
    }

    /// <summary>Types, wherever the keyboard is.</summary>
    public void Type(string text)
    {
        foreach (var character in text.ReplaceLineEndings("\n"))
            system.Press(character == '\n' ? NamedKeys["Enter"] : new KeyPress(DesktopKey.Character, character));
    }

    /// <summary>Clicks a field or an area, and types in place of what it said.</summary>
    public void Fill(string name, string text)
    {
        var window = Front;
        var entry = Existing(window, name) as TextEntryElement ?? throw new AppUseException($"\"{name}\" isn't a field or an area");
        if (entry.IsReadOnly)
            throw new AppUseException($"\"{name}\" can only be read");
        if (entry is TextFieldElement && text.AsSpan().ContainsAny('\r', '\n'))
            throw new AppUseException($"\"{name}\" has one line");
        ClickOn(window, name, entry);
        PressKey("Ctrl+a");
        PressKey("Delete");
        Type(text);
    }

    /// <summary>Clicks something in a list or a grid, or double-clicks it.</summary>
    /// <param name="item">What it says, or its name.</param>
    public void Choose(string name, string item, bool opens)
    {
        if (Shelf(name) is var (panel, shelf))
        {
            if (!opens)
                throw new AppUseException($"\"{name}\" is a shelf, which only opens things");
            OpenOnShelf(panel, shelf, item);
            return;
        }

        var window = Front;
        var list = List(window, name);
        var index = window.View.ItemsOf(list).ToList().FindIndex(candidate => candidate.Name == item || candidate.Text == item);
        if (index < 0)
            throw new AppUseException($"there's no \"{item}\" in \"{name}\"");
        if (window.View.IsShown(list))
            window.View.Reveal(list, index);
        ClickOn(window, name, list, Middle(window.View.AreaOf(list, index)), opens ? 2 : 1);
    }

    /// <summary>Drags a slider's knob as near to a value as it goes.</summary>
    public void Slide(string name, double value)
    {
        var window = Front;
        var slider = Existing(window, name) as SliderElement ?? throw new AppUseException($"\"{name}\" isn't a slider");
        if (!(value >= slider.Minimum && value <= slider.Maximum))
            throw new AppUseException($"{value} isn't between {slider.Minimum} and {slider.Maximum}, which \"{name}\" goes from and to");
        var view = window.View;
        var y = Middle(view.AreaOf(slider)).Y;
        var from = PlaceToClick(window, name, slider, (view.KnobAt(slider, view.ValueOf(slider)), y));
        system.Drag(from, (window.Content.X + view.KnobAt(slider, value), from.Y));
    }

    /// <summary>Presses a key, such as <c>7</c>, <c>Enter</c>, or <c>Ctrl+W</c>.</summary>
    public void PressKey(string keys)
    {
        var (control, shift, alt) = (false, false, false);
        var key = keys;
        while (true)
        {
            if (TakeFrom(ref key, "Ctrl+"))
                control = true;
            else if (TakeFrom(ref key, "Shift+"))
                shift = true;
            else if (TakeFrom(ref key, "Alt+"))
                alt = true;
            else
                break;
        }

        if (!NamedKeys.TryGetValue(key, out var press))
        {
            if (key is not [var character])
                throw new AppUseException($"\"{keys}\" isn't a key, such as 7, Enter, or Ctrl+W");

            // The desktop hears which key it is when Ctrl or Alt is held, and what it types otherwise.
            press = new(DesktopKey.Character, control || alt ? char.ToLowerInvariant(character) : shift ? char.ToUpperInvariant(character) : character);
        }

        system.Press(press with { Control = control, Shift = shift, Alt = alt });
    }

    /// <summary>Whether the front window has something with a name, and it isn't in a pane that's out of sight.</summary>
    public bool Has(string name) =>
        system.Front is { } window && (window.View.Document.FindMenuEntry(name) is not null
            || (Find(window, name) is { } element && window.View.IsShown(element)));

    public string Text(string name)
    {
        var window = Front;
        return Existing(window, name) is LabelledElement labelled
            ? window.View.TextOf(labelled)
            : throw new AppUseException($"\"{name}\" has no text");
    }

    /// <summary>What an area has been given to show, without what's typed after it.</summary>
    public string Output(string name)
    {
        var window = Front;
        return Existing(window, name) is TextAreaElement { ShowsOutput: true } area
            ? window.View.OutputOf(area)
            : throw new AppUseException($"\"{name}\" isn't an area that shows output");
    }

    /// <summary>Waits for the commands that windows are running.</summary>
    public void Wait()
    {
        if (!system.WaitForCommands(LongestCommand))
            throw new AppUseException($"a command was still running after {LongestCommand.TotalSeconds:0} seconds");
    }

    public bool IsChecked(string name)
    {
        var window = Front;
        return window.View.Document.FindMenuEntry(name) is not null
            ? window.View.IsMenuChecked(name)
            : window.View.IsChecked(Button(window, name));
    }

    public bool IsDisabled(string name)
    {
        var window = Front;
        return window.View.Document.FindMenuEntry(name) is not null
            ? IsMenuItemDisabled(window.View, name)
            : window.View.IsDisabled(Existing(window, name));
    }

    /// <summary>What each thing in a list, a grid, or a shelf says.</summary>
    public IReadOnlyList<string> Items(string name)
    {
        if (Shelf(name) is var (panel, shelf))
            return [.. panel.View.ItemsOf(shelf).Select(item => item.Text)];

        var window = Front;
        return [.. window.View.ItemsOf(List(window, name)).Select(item => item.Text)];
    }

    /// <summary>What's chosen in a list or a grid, by what it says, or <see langword="null"/>.</summary>
    public string? Chosen(string name)
    {
        var window = Front;
        var list = List(window, name);
        return window.View.ChosenIn(list) is { } index ? window.View.ItemsOf(list)[index].Text : null;
    }

    /// <summary>What a slider or a progress bar is at.</summary>
    public double Value(string name)
    {
        var window = Front;
        return window.View.ValueOf(Existing(window, name) as RangeElement ?? throw new AppUseException($"\"{name}\" isn't a slider or a progress bar"));
    }

    // The one thing that isn't in the window in front.
    private (DesktopWindow Panel, ShelfElement Shelf)? Shelf(string name) =>
        system.Panel is { } panel && panel.View.Document.Find(name) is ShelfElement shelf ? (panel, shelf) : null;

    private void OpenOnShelf(DesktopWindow panel, ShelfElement shelf, string item)
    {
        var index = panel.View.ItemsOf(shelf).ToList().FindIndex(candidate => candidate.Text == item);
        if (index < 0)
            throw new AppUseException($"there's no \"{item}\" on \"{shelf.Name}\"");
        if (panel.View.PlaceOf(shelf, index) is not { } place)
            throw new AppUseException($"there's no room for \"{item}\" on \"{shelf.Name}\"");
        var (x, y) = Middle(place);
        system.Click(panel.Content.X + x, panel.Content.Y + y);
    }

    private void ChooseMenuItem(DesktopWindow window, string name)
    {
        if (window.View.Document.FindMenuEntry(name) is not MenuItem)
            throw new AppUseException($"\"{name}\" is a menu, not something in one");
        if (IsMenuItemDisabled(window.View, name))
            throw new AppUseException($"\"{name}\" is disabled");
        system.ChooseMenuItem(window, name);
    }

    private static bool TakeFrom(ref string keys, string held)
    {
        if (!keys.StartsWith(held, StringComparison.Ordinal) || keys.Length == held.Length)
            return false;
        keys = keys[held.Length..];
        return true;
    }

    private static (int X, int Y) Middle(Rect area) => (area.X + (area.Width / 2), area.Y + (area.Height / 2));

    private static ItemsElement List(DesktopWindow window, string name) =>
        Existing(window, name) as ItemsElement ?? throw new AppUseException($"\"{name}\" isn't a list or a grid");

    private void ClickOn(DesktopWindow window, string name, InterfaceElement control, (int X, int Y)? at = null, int times = 1)
    {
        var (x, y) = PlaceToClick(window, name, control, at ?? Middle(window.View.AreaOf(control)));
        system.Click(x, y, times);
    }

    /// <summary>Where a point in a control is on the screen, once it's sure that a person could use the control there.</summary>
    private static (int X, int Y) PlaceToClick(DesktopWindow window, string name, InterfaceElement control, (int X, int Y) at)
    {
        var view = window.View;
        if (!view.IsShown(control))
            throw new AppUseException($"\"{name}\" isn't in the pane that's shown");
        if (view.IsDisabled(control))
            throw new AppUseException($"\"{name}\" is disabled");
        var top = view.ControlAt(at.X, at.Y);
        if (top is not null && top != control)
            throw new AppUseException($"\"{name}\" is behind \"{top.Name}\"");

        var (x, y) = (at.X + window.Content.X, at.Y + window.Content.Y);
        return top is not null && !window.Grip.Contains(x, y) && SimulatedSystem.CanReach(x, y)
            ? (x, y)
            : throw new AppUseException($"\"{name}\" is where it can't be clicked");
    }

    private static InterfaceElement? Find(DesktopWindow window, string name)
    {
        var named = window.View.Document.Find(name);
        if (!window.IsAlert || named is TextElement or TextFieldElement)
            return named;
        return window.View.Document.Elements.OfType<ButtonElement>().FirstOrDefault(button => window.View.TextOf(button) == name);
    }

    private static InterfaceElement Existing(DesktopWindow window, string name) =>
        Find(window, name) ?? throw new AppUseException(window.IsAlert
            ? $"there's nothing called \"{name}\" in the alert that's open, \"{window.View.TextOf((LabelledElement)window.View.Document.Find("heading")!)}\""
            : $"there's nothing called \"{name}\" in {window.Title}");

    private static ButtonElement Button(DesktopWindow window, string name) =>
        Existing(window, name) as ButtonElement ?? throw new AppUseException($"\"{name}\" isn't a button or a menu item");

    // An item can't be reached while any menu it's in is turned off.
    private static bool IsMenuItemDisabled(InterfaceView view, string name)
    {
        return view.Document.Menus.Any(menu => IsOff(menu, false));

        bool IsOff(MenuEntry entry, bool isOutsideOff)
        {
            var own = entry switch
            {
                MenuItem item => item.Name,
                InterfaceMenu menu => menu.Name,
                _ => null,
            };
            var isOff = isOutsideOff || (own is not null && view.IsMenuDisabled(own));
            return own == name ? isOff : entry is InterfaceMenu inner && inner.Entries.Any(child => IsOff(child, isOff));
        }
    }
}
