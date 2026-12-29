using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Views;

namespace Rhodium.Tests.Notifications;

public sealed class NotificationCenterTests
{
    private static readonly DesktopLook Look = new(new Appearance());
    private DateTime now = new(2026, 12, 29, 15, 42, 0);
    private readonly NotificationCenter center;
    private readonly HistoryDrawer history;

    public NotificationCenterTests()
    {
        center = new NotificationCenter(() => now);
        history = new HistoryDrawer(center, TestDialogs.Text(), new FakeTypeface());
        history.Place(new Rect(0, 23, 1000, 777));
    }

    private void Send(string app, params string[] texts)
    {
        foreach (var text in texts)
            center.Send(app, null, text);
    }

    private void Press(DesktopKey key, bool shift = false) => history.Press(new KeyPress(key, Shift: shift), TimeSpan.Zero);

    private List<string> Drawn()
    {
        RecordingPainter painter = new();
        history.TakeNeedsDrawing();
        history.Draw(painter, Look, new Rect(700, 23, 300, 777));
        return [.. painter.Texts.Select(text => text.Text)];
    }

    [Fact]
    public void EachShowsForAWhileInTurn()
    {
        Send("A", "one", "two");
        Assert.True(center.HasUnseen);

        center.Tick(TimeSpan.FromSeconds(1));
        Assert.Equal("one", center.Toast?.Text);
        center.Tick(TimeSpan.FromSeconds(5.9));
        Assert.Equal("one", center.Toast?.Text);
        center.Tick(TimeSpan.FromSeconds(6));
        Assert.Equal("two", center.Toast?.Text);
        center.Tick(TimeSpan.FromSeconds(11));
        Assert.Null(center.Toast);
        Assert.True(center.HasUnseen);
    }

    // The desktop's time starts at nothing each time it opens.
    [Fact]
    public void OneThatWasShowingWhenTheDesktopClosedDoesntStayForGood()
    {
        Send("A", "one");
        center.Tick(TimeSpan.FromHours(1));

        center.StartOver();
        center.Tick(TimeSpan.Zero);
        Assert.NotNull(center.Toast);
        center.Tick(TimeSpan.FromSeconds(5));
        Assert.Null(center.Toast);
    }

    [Fact]
    public void KeepsAndQueuesOnlySoMany()
    {
        Send("A", [.. Enumerable.Range(1, 60).Select(number => $"{number}")]);

        Assert.Equal(NotificationCenter.MostKept, center.Kept.Count);
        Assert.Equal("60", center.Kept[0].Text);
        for (var turn = 0; turn < NotificationCenter.MostWaiting; turn++)
            center.Tick(TimeSpan.FromMinutes(turn));
        Assert.Equal("10", center.Toast?.Text);
        center.Tick(TimeSpan.FromHours(1));
        Assert.Null(center.Toast);
    }

    [Fact]
    public void CutsOneThatGoesOn()
    {
        Send("A", new string('x', 199) + "\U0001F600 and more");

        Assert.Equal(new string('x', 199) + "…", center.Kept[0].Text);
    }

    [Fact]
    public void WhatArrivesWhileTheHistoryIsOpenIsSeen()
    {
        Send("A", "one");
        history.Opened();
        Assert.False(center.HasUnseen);

        Send("A", "two");
        center.Tick(TimeSpan.Zero);
        Assert.Null(center.Toast);
        Assert.False(center.HasUnseen);
        Assert.Equal(("A", "two", 1), Assert.Single(history.Shown));

        history.Closed();
        Send("A", "three");
        Assert.True(center.HasUnseen);
    }

    [Fact]
    public void ACardForEachAppNewestFirst()
    {
        Send("A", "one", "two", "three");
        Send("B", "four");
        Send("C", "five");
        Send("A", "six");

        Assert.Equal([("A", "six", 3), ("C", "five", 0), ("B", "four", 0)], history.Shown);
        Assert.Contains("3 more", Drawn());
    }

    [Fact]
    public void AClickSpreadsAnAppsCardsAndAnotherPutsThemBack()
    {
        Send("A", "one", "two");
        _ = history.Shown;

        Click(100, 60);
        Assert.Equal([("A", "two", 1), ("A", "one", 0)], history.Shown);
        Assert.Contains("Show Fewer", Drawn());

        Click(100, 60);
        Assert.Single(history.Shown);
    }

    [Fact]
    public void LettingGoElsewhereDoesNothing()
    {
        Send("A", "one", "two");
        history.PointerDown(100, 60, TimeSpan.Zero);
        history.PointerUp(100, 500);

        Assert.Single(history.Shown);
    }

    [Fact]
    public void TheKeyboardReachesEveryButton()
    {
        Send("A", "one", "two");
        Send("B", "three");
        Press(DesktopKey.Tab);
        Assert.Equal("", history.Focused);
        Press(DesktopKey.Tab);
        Assert.Equal("A", history.Focused);
        Press(DesktopKey.Enter);
        Assert.Equal(3, history.Shown.Count);
        Assert.Equal("A", history.Focused);

        Press(DesktopKey.Tab, shift: true);
        Press(DesktopKey.Enter);
        Assert.Empty(center.Kept);
        Assert.Contains("No notifications", Drawn());

        // With nothing to press, there's nowhere for it to be.
        Press(DesktopKey.Tab);
        Assert.Null(history.Focused);
    }

    [Fact]
    public void MoreThanFitsScrolls()
    {
        foreach (var number in Enumerable.Range(1, 40))
            Send($"App{number}", "hello");
        Assert.Contains("App40", Drawn());
        Assert.DoesNotContain("App1", Drawn());

        Press(DesktopKey.End);
        Assert.Contains("App1", Drawn());
        history.Wheel(100, 100, -100_000);
        Assert.Contains("App40", Drawn());
        for (var press = 0; press < 100; press++)
            Press(DesktopKey.Down);
        Assert.Contains("App1", Drawn());
    }

    [Fact]
    public void SaysTheDayOnlyWhenItWasntToday()
    {
        Send("A", "one");
        Assert.Equal("3:42 PM", center.Describe(center.Kept[0]));

        now = now.AddDays(1);
        Assert.Equal("Tue 3:42 PM", center.Describe(center.Kept[0]));
        Assert.Equal("", new NotificationCenter().Describe(new Notification("A", null, "one", null)));
    }

    [Fact]
    public void ALongOneTakesThreeLines()
    {
        Send("A", string.Join(' ', Enumerable.Repeat("words", 39)));

        // The heading, the button, and the card's name and time.
        var lines = Drawn().Where(text => text.StartsWith("words", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, lines.Count);
        Assert.EndsWith("…", lines[2]);
    }

    private void Click(int x, int y)
    {
        history.PointerDown(x, y, TimeSpan.Zero);
        history.PointerUp(x, y);
    }
}
