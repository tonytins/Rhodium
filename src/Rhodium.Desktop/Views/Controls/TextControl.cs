using System.Text;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>
/// A text field or a text area. A field is one line that slides sideways to keep the caret in view, and an area wraps and
/// scrolls.
/// </summary>
/// <remarks>
/// An area can also show output: what code appends, followed by what's typed. The two are one text, so they wrap, scroll, and are
/// selected together, but only what's typed can be changed. What the keys that aren't for typing do there is the app's business.
/// </remarks>
internal sealed class TextControl : Control
{
    /// <summary>The room between a field's edge and its text, the edge included.</summary>
    public const int Sides = 8;

    /// <summary>The room above an area's text, and below it.</summary>
    public const int Ends = 6;

    /// <summary>How many lines an area shows when nothing gives it a height.</summary>
    public const int DefaultLines = 5;

    private const char Hidden = '•';

    private readonly EditedText edited;
    private readonly ColoredText colors = new();
    private TextFlow? flow;
    private int visibleLeft;
    private string before;
    private int? goalX;
    private bool isSelecting;
    private Rect corner;
    private int linesKept;

    // How far the caret was from the end when the mouse went down on output, to go back to if nothing is selected.
    private int? caretFromEnd;

    public TextControl(TextEntryElement element, IControlHost host)
        : base(element, host)
    {
        edited = new EditedText(element.Text, element.MaximumLength);
        before = element.Text;
        Size = DesktopLook.Size(element.Style?.FontSize);
        Typeface = DesktopLook.Font(element.Style, host.Typeface);
        if (ShowsOutput)
            edited.MoveTo(element.Text.Length, extend: false);
    }

    public TextEntryElement Entry => (TextEntryElement)Element;

    public int Size { get; }

    public ITypeface Typeface { get; }

    public ScrollBar Bar { get; } = new();

    /// <summary>All of its text, output included.</summary>
    public string Text => edited.Text;

    /// <summary>What's typed in it.</summary>
    public string Typed => edited.Typed;

    /// <summary>Whether it shows output, followed by what's typed.</summary>
    public bool ShowsOutput => Entry is TextAreaElement { ShowsOutput: true };

    /// <summary>What each part of its output is for.</summary>
    public ColoredText Colors => colors;

    /// <summary>Whether it hears of the keys that are the app's business.</summary>
    private bool PassesKeys => ShowsOutput && !Entry.IsReadOnly;

    /// <summary>Whether Tab is one of its keys, rather than the way to the next control. Shift+Tab always leaves.</summary>
    public bool TakesTab => PassesKeys;

    /// <summary>Whether Ctrl+C is for the app now, since there's nothing to copy.</summary>
    public bool TakesCopy => PassesKeys && !edited.HasSelection;

    /// <summary>What's seen, which hides what's in a secure field.</summary>
    public string Shown => Entry is TextFieldElement { IsSecure: true } ? new string(Hidden, Text.Length) : Text;

    public bool IsField => Entry is TextFieldElement;

    /// <summary>Whether it's the field in the title bar.</summary>
    public bool IsInToolbar => Entry is TextFieldElement { IsInToolbar: true };

    public int Caret => edited.Caret;

    /// <summary>
    /// Where the block that marks where typing goes is, or <see langword="null"/> while what's typed is selected. Selecting output
    /// doesn't move it.
    /// </summary>
    public int? BlockCaret => edited.IsSelectionFixed || Caret < edited.Start ? Text.Length : edited.HasSelection ? null : Caret;

    public (int Start, int End) Selection => (edited.SelectionStart, edited.SelectionEnd);

    /// <summary>Where its text is seen.</summary>
    public Rect Inside => IsField
        ? new Rect(Area.X + Sides, Area.Y + 1, Math.Max(0, Area.Width - (Sides * 2)), Math.Max(0, Area.Height - 2))
        : Frameless.Inset(Sides - 1, Ends - 1) with { Width = Math.Max(0, TextWidth) };

