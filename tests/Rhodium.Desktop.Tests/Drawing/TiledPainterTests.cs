using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Lock;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Drawing;

/// <summary>Drawing only the tiles that changed leaves the same pixels as drawing everything.</summary>
public sealed class TiledPainterTests
{
    // Not a whole number of tiles either way.
    private const int Width = 500;
    private const int Height = 330;
    private readonly FakeTypeface typeface = new();
    private readonly int[] pixels = new int[Width * Height];
    private readonly TiledPainter painter;

    public TiledPainterTests() => painter = new TiledPainter(pixels, Width, Height, typeface);

    private static void Backdrop(IPainter painter) =>
        painter.Fill(new Rect(0, 0, Width, Height), Corners.Square, new Paint(Color.White, new Color(20, 60, 120)));

    // Draws a frame both ways, and gives how many tiles it took.
    private int Draw(Action<IPainter> draw, string what = "")
    {
        draw(painter);
        var drawn = painter.Finish();
        AssertSame(draw, pixels, Width, Height, typeface, what);
        return drawn;
    }

    private static void AssertSame(Action<IPainter> draw, int[] pixels, int width, int height, ITypeface typeface, string what)
    {
        var whole = new int[width * height];
        draw(new FramePainter(whole, width, height, typeface));
        var at = pixels.AsSpan().CommonPrefixLength(whole);
        Assert.True(at == whole.Length, $"{what}: the pixel at {at % width}, {at / width} is {(at < whole.Length ? $"{pixels[at]:X8}, not {whole[at]:X8}" : "")}");
    }

    [Fact]
    public void OnlyWhatsDifferentIsDrawn()
    {
        Action<IPainter> With(int x) => painter =>
        {
            Backdrop(painter);
            painter.Fill(new Rect(x, 70, 10, 10), Corners.Square, new Paint(Color.Black));
        };

        Assert.Equal((8 * 6, 48), (Draw(With(70)), painter.TileCount));
        Assert.Equal(0, Draw(With(70)));
        Assert.Equal(1, Draw(With(71)));

        // Where it was, and where it is.
        Assert.Equal(2, Draw(With(300)));
        Assert.Equal(1, Draw(Backdrop));
    }

    [Fact]
    public void WhatsOutOfSightTakesNothing()
    {
        Draw(Backdrop);
        Assert.Equal(0, Draw(painter =>
        {
            Backdrop(painter);
            painter.Fill(new Rect(-50, 0, 50, 50), Corners.Square, new Paint(Color.Black));
            painter.Clip = new Rect(0, 0, 10, 10);
            painter.DrawText("hello", 100, 100, 12, isBold: true, Color.Black);
            painter.KeepCorners(new Rect(20, 20, 50, 50), Corners.All(8));
            painter.RoundCorners();
        }));
    }

