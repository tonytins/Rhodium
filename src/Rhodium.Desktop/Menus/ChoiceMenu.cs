using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>
/// What a popup has to choose from, open over it with the chosen line where the button is. It has the mouse and the keyboard until it's
/// done with, and scrolls when there's more than it has room for.
/// </summary>
internal sealed class ChoiceMenu
{
    /// <summary>The most lines it shows at once.</summary>
    public const int MostRows = 16;

    private const int RowHeight = DesktopLook.MenuRowHeight;
    private const int MostWidth = 420;

    // The menu's text goes where the button's was, so its edge is further left.
    private const int Outside = OpenMenu.TextLeft - PopupControl.TextLeft;

    // How far the mouse can go before letting go of it chooses what it's over, rather than leaving the menu open.
    private const int Drift = 4;

    private readonly PopupControl popup;
    private readonly IReadOnlyList<InterfaceItem> items;
    private readonly Rect button;

    // Where the button that opened it went down, until it comes up.
    private (int X, int Y)? openedFrom;

    /// <param name="inside">What the system's bar leaves of the screen.</param>
    /// <param name="heldAt">Where the mouse is, when its button is still down from opening this.</param>
    public ChoiceMenu(DesktopWindow window, PopupControl popup, ITypeface typeface, Rect inside, (int X, int Y)? heldAt)
    {
        Window = window;
        this.popup = popup;
        items = popup.Items;
        openedFrom = heldAt;
        button = ButtonNow;
        Lines = [.. items.Select((item, index) => new MenuLine(item.Text) { Checked = () => index == popup.Chosen })];
        Lit = popup.Chosen ?? 0;

        var longest = 0;
        foreach (var item in items)
            longest = Math.Max(longest, typeface.Measure(item.Text, OpenMenu.TextSize));
        var room = inside.Height - 1 - (OpenMenu.Ends * 2);
        var rows = Math.Clamp(room / RowHeight, 1, Math.Min(MostRows, items.Count));
        var bar = rows < items.Count ? ScrollBar.Width : 0;
        var width = Math.Max(button.Width + Outside, Math.Min(MostWidth, OpenMenu.TextLeft + longest + OpenMenu.TextRight + bar));
        width = Math.Min(width, inside.Width);
        var height = (rows * RowHeight) + (OpenMenu.Ends * 2);

        // The chosen line is in the middle, unless it's near an end.
        var offset = Math.Clamp((Lit * RowHeight) - ((rows - 1) * RowHeight / 2), 0, (items.Count - rows) * RowHeight);
        var y = button.Y + ((button.Height - RowHeight) / 2) - (Lit * RowHeight) + offset - OpenMenu.Ends;
        Area = new Rect(
            Math.Clamp(button.X - Outside, inside.X, inside.Right - width),
            Math.Clamp(y, inside.Y, Math.Max(inside.Y, inside.Bottom - height - 1)),
            width,
            height);
        Bar.Arrange(Inside, items.Count * RowHeight, Inside.Height, corner: default);
        Bar.ScrollTo(offset);
    }

    public DesktopWindow Window { get; }

    public IReadOnlyList<MenuLine> Lines { get; }

    public Rect Area { get; }

    /// <summary>Where its lines are seen, with the bar at their right.</summary>
    public Rect Inside => Area with { Y = Area.Y + OpenMenu.Ends, Height = Area.Height - (OpenMenu.Ends * 2) };

    public ScrollBar Bar { get; } = new();

    /// <summary>The line that's lit, or -1.</summary>
    public int Lit { get; private set; }

    /// <summary>Whether something was chosen, or someone thought better of it.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>Whether what it was opened over is still there, as it was.</summary>
    public bool IsStillFor => popup.Items == items && Window.View.CanChooseIn(popup) && ButtonNow == button;

    private Rect ButtonNow => popup.Area.Offset(Window.Content.X, Window.Content.Y);

    /// <summary>Where a line is on the screen, which can be past an end.</summary>
    public Rect RowAt(int index) =>
        new(Area.X, Inside.Y + (index * RowHeight) - Bar.Offset, Area.Width - (Bar.IsShown ? ScrollBar.Width : 0), RowHeight);

    /// <summary>Scrolls until a line can be clicked.</summary>
    public void Reveal(int index) => Bar.Reveal(index * RowHeight, RowHeight);

    public void PointerDown(int x, int y)
    {
        if (!Area.Contains(x, y))
            IsFinished = true;
        else if (Bar.Track.Contains(x, y))
            Bar.PointerDown(y);
        else
            Lit = At(x, y);
    }

    /// <summary>The mouse moved, with its button down or not.</summary>
    public void PointerMoved(int x, int y)
    {
        if (Bar.IsHeld)
            Bar.PointerMoved(y);
        else
            Lit = At(x, y);
    }

    /// <summary>The button came up, which chooses the line that's there. One that only opened the menu leaves it open.</summary>
    public void PointerUp(int x, int y)
    {
        var from = openedFrom;
        openedFrom = null;
        if (from is var (startX, startY) && Math.Abs(x - startX) <= Drift && Math.Abs(y - startY) <= Drift)
            return;
        if (Bar.IsHeld)
            Bar.Release();
        else if (At(x, y) is >= 0 and var index)
            Finish(index);
        else if (from is not null && !Area.Contains(x, y))
            IsFinished = true;
    }

    public void Wheel(int x, int y, int distance)
    {
        if (Area.Contains(x, y) && !Bar.IsHeld && Bar.ScrollBy(distance))
            Lit = At(x, y);
    }

    public void Press(KeyPress key)
    {
        switch (key)
        {
            case { Key: DesktopKey.Escape or DesktopKey.Tab or DesktopKey.F10 }:
                IsFinished = true;
                break;
            case { Key: DesktopKey.Enter } or { Key: DesktopKey.Character, Character: ' ' }:
                Finish(Lit < 0 ? null : Lit);
                break;
            case { Key: DesktopKey.Up }:
                Light(Lit <= 0 ? items.Count - 1 : Lit - 1);
                break;
            case { Key: DesktopKey.Down }:
                Light((Lit + 1) % items.Count);
                break;
            case { Key: DesktopKey.Home }:
                Light(0);
                break;
            case { Key: DesktopKey.End }:
                Light(items.Count - 1);
                break;
            case { Key: DesktopKey.Character, Control: false, Alt: false }:
                if (popup.StartingWith(key.Character, Lit < 0 ? null : Lit) is { } found)
                    Light(found);
                break;
        }
    }

    private void Light(int index)
    {
        Lit = index;
        Reveal(index);
    }

    private int At(int x, int y)
    {
        if (!Inside.Contains(x, y) || Bar.Track.Contains(x, y))
            return -1;
        var index = (y - Inside.Y + Bar.Offset) / RowHeight;
        return index < items.Count ? index : -1;
    }

    private void Finish(int? index)
    {
        IsFinished = true;
        if (index is { } chosen && IsStillFor)
            popup.Choose(chosen);
    }
}