    /// <summary>How far left a field's text has slid.</summary>
    public int Slide => visibleLeft;

    /// <summary>An area's lines.</summary>
    public TextFlow Flow => flow!;

    private int LineHeight => Typeface.LineHeight(Size);

    private Rect Frameless => Entry is TextAreaElement { HasFrame: false } ? Area : Area.Inset(1);

    private int TextWidth => Frameless.Width - ((Sides - 1) * 2) - (Bar.IsShown ? ScrollBar.Width : 0);

    public override int HeightAt(int width) =>
        IsField ? DesktopLook.ButtonHeight : (DefaultLines * LineHeight) + (Ends * 2);

    /// <summary>Changes what it says from code, which reports nothing and can't be undone.</summary>
    /// <returns>Whether that's different.</returns>
    public bool SetText(string value)
    {
        value = IsField ? OneLine(value) : value.ReplaceLineEndings("\n");
        before = value;
        if (value == Typed)
            return false;

        var wasAtEnd = Bar.IsAtEnd;
        edited.Set(value);
        goalX = null;
        if (ShowsOutput)
            edited.MoveTo(Text.Length, extend: false);
        Wrap();
        if (ShowsOutput || (Entry is TextAreaElement { Follows: true } && wasAtEnd))
            Bar.ScrollTo(int.MaxValue);
        return true;
    }

    /// <summary>Adds to its output, dropping the oldest lines past the most it keeps. It stays where someone scrolled to.</summary>
    public void Append(IReadOnlyList<(string Text, ColorRole? Role)> parts)
    {
        StringBuilder added = new();
        foreach (var (text, role) in parts)
        {
            var printable = Printable(text);
            added.Append(printable);
            colors.Add(printable.Length, role);
            linesKept += printable.AsSpan().Count('\n');
        }

        var wasAtEnd = Bar.IsAtEnd;
        edited.AddFixed(added.ToString());
        Wrap();

        var offset = Bar.Offset;
        if (linesKept - ((TextAreaElement)Entry).MaximumLines is > 0 and var extra)
        {
            var length = 0;
            for (var line = 0; line < extra; line++)
                length = Text.IndexOf('\n', length) + 1;
            linesKept -= extra;
            offset -= (flow?.LineOf(length) ?? 0) * LineHeight;
            Drop(length);
        }

        Bar.ScrollTo(wasAtEnd ? int.MaxValue : offset);
        Host.Redraw();
    }

    /// <summary>Removes all of its output, and leaves what's typed.</summary>
    public void ClearOutput()
    {
        linesKept = 0;
        Drop(edited.Start);
        Host.Redraw();
    }

    private void Drop(int length)
    {
        colors.Drop(length);
        edited.DropFixed(length);
        Wrap();
    }

    public bool Can(EditCommand command, Clipboard clipboard) => command switch
    {
        EditCommand.Undo => !Entry.IsReadOnly && edited.CanUndo,
        EditCommand.Redo => !Entry.IsReadOnly && edited.CanRedo,
        EditCommand.Cut => !Entry.IsReadOnly && CanCopy && !edited.IsSelectionFixed,
        EditCommand.Copy => CanCopy,
        EditCommand.Paste => !Entry.IsReadOnly && clipboard.Text.Length > 0,
        _ => Text.Length > 0,
    };

    public void Do(EditCommand command, Clipboard clipboard)
    {
        if (!Can(command, clipboard))
            return;
        if (command == EditCommand.Paste && PassesKeys)
        {
            PasteLine(Printable(clipboard.Text));
            return;
        }

        if (command is EditCommand.Cut or EditCommand.Copy)
            clipboard.Text = edited.Selected;
        var hasChanged = command switch
        {
            EditCommand.Undo => edited.Undo(),
            EditCommand.Redo => edited.Redo(),
            EditCommand.Cut => edited.DeleteSelection(),
            EditCommand.Paste => edited.Insert(Printable(clipboard.Text)),
            _ => false,
        };
        if (command == EditCommand.SelectAll)
            edited.SelectAll();

        // The selection has done its job, and while it's there, Ctrl+C can't mean anything else.
        if (command == EditCommand.Copy && PassesKeys)
            edited.MoveTo(Text.Length, extend: false);
        Edited(hasChanged, showsCaret: command is not (EditCommand.SelectAll or EditCommand.Copy));
    }