    [Fact]
    public void GlassFollowsWhatsUnderAnyOfIt()
    {
        Rect pane = new(20, 10, 400, 30);
        Action<IPainter> With(int y, int at = 0) => painter =>
        {
            Backdrop(painter);
            painter.Fill(new Rect(30, y, 10, 10), Corners.Square, new Paint(Color.Black));
            painter.Frost(pane.Offset(0, at), Corners.All(8), 22, new Shadow(3, 2, 0, 90), pane);
        };

        Draw(With(300));
        Assert.Equal(2, Draw(With(200)));

        // All of it, though what's under it only changed at one end.
        Assert.Equal(7 + 1, Draw(With(30)));

        // It slides over the same blur, and something else can change beside it meanwhile.
        for (var at = 0; at < 30; at += 7)
            Draw(With(30, at));

        // Now it's on two rows of tiles.
        Assert.Equal((2 * 7) + 1, Draw(With(200, 28)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void WhateverIsDrawnComesOutTheSame(int seed)
    {
        Random random = new(seed);
        Picture[] pictures = [.. Enumerable.Range(0, 3).Select(_ => new Picture(9, 9, [.. Enumerable.Range(0, 81).Select(_ => random.Next())]))];
        List<Action<IPainter>> things = [.. Enumerable.Range(0, 14).Select(_ => Something())];
        for (var frame = 0; frame < 80; frame++)
        {
            // Now and then nothing changes, and most often one thing does.
            for (var change = random.Next(4); change > 0; change--)
            {
                switch (random.Next(4))
                {
                    case 0 when things.Count > 4:
                        things.RemoveAt(random.Next(things.Count));
                        break;
                    case 1 when things.Count < 24:
                        things.Insert(random.Next(things.Count + 1), Something());
                        break;
                    default:
                        things[random.Next(things.Count)] = Something();
                        break;
                }
            }

            Draw(
                painter =>
                {
                    Backdrop(painter);
                    things.ForEach(thing => thing(painter));
                },
                $"seed {seed}, frame {frame}");
        }

        Rect Somewhere() => new(random.Next(-60, Width), random.Next(-60, Height), random.Next(24, 260), random.Next(24, 160));

        Action<IPainter> Something()
        {
            var (area, rest, clip) = (Somewhere(), Somewhere(), Somewhere());
            Corners corners = new(random.Next(12), random.Next(12));
            Color color = new((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
            Shadow shadow = new(random.Next(1, 14), random.Next(14), random.Next(6), random.Next(200));
            var picture = pictures[random.Next(pictures.Length)];
            var isBold = random.Next(2) == 0;
            return random.Next(8) switch
            {
                0 => painter => painter.Fill(area, corners, new Paint(color, Color.White) { Stripe = Color.Black with { Alpha = 40 }, LastRow = color }),
                1 => painter => painter.DrawText("some words", area.X, area.Y, 14, isBold, color),
                2 => painter => painter.DrawPicture(picture, area),
                3 => painter => painter.Frost(area, corners, 9, shadow),
                4 => painter => painter.Frost(area, corners, 5, isBold ? shadow : null, rest),
                5 => painter => painter.DrawShadow(area, shadow),
                6 => painter => painter.Outline(area, corners, color),
                _ => painter =>
                {
                    painter.Clip = clip;
                    painter.KeepCorners(area, corners);
                    painter.Fill(area, Corners.Square, new Paint(color));
                    painter.RoundCorners();
                    painter.Clip = new Rect(0, 0, Width, Height);
                },
            };
        }
    }

    // Everything someone can do to it, in no order, with both shells and every kind of glass.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void TheDesktopComesOutTheSameWhateverHappens(int seed, bool isTaskbar)
    {
        const int Across = 700;
        const int Down = 480;
        Random random = new(seed);
        WindowManager windows = new();
        if (isTaskbar)
            windows.Shell = ShellKind.Taskbar;
        NotificationCenter notifications = new(() => new DateTime(2026, 12, 30, 9, 41, 0));
        ScreenLock screenLock = new();
        Picture wallpaper = new(Across, Down, [.. Enumerable.Range(0, Across * Down).Select(at => (255 << 24) | (at * 7919 & 0xFFFFFF))]);
        DesktopSession session = new(
            Across, Down, windows, Look(), TestDialogs.For(windows), new Clipboard(), notifications: notifications, screenLock: screenLock);
        session.Show(Look(), wallpaper);
        DesktopApp app = new("Test") { Quit = () => { } };
        Open("""<Panel/><Shelf name="shelf"/>""", view => view.SetItems(
            (ShelfElement)view.Document.Find("shelf")!, [new ShelfItem("One", "One"), new ShelfItem("Two", "Two")]));

        var screen = new int[Across * Down];
        TiledPainter tiled = new(screen, Across, Down, typeface);
        var (x, y, isDown, now, drawn, frames) = (350, 240, false, TimeSpan.Zero, 0, 0);
        for (var step = 0; step < 180; step++)
        {
            List<KeyPress> keys = [];
            switch (random.Next(16))
            {
                case 0 when windows.Windows.Count < 5:
                    Open("""
                        <Window title="Words" width="320" height="200"/><TextArea name="words" x="10" y="10" width="300" height="140"/>
                        <Button name="go" title="Go" x="10" y="160" width="100"/>
                        """);
                    break;
                case 1 when windows.Drawer is null:
                    Open("""<Drawer width="260"/><Button name="in" title="In" x="10" y="10" width="100"/>""");
                    break;
                case 2:
                    notifications.Send("Test", null, $"Number {step}");
                    break;
                case 3:
                    session.Show(Look(), random.Next(3) == 0 ? null : wallpaper);
                    break;
                case 4:
                    keys.Add(new KeyPress(DesktopKey.F10));
                    break;
                case 5:
                    keys.Add(new KeyPress(DesktopKey.Escape));
                    break;
                case 6 when random.Next(3) == 0:
                    screenLock.Lock();
                    break;
                case 7:
                    keys.Add(new KeyPress(DesktopKey.Tab, Alt: true));
                    break;
                case 8:
                    isDown = !isDown;
                    break;
                case 9 or 10:
                    (x, y) = (random.Next(Across), random.Next(Down));
                    break;
                case 11 when windows.Front is { } front:
                    (x, y) = (front.Area.X + 90, front.Area.Y + 10);
                    break;
                case 12:
                    (x, y) = (Across - 12, isTaskbar ? Down - 12 : 8);
                    break;
                default:
                    keys.Add(new KeyPress(DesktopKey.Character, random.Next(3) == 0 ? ' ' : 'a'));
                    break;
            }

            now += TimeSpan.FromMilliseconds(random.Next(3) == 0 ? 900 : 30);
            if (!session.Update(new DesktopInput(x, y, isDown, keys, now)))
                continue;
            session.Draw(tiled);
            drawn += tiled.Finish();
            frames++;
            AssertSame(session.Draw, screen, Across, Down, typeface, $"seed {seed}, step {step}");
        }

        // It's no use if it's right because it draws everything.
        Assert.InRange(frames, 60, 180);
        Assert.InRange(drawn, frames, frames * tiled.TileCount * 6 / 10);

        DesktopLook Look() => new(new Appearance { IsDark = random.Next(2) == 0, HasGlassMenuBar = random.Next(4) != 0, HasMotion = random.Next(4) != 0 });

        void Open(string contents, Action<InterfaceView>? fill = null)
        {
            InterfaceView view = new(InterfaceReader.Parse($"<Interface>{contents}</Interface>"), typeface);
            fill?.Invoke(view);
            windows.Open(new DesktopWindow("Words", view) { App = app });
        }
    }

    // The frame loop runs for as long as the desktop shows, so what it leaves behind has to be cleared up for as long.
    [Fact]
    public void AFrameLeavesNothingToClearUp()
    {
        var x = 0;
        void Frame()
        {
            Backdrop(painter);
            painter.DrawShadow(new Rect(100, 100, 200, 100), new Shadow(10, 12, 5, 110));
            painter.DrawText("hello", 120, 110, 12, isBold: true, Color.Black);
            painter.Frost(new Rect(50, 270, 300, 40), Corners.Square, 22, shadow: null);
            painter.Fill(new Rect(x++ % 2, 0, 5, 5), Corners.Square, new Paint(Color.Black));
            painter.Finish();
        }

        for (var warm = 0; warm < 5; warm++)
            Frame();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 100; frame++)
            Frame();
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100 * 400);
    }
}
