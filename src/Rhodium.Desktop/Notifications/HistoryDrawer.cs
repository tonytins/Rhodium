using Rhodium.Desktop.Drawers;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Notifications;

/// <summary>The history of notifications: a card for each app, newest first, with the rest of its own behind it until it's clicked.</summary>
internal sealed class HistoryDrawer(NotificationCenter notifications, DesktopText text, ITypeface typeface) : DrawerContent
{
    public const int Width = 300;

    // Which button it is, by the app it's for. No app has this name.
    private const string ClearButton = "";

    private const int HeadHeight = 47;
    private const int HeadLeft = 12;
    private const int Side = 10;
    private const int Gap = 8;
    private const int End = 12;

    // How much of each card under another shows, and how far in from its sides.
    private const int EdgeShown = 5;
    private const int EdgeInset = 8;

    // How far an arrow key goes.
    private const int KeyStep = 48;
    private const int ButtonPadding = 14;
    private const int TextSize = 13;
    private const int TitleSize = 17;

    private readonly HashSet<string> spread = new(StringComparer.Ordinal);
    private readonly ScrollBar bar = new();
    private readonly List<Card> cards = [];
    private (int Changes, int Height)? arranged;
    private int height;
    private string? focused;
    private string? held;
    private bool isOnHeld;
    private bool needsDrawing;

    /// <param name="Area">Where it is, from the top of the first card.</param>
    /// <param name="Others">How many more its app has, for the first of an app's.</param>
    private sealed record Card(Notification Notification, Rect Area, int Others, bool IsSpread)
    {
        /// <summary>How many cards show under it.</summary>
        public int Under => IsSpread ? 0 : Math.Min(2, Others);

        public bool IsButton => Others > 0;
    }

    public override DrawerEdge? Edge => DrawerEdge.Right;

    /// <summary>The button the keyboard is on: an app's name, nothing for the one that clears it, or <see langword="null"/>.</summary>
    internal string? Focused => focused;

    /// <summary>What each card says, in order, for a test to read.</summary>
    internal IReadOnlyList<(string App, string Text, int Others)> Shown
    {
        get
        {
            Arrange();
            return [.. cards.Select(card => (card.Notification.App, card.Notification.Text, card.Others))];
        }
    }

    private Rect Clear
    {
        get
        {
            var width = typeface.Measure(text["clear"], TextSize) + (ButtonPadding * 2) + 1;
            return new Rect(Width - Side - width, (HeadHeight - DesktopLook.ButtonHeight) / 2, width, DesktopLook.ButtonHeight);
        }
    }

    // What's under the heading, which is what scrolls.
    private Rect List => new(0, HeadHeight, Width, Math.Max(0, height - HeadHeight));

    private int CardsLeft => bar.IsShown ? 4 : Side;

    public override Rect Place(Rect room)
    {
        height = room.Height;
        return room with { X = room.Right - Width, Width = Width };
    }

    public override void Opened()
    {
        notifications.IsReading = true;
        needsDrawing = true;
    }

    public override void Closed() => notifications.IsReading = false;

    public override void PointerDown(int x, int y, TimeSpan now)
    {
        Arrange();
        if (bar.Track.Contains(x, y))
        {
            bar.PointerDown(y);
            needsDrawing = true;
            return;
        }

        held = ButtonAt(x, y);
        (isOnHeld, focused) = (held is not null, null);
        needsDrawing = true;
    }

    public override void PointerMoved(int x, int y)
    {
        Arrange();
        if (bar.IsHeld)
        {
            needsDrawing |= bar.PointerMoved(y);
            return;
        }

        var isOn = held is not null && ButtonAt(x, y) == held;
        needsDrawing |= isOn != isOnHeld;
        isOnHeld = isOn;
    }

    public override void PointerUp(int x, int y)
    {
        PointerMoved(x, y);
        bar.Release();
        var pressed = isOnHeld ? held : null;
        (held, isOnHeld, needsDrawing) = (null, false, true);
        if (pressed is not null)
            PressButton(pressed);
    }

    public override void Wheel(int x, int y, int distance)
    {
        Arrange();
        needsDrawing |= bar.ScrollBy(distance);
    }

    public override void Press(KeyPress key, TimeSpan now)
    {
        Arrange();
        var page = Math.Max(KeyStep, List.Height - KeyStep);
        switch (key.Key)
        {
            case DesktopKey.Tab:
                MoveFocus(key.Shift ? -1 : 1);
                break;
            case DesktopKey.Enter:
            case DesktopKey.Character when key is { Character: ' ', Control: false, Alt: false }:
                if (focused is not null)
                    PressButton(focused);
                break;
            case DesktopKey.Up:
                bar.ScrollBy(-KeyStep);
                break;
            case DesktopKey.Down:
                bar.ScrollBy(KeyStep);
                break;
            case DesktopKey.PageUp:
                bar.ScrollBy(-page);
                break;
            case DesktopKey.PageDown:
                bar.ScrollBy(page);
                break;
            case DesktopKey.Home:
                bar.ScrollTo(0);
                break;
            case DesktopKey.End:
                bar.ScrollTo(int.MaxValue);
                break;
            default:
                return;
        }

        needsDrawing = true;
    }

    public override bool TakeNeedsDrawing()
    {
        var needed = needsDrawing || arranged?.Changes != notifications.Changes;
        needsDrawing = false;
        Arrange();
        return needed;
    }