    public override void KeyboardCame(bool isFromKeyboard)
    {
        before = Typed;
        if (isFromKeyboard && IsField)
            edited.SelectAll();

        // A click is about to move the caret itself, and text that's only read stays where it is.
        if (isFromKeyboard && !Entry.IsReadOnly)
            ShowCaret();
    }

    // What's typed in the title bar only counts once Enter is pressed. Anywhere else, it stays.
    public override void KeyboardLeft()
    {
        if (IsInToolbar)
            GoBack();
        else if (IsField)
            edited.MoveTo(edited.Caret, extend: false);
    }

    public override void PointerDown(int x, int y, int clicks)
    {
        if (Bar.Track.Contains(x, y))
        {
            Bar.PointerDown(y);
            Host.Redraw();
            return;
        }

        goalX = null;
        if (clicks == 2)
        {
            edited.SelectWord(PositionAt(x, y));
        }
        else
        {
            if (ShowsOutput)
                caretFromEnd = Text.Length - (BlockCaret ?? Caret);
            edited.Point(PositionAt(x, y));
            isSelecting = true;
        }

        Host.Redraw();
    }

    public override void PointerMoved(int x, int y)
    {
        if (Bar.PointerMoved(y))
            Host.Redraw();
        if (!isSelecting || PositionAt(x, y) is var position && position == edited.Caret)
            return;
        edited.MoveTo(position, extend: true);
        ShowCaret();
        Host.Redraw();
    }

    public override void PointerLost()
    {
        isSelecting = false;
        if (caretFromEnd is { } distance && !edited.HasSelection && Caret < edited.Start)
        {
            edited.MoveTo(Text.Length - distance, extend: false);
            Host.Redraw();
        }

        caretFromEnd = null;
        if (Bar.IsHeld)
            Host.Redraw();
        Bar.Release();
    }

