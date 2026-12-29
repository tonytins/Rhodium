using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views;

/// <summary>
/// An interface in use: what its document says, and what's changed since, such as a button that's checked or held down.
/// It's told what the mouse and keyboard did, and answers with the button that was pressed, if one was.
/// </summary>
public sealed class InterfaceView
{
    /// <summary>How long a button looks held down after a key presses it, so it can be seen.</summary>
    public static readonly TimeSpan KeyFlash = TimeSpan.FromSeconds(0.12);

    private readonly ITypeface typeface;
    private readonly string[] texts;
    private readonly bool[] isChecked;
    private readonly bool[] isDisabled;
    private readonly ButtonElement[] buttons;
    private readonly HashSet<string> checkedMenus = new(StringComparer.Ordinal);
    private readonly HashSet<string> disabledMenus = new(StringComparer.Ordinal);
    private Rect[]? areas;
    private ButtonElement? held;
    private bool isPointerOnHeld;
    private ButtonElement? flashed;
    private TimeSpan flashEnds;

    public InterfaceView(InterfaceDocument document, ITypeface typeface)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(typeface);
        Document = document;
        this.typeface = typeface;
        texts = [.. document.Elements.Select(element => element is LabelledElement labelled ? labelled.Text : "")];
        isChecked = new bool[texts.Length];
        isDisabled = new bool[texts.Length];
        buttons = [.. document.Elements.OfType<ButtonElement>()];
        Width = document.Window.Width;
        Height = document.Window.Height;
    }

    public InterfaceDocument Document { get; }

    /// <summary>How wide it is now, since its window can be resized.</summary>
    public int Width { get; private set; }

    /// <summary>How tall it is now.</summary>
    public int Height { get; private set; }

    /// <summary>The button the keyboard is on, if Tab has put it on one.</summary>
    public ButtonElement? Focused { get; private set; }

    /// <summary>Whether something changed how it looks since this was last cleared.</summary>
    public bool NeedsDrawing { get; set; } = true;

    /// <summary>Where an element is, from the top left of the window's content.</summary>
    public Rect AreaOf(InterfaceElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        areas ??= InterfaceLayout.Arrange(Document, Width, Height, TextOf, typeface);
        return areas[element.Index];
    }

    /// <summary>What an element says now.</summary>
    public string TextOf(LabelledElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return texts[element.Index];
    }

    public void SetText(LabelledElement element, string text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(text);
        if (texts[element.Index] == text)
            return;

        texts[element.Index] = text;
        areas = null; // Its height may have changed, and with it, where everything below goes.
        NeedsDrawing = true;
    }

    public bool IsChecked(ButtonElement button)
    {
        ArgumentNullException.ThrowIfNull(button);
        return isChecked[button.Index];
    }

    public void SetChecked(ButtonElement button, bool value)
    {
        ArgumentNullException.ThrowIfNull(button);
        NeedsDrawing |= isChecked[button.Index] != value;
        isChecked[button.Index] = value;
    }

    public bool IsDisabled(ButtonElement button)
    {
        ArgumentNullException.ThrowIfNull(button);
        return isDisabled[button.Index];
    }

    /// <summary>Turns a button off or on. One that's turned off gives up the keyboard and the mouse.</summary>
    public void SetDisabled(ButtonElement button, bool value)
    {
        ArgumentNullException.ThrowIfNull(button);
        NeedsDrawing |= isDisabled[button.Index] != value;
        isDisabled[button.Index] = value;
        if (!value)
            return;

        if (Focused == button)
            Focused = null;
        if (held == button)
            held = null;
    }

    /// <summary>Changes how much room it has.</summary>
    public void Resize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        if ((width, height) == (Width, Height))
            return;

        (Width, Height) = (width, height);
        areas = null;
        NeedsDrawing = true;
    }

    /// <summary>Whether a menu item has a check mark, by its name.</summary>
    public bool IsMenuChecked(string name) => checkedMenus.Contains(name);

    public void SetMenuChecked(string name, bool value) =>
        NeedsDrawing |= value ? checkedMenus.Add(name) : checkedMenus.Remove(name);

    /// <summary>Whether a menu item, or a submenu, is turned off, by its name.</summary>
    public bool IsMenuDisabled(string name) => disabledMenus.Contains(name);

    public void SetMenuDisabled(string name, bool value) =>
        NeedsDrawing |= value ? disabledMenus.Add(name) : disabledMenus.Remove(name);

    /// <summary>Whether a button looks pushed in.</summary>
    public bool IsDown(ButtonElement button) => (held == button && isPointerOnHeld) || flashed == button;

    /// <summary>The mouse button went down at a point in the content.</summary>
    public void PointerDown(int x, int y)
    {
        held = ButtonAt(x, y);
        isPointerOnHeld = held is not null;
        if (held is null)
            return;

        LeaveFocus(held);
        NeedsDrawing = true;
    }

    /// <summary>The mouse moved, with its button still down.</summary>
    public void PointerMoved(int x, int y)
    {
        if (held is null)
            return;

        var isOn = ButtonAt(x, y) == held;
        NeedsDrawing |= isOn != isPointerOnHeld;
        isPointerOnHeld = isOn;
    }

    /// <summary>The mouse button came up. Letting go anywhere but the button changes nothing.</summary>
    /// <returns>The button that was pressed.</returns>
    public ButtonElement? PointerUp(int x, int y)
    {
        PointerMoved(x, y);
        var pressed = isPointerOnHeld ? held : null;
        ReleasePointer();
        return pressed;
    }

    /// <summary>Lets go of a button without pressing it.</summary>
    public void ReleasePointer()
    {
        NeedsDrawing |= held is not null;
        held = null;
        isPointerOnHeld = false;
    }

    /// <summary>Gives it a key.</summary>
    /// <returns>The button that was pressed.</returns>
    public ButtonElement? Press(KeyPress key, TimeSpan now)
    {
        if (key.Control || key.Alt)
            return null;

        if (key.Key == DesktopKey.Tab)
        {
            MoveFocus(key.Shift ? -1 : 1);
            return null;
        }

        if (PressedBy(key) is not { } button || isDisabled[button.Index])
            return null;

        LeaveFocus(button);
        flashed = button;
        flashEnds = now + KeyFlash;
        NeedsDrawing = true;
        return button;
    }

    /// <summary>Lets a button that a key pressed come back up, once it's been seen.</summary>
    public void Tick(TimeSpan now)
    {
        if (flashed is null || now < flashEnds)
            return;
        flashed = null;
        NeedsDrawing = true;
    }

    // The button the keyboard is on comes first for the keys that press what's focused.
    private ButtonElement? PressedBy(KeyPress key) => key.Key switch
    {
        DesktopKey.Enter => Focused ?? Array.Find(buttons, button => button.IsDefault),
        DesktopKey.Character when key.Character == ' ' => Focused,
        DesktopKey.Character => WithKey(new ButtonKey(key.Character)),
        DesktopKey.Escape => WithKey(new ButtonKey(NamedKey.Escape)),
        DesktopKey.Backspace => WithKey(new ButtonKey(NamedKey.Backspace)),
        DesktopKey.Delete => WithKey(new ButtonKey(NamedKey.Delete)),
        _ => null,
    };

    private ButtonElement? WithKey(ButtonKey key) => Array.Find(buttons, button => button.Keys.Contains(key));

    // Once someone goes back to typing or clicking, Enter should answer again. Otherwise a button they tabbed to earlier,
    // such as one that clears everything, would still take it.
    private void LeaveFocus(ButtonElement pressed)
    {
        if (Focused != pressed)
            Focused = null;
    }

    private void MoveFocus(int step)
    {
        var from = Focused is null ? (step > 0 ? -1 : buttons.Length) : Array.IndexOf(buttons, Focused);
        for (var tried = 0; tried < buttons.Length; tried++)
        {
            from = (from + step + buttons.Length) % buttons.Length;
            if (isDisabled[buttons[from].Index])
                continue;

            Focused = buttons[from];
            NeedsDrawing = true;
            return;
        }
    }

    // The last one in the document is drawn on top, so it's found first.
    private ButtonElement? ButtonAt(int x, int y)
    {
        for (var index = buttons.Length - 1; index >= 0; index--)
        {
            if (AreaOf(buttons[index]).Contains(x, y))
                return isDisabled[buttons[index].Index] ? null : buttons[index];
        }

        return null;
    }
}
