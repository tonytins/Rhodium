using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;

namespace Rhodium.Desktop.Automation;

/// <summary>Gives the desktop a frame with the mouse at a point, and passes on whatever that changes.</summary>
public delegate void HandsFrame(int x, int y, bool isButtonDown, IReadOnlyList<KeyPress> keys);

/// <summary>
/// The mouse and keyboard of something that isn't a person: an app's test, or a computer that's connected. What it does goes through
/// <see cref="DesktopSession.Update"/>, as a person's does, so the same rules decide who hears of it.
/// </summary>
public sealed class DesktopHands(DesktopSession session, HandsFrame frame)
{
    private (int X, int Y) pointer;

    /// <summary>Clicks a point on the screen. Twice makes a double click, and two calls never do.</summary>
    public void Click(int x, int y, int times = 1)
    {
        session.ForgetClicks();
        pointer = (x, y);
        for (var time = 0; time < times; time++)
        {
            Update(isButtonDown: true);
            Update(isButtonDown: false);
        }

        session.ForgetClicks();
    }

    /// <summary>Holds the mouse button down at one point, and lets go of it at another.</summary>
    public void Drag((int X, int Y) from, (int X, int Y) to)
    {
        session.ForgetClicks();
        pointer = from;
        Update(isButtonDown: true);
        pointer = to;
        Update(isButtonDown: true);
        Update(isButtonDown: false);
        session.ForgetClicks();
    }

    /// <summary>Presses a key by its name, such as <c>7</c>, <c>Enter</c>, or <c>Ctrl+W</c>.</summary>
    /// <exception cref="WindowUseException">It isn't a key.</exception>
    public void Press(string key) => Press(KeyNames.Read(key));

    /// <summary>Types, wherever the keyboard is. A line break is Enter.</summary>
    public void Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var character in text.ReplaceLineEndings("\n"))
            Press(character == '\n' ? new KeyPress(DesktopKey.Enter) : new KeyPress(DesktopKey.Character, character));
    }

    /// <summary>Clicks a status item in the menu bar.</summary>
    public void ClickStatusItem(DesktopWindow item)
    {
        var place = session.PlaceOf(item);
        Click(place.X + (place.Width / 2), place.Y + (place.Height / 2));
    }

    /// <summary>Chooses one of a window's own menu items, or a status item's.</summary>
    internal void ChooseMenuItem(DesktopWindow window, string name)
    {
        window.ReportMenu(name);
        Update(isButtonDown: false);
    }

    /// <summary>Clicks a line of what a popup has open, once it can be seen.</summary>
    internal void ClickChoice(int index)
    {
        if (session.Choices is not { } open)
            throw new WindowUseException("it didn't open");
        open.Reveal(index);
        var row = open.RowAt(index);
        Click(row.X + (row.Width / 2), row.Y + (row.Height / 2));
    }

    /// <summary>Whether a click at a point would land on a window, rather than on something over it or off the screen.</summary>
    internal bool CanReach(DesktopWindow window, int x, int y) => session.CanReach(window, x, y);

    // The mouse stays where the person has it. Moving it back to the last click would light the line under it in an open menu.
    private void Press(KeyPress key)
    {
        pointer = session.Pointer;
        Update(isButtonDown: false, key);
    }

    private void Update(bool isButtonDown, params KeyPress[] keys) => frame(pointer.X, pointer.Y, isButtonDown, keys);
}