    public override void Draw(IPainter painter, DesktopLook look, Rect area)
    {
        var ink = look.Role(ColorRole.Text);
        painter.DrawText(
            text["notifications"], area.X + HeadLeft, area.Y + ((HeadHeight - painter.Typeface.LineHeight(TitleSize)) / 2), TitleSize, isBold: true, ink);
        DrawClear(painter, look, Clear.Offset(area.X, area.Y));

        if (cards.Count == 0)
        {
            var none = text["noNotifications"];
            painter.DrawText(
                none, area.X + ((Width - painter.Typeface.Measure(none, TextSize)) / 2), area.Y + HeadHeight + 30, TextSize, isBold: false,
                look.Role(ColorRole.SecondaryText));
            return;
        }

        var clip = painter.Clip;
        var list = List.Offset(area.X, area.Y);
        painter.Clip = clip.Intersect(list);
        foreach (var card in cards)
        {
            var place = card.Area.Offset(list.X + CardsLeft, list.Y - bar.Offset);
            if (place.Bottom > list.Y && place.Y < list.Bottom)
                DrawCard(painter, look, card, place);
        }

        painter.Clip = clip;
        ScrollBarPainter.Draw(painter, look, bar, (area.X, area.Y), isFront: true);
    }

    private void DrawClear(IPainter painter, DesktopLook look, Rect button)
    {
        var isOff = cards.Count == 0;
        var isDown = isOnHeld && held == ClearButton;
        DrawFocus(painter, look, button, ClearButton);
        var face = isOff ? look.Disabled : look.Standard;
        painter.Fill(button, look.ControlCorners, new Paint(face.Edge));
        painter.Fill(button.Inset(1), look.ControlCorners.Inset(1), isDown ? new Paint(face.Paint.Bottom) : face.Paint);
        painter.DrawText(
            text["clear"], button.X + ButtonPadding, button.Y + ((button.Height - painter.Typeface.LineHeight(TextSize)) / 2), TextSize, isBold: true, face.Text);
    }

    private void DrawCard(IPainter painter, DesktopLook look, Card card, Rect place)
    {
        var app = card.Notification.App;
        var front = place with { Height = place.Height - (card.Under * EdgeShown) };
        for (var under = card.Under; under > 0; under--)
        {
            Rect edge = new(front.X + (under * EdgeInset), front.Bottom - 20, front.Width - (under * EdgeInset * 2), 20 + (under * EdgeShown));
            CardPainter.DrawFace(painter, look, edge);
        }

        if (card.IsButton)
            DrawFocus(painter, look, front, app);
        var more = !card.IsButton ? null : card.IsSpread ? text["showFewer"] : text.With("more", card.Others.ToString(System.Globalization.CultureInfo.InvariantCulture));
        CardPainter.Draw(
            painter, look, front, card.Notification, notifications.Describe(card.Notification), more, card.IsButton && isOnHeld && held == app);
    }

    private void DrawFocus(IPainter painter, DesktopLook look, Rect button, string name)
    {
        if (focused != name)
            return;
        painter.Outline(button.Inset(-2), look.CardCorners.Outset(2), look.Accent.Middle);
        painter.Outline(button.Inset(-1), look.CardCorners.Outset(1), look.Accent.Middle);
    }

    private void PressButton(string button)
    {
        if (button == ClearButton)
        {
            notifications.Clear();
            spread.Clear();
            focused = null;
        }
        else if (!spread.Remove(button))
        {
            spread.Add(button);
        }

        arranged = null;
        needsDrawing = true;
        Arrange();
    }

    private void MoveFocus(int step)
    {
        List<string> buttons = cards.Count == 0 ? [] : [ClearButton, .. cards.Where(card => card.IsButton).Select(card => card.Notification.App)];
        if (buttons.Count == 0)
            return;
        var at = focused is null ? -1 : buttons.IndexOf(focused);
        at = at < 0 ? (step > 0 ? 0 : buttons.Count - 1) : (at + step + buttons.Count) % buttons.Count;
        focused = buttons[at];
        if (cards.Find(card => card.IsButton && card.Notification.App == focused) is { } card)
            bar.Reveal(Math.Max(0, card.Area.Y - Gap), card.Area.Height + (Gap * 2));
    }

    private string? ButtonAt(int x, int y)
    {
        if (cards.Count > 0 && Clear.Contains(x, y))
            return ClearButton;
        return List.Contains(x, y)
            ? cards.Find(card => card.IsButton && card.Area.Contains(x - CardsLeft, y - HeadHeight + bar.Offset))?.Notification.App
            : null;
    }

    private void Arrange()
    {
        if (arranged == (notifications.Changes, height))
            return;
        arranged = (notifications.Changes, height);
        cards.Clear();
        var y = 1;
        foreach (var app in notifications.Kept.GroupBy(notification => notification.App, StringComparer.Ordinal))
        {
            var all = app.ToList();
            var isSpread = all.Count > 1 && spread.Contains(app.Key);
            foreach (var notification in isSpread ? all : all.Take(1))
            {
                var others = notification == all[0] ? all.Count - 1 : 0;
                Card card = new(notification, default, others, isSpread);
                var tall = CardPainter.HeightOf(notification, card.IsButton, typeface) + (card.Under * EdgeShown);
                cards.Add(card with { Area = new Rect(0, y, CardPainter.Width, tall) });
                y += tall + Gap;
            }
        }

        if (focused is { Length: > 0 } && !cards.Exists(card => card.IsButton && card.Notification.App == focused))
            focused = null;
        bar.Arrange(List, cards.Count == 0 ? 0 : y - Gap + End, List.Height, default);
    }
}