    public override bool Scroll(int distance)
    {
        if (Bar.ScrollBy(distance))
            Host.Redraw();
        return Bar.IsShown;
    }

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Key is DesktopKey.Character && !(key.Control && PassesKeys))
            return !key.Control && !Entry.IsReadOnly && !char.IsControl(key.Character) && Type(key.Character.ToString());
        if (PassesKeys && PassOn(key))
            return true;
        if (key.Key == DesktopKey.Escape)
            return IsField && GoBack();
        if (key.Key == DesktopKey.Enter && IsField)
        {
            Submit();
            return true;
        }

        if (key.Key is DesktopKey.Enter or DesktopKey.Backspace or DesktopKey.Delete)
        {
            if (Entry.IsReadOnly)
                return false;
            return key.Key switch
            {
                DesktopKey.Enter => Type("\n"),
                DesktopKey.Backspace => Edited(edited.DeleteBackward()),
                _ => Edited(edited.DeleteForward()),
            };
        }

        return IsField ? MoveInField(key) : MoveInArea(key);
    }

    protected override void Arranged(Rect corner)
    {
        this.corner = corner;
        Wrap();
        if (IsField)
            ShowCaret();
    }

    private bool CanCopy => edited.HasSelection && Entry is not TextFieldElement { IsSecure: true };

    private void Submit()
    {
        before = Typed;
        Host.Report(new ViewEvent(Element.Name!, ViewEventKind.Submitted) { Text = Typed });
    }

    // What the keys that don't edit do beside output isn't up to an area: which line came before, or what's running.
    private bool PassOn(KeyPress key)
    {
        if (key is { Key: DesktopKey.Enter, Control: false })
        {
            Submit();
            return true;
        }

        if (key.Key is DesktopKey.Home or DesktopKey.End && key.Control && !key.Shift)
        {
            if (Bar.ScrollTo(key.Key == DesktopKey.Home ? 0 : int.MaxValue))
                Host.Redraw();
            return true;
        }

        if (key.Key is DesktopKey.PageUp or DesktopKey.PageDown && !key.Shift)
        {
            var page = Math.Max(1, (Inside.Height / LineHeight) - 1) * LineHeight;
            if (Bar.ScrollBy(key.Key == DesktopKey.PageUp ? -page : page))
                Host.Redraw();
            return true;
        }

        var name = key switch
        {
            { Shift: true } => null,
            { Key: DesktopKey.Character, Character: 'c', Control: true } => "Ctrl+C",
            { Key: DesktopKey.Character } => null,
            { Key: DesktopKey.Up or DesktopKey.Down or DesktopKey.Tab or DesktopKey.Escape, Control: false } => key.Key.ToString(),
            _ => null,
        };
        if (name is null)
            return false;
        Host.Report(new ViewEvent(Element.Name!, ViewEventKind.Key) { Key = name, Text = Typed });
        return true;
    }

    // A line goes in where the caret is, without the break it was copied with. Several are the app's to decide about, since each
    // would be entered.
    private void PasteLine(string text)
    {
        text = text.TrimEnd('\n');
        if (text.Contains('\n'))
            Host.Report(new ViewEvent(Element.Name!, ViewEventKind.Pasted) { Text = text });
        else
            Edited(edited.Insert(text));
    }

    /// <summary>Puts back what a field said when the keyboard came to it.</summary>
    /// <returns>Whether it said anything else.</returns>
    private bool GoBack()
    {
        if (Typed == before)
            return false;
        edited.ReplaceAll(before);
        return Edited(hasChanged: true);
    }

    private bool Type(string text)
    {
        return Edited(edited.Insert(text, TextChangeKind.Typing));
    }

    // Every edit and move ends here. It always answers that the key was used, even when there was nothing left to delete.
    private bool Edited(bool hasChanged, bool showsCaret = true)
    {
        goalX = null;
        if (hasChanged)
        {
            Wrap();
            Host.Report(new ViewEvent(Element.Name!, ViewEventKind.Changed) { Text = Typed });
        }

        if (showsCaret)
            ShowCaret();
        Host.Redraw();
        return true;
    }

    private bool MoveInField(KeyPress key)
    {
        switch (key.Key)
        {
            case DesktopKey.Home or DesktopKey.Up:
                edited.MoveTo(0, key.Shift);
                break;
            case DesktopKey.End or DesktopKey.Down:
                edited.MoveTo(Text.Length, key.Shift);
                break;
            default:
                if (!MoveSideways(key))
                    return false;
                break;
        }

        return Edited(hasChanged: false);
    }

    private bool MoveSideways(KeyPress key)
    {
        switch (key.Key)
        {
            case DesktopKey.Left when key.Control:
                edited.WordLeft(key.Shift);
                return true;
            case DesktopKey.Right when key.Control:
                edited.WordRight(key.Shift);
                return true;
            case DesktopKey.Left:
                edited.Left(key.Shift);
                return true;
            case DesktopKey.Right:
                edited.Right(key.Shift);
                return true;
            default:
                return false;
        }
    }

    private bool MoveInArea(KeyPress key)
    {
        var page = Math.Max(1, (Inside.Height / LineHeight) - 1);
        var lines = key.Key switch
        {
            DesktopKey.Up => -1,
            DesktopKey.Down => 1,
            DesktopKey.PageUp => -page,
            DesktopKey.PageDown => page,
            _ => 0,
        };

        // There's no caret to see where nothing can be typed, so the arrows move the text.
        if (Entry.IsReadOnly && !key.Shift)
        {
            var hasMoved = key.Key switch
            {
                DesktopKey.Home => Bar.ScrollTo(0),
                DesktopKey.End => Bar.ScrollTo(int.MaxValue),
                _ => Bar.ScrollBy(lines * LineHeight),
            };
            if (hasMoved)
                Host.Redraw();
            return lines != 0 || key.Key is DesktopKey.Home or DesktopKey.End;
        }

        if (lines != 0)
        {
            MoveLines(lines, key.Shift);
            return true;
        }

        var line = Flow.Lines[Flow.LineOf(Caret)];
        switch (key.Key)
        {
            case DesktopKey.Home:
                // On the line with the end of the output, what's typed is all that Home goes over.
                edited.MoveTo(key.Control ? 0 : Caret >= edited.Start ? Math.Max(line.Start, edited.Start) : line.Start, key.Shift);
                break;
            case DesktopKey.End:
                edited.MoveTo(key.Control ? Text.Length : Flow.PositionAt(Flow.LineOf(Caret), int.MaxValue / 2), key.Shift);
                break;
            default:
                if (!MoveSideways(key))
                    return false;
                break;
        }

        return Edited(hasChanged: false);
    }

    // Going through a short line doesn't lose the place across, so the caret comes back to it on a longer one.
    private void MoveLines(int lines, bool extend)
    {
        var x = goalX ?? Flow.XOf(Caret);
        var line = Flow.LineOf(Caret) + lines;
        var position = line < 0 ? 0 : line >= Flow.Lines.Count ? Text.Length : Flow.PositionAt(line, x);
        edited.MoveTo(position, extend);
        Edited(hasChanged: false);
        goalX = x;
    }

    private int PositionAt(int x, int y)
    {
        var inside = Inside;
        return IsField
            ? TextFlow.Nearest(Shown, x - inside.X + visibleLeft, Size, Typeface)
            : Flow.PositionAt((int)Math.Floor((double)(y - inside.Y + Bar.Offset) / LineHeight), x - inside.X);
    }

    private void Wrap()
    {
        if (IsField || Area.IsEmpty)
            return;

        // The bar takes its own room, so text that needs one is wrapped again without it.
        var inside = Frameless;
        var visible = Math.Max(0, inside.Height - ((Ends - 1) * 2));
        var full = inside.Width - ((Sides - 1) * 2);

        // The block after the last letter of a full line needs somewhere to be.
        if (PassesKeys)
            full -= Typeface.Measure(" ", Size);
        flow = new TextFlow(Text, Bar.IsShown ? full - ScrollBar.Width : full, Size, Typeface, flow);
        if (!Bar.IsShown && flow.Lines.Count * LineHeight > visible)
            flow = new TextFlow(Text, full - ScrollBar.Width, Size, Typeface, flow);
        else if (Bar.IsShown && flow.Lines.Count * LineHeight <= visible)
            flow = FitsWithout(full, visible) ?? flow;
        Bar.Arrange(inside, flow.Lines.Count * LineHeight, visible, corner);
    }

    private TextFlow? FitsWithout(int full, int visible)
    {
        TextFlow without = new(Text, full, Size, Typeface);
        return without.Lines.Count * LineHeight <= visible ? without : null;
    }

    private void ShowCaret()
    {
        if (Area.IsEmpty)
            return;
        if (!IsField)
        {
            Bar.Reveal(Flow.LineOf(Caret) * LineHeight, LineHeight);
            return;
        }

        // Its text starts at the left, and only slides as far as the caret needs. One more pixel is the caret's own.
        var room = Math.Max(0, Inside.Width - 1);
        var x = Typeface.Measure(Shown[..Caret], Size);
        var all = Typeface.Measure(Shown, Size);
        visibleLeft = Math.Clamp(visibleLeft, Math.Max(0, x - room), Math.Max(0, x));
        visibleLeft = Math.Min(visibleLeft, Math.Max(0, all - room));
    }

    private string Printable(string text)
    {
        text = IsField ? OneLine(text) : text.ReplaceLineEndings("\n");
        StringBuilder kept = new(text.Length);
        foreach (var character in text)
        {
            if (!char.IsControl(character) || character is '\n' or '\t')
                kept.Append(character);
        }

        return kept.ToString();
    }

    private static string OneLine(string text) => text.ReplaceLineEndings(" ").Replace('\t', ' ');
}
