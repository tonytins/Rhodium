using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;
using Rect = Rhodium.Desktop.Drawing.Rect;

namespace Rhodium.Tests.Guidelines;

/// <summary>
/// The pictures in docs/hig, which Rhodium's own code draws from the documents beside them. Each has light at the left and dark at the
/// right, but for those of a whole screen.
/// </summary>
/// <remarks>
/// Set RHODIUM_RECORD to a repository's root to draw them again, after a deliberate change to the look. Nothing compares the pixels, since
/// a new look isn't a mistake.
/// </remarks>
public sealed partial class PictureTests
{
    private static readonly string Guidelines = Path.Combine(Repository.Root, "docs/hig");

    private static readonly RegionShape[] Chart =
    [
        .. ((ReadOnlySpan<int>)[34, 52, 41, 66, 78, 59]).ToArray().Select((height, index) =>
            new RegionShape(new Rect(22 + (index * 54), 86 - height, 34, height), ColorRole.Accent) { Corners = 3 }),
    ];

    // What's done to each document before its picture is taken. Those that aren't here are shown as they open.
    private static readonly Dictionary<string, Action<Stage>> Steps = new()
    {
        ["buttons"] = stage =>
        {
            stage.View.SetChecked(stage.Find<ButtonElement>("checked"), true);
            stage.View.SetDisabled(stage.Find<ButtonElement>("disabled"), true);
            stage.GoTo("focused");
        },
        ["checkboxes"] = stage =>
        {
            stage.View.SetDisabled(stage.Find<CheckboxElement>("disabled"), true);
            stage.GoTo("off");
        },
        ["popups"] = stage =>
        {
            stage.GoTo("sides");
            stage.Press(DesktopKey.Down);
        },
        ["swatches"] = stage => stage.View.SetChosen(stage.Find<SwatchesElement>("line"), 1),
        ["lists"] = stage =>
        {
            stage.View.SetChosen(stage.Find<ListElement>("lines"), 2);
            stage.View.SetChosen(stage.Find<ListElement>("stops"), 1);
            stage.GoTo("stops");
        },
        ["grids"] = stage =>
        {
            stage.View.SetChosen(stage.Find<GridElement>("folder"), 1);
            stage.GoTo("folder");
        },
        ["text-fields"] = stage =>
        {
            stage.View.SetDisabled(stage.Find<TextFieldElement>("folder"), true);
            stage.GoTo("name");
        },
        ["sliders"] = stage => stage.GoTo("balance"),
        ["tabs"] = stage => stage.View.SetChosen(stage.Find<TabsElement>("kinds"), 0),
        ["regions"] = stage => stage.View.Draw(stage.Find<RegionElement>("chart"), Chart),
        ["window"] = stage => stage.OpenBehind(),
        ["toolbar"] = stage => stage.View.SetChecked(stage.Find<ButtonElement>("list"), true),
        ["sidebar"] = stage =>
        {
            stage.View.SetChosen(stage.Find<ListElement>("pages"), 1);
            stage.GoTo("pages");
        },
        ["menus"] = stage =>
        {
            stage.Press(DesktopKey.F10);
            stage.Press(DesktopKey.Right);
            stage.Press(DesktopKey.Right);
            stage.Press(DesktopKey.Down);
        },
        ["status-item"] = stage => stage.OpenStatusItem(),
    };

    public static TheoryData<string> Documents =>
        [.. Directory.GetFiles(Path.Combine(Guidelines, "pictures"), "*.uix").Select(path => Path.GetFileNameWithoutExtension(path)!).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Documents))]
    public Task ADocumentsPictureCanBeDrawn(string name) => Take(name, isDark =>
    {
        Stage stage = new(isDark, File.ReadAllText(Path.Combine(Guidelines, $"pictures/{name}.uix")));
        Steps.GetValueOrDefault(name)?.Invoke(stage);
        return stage;
    });

    [Fact]
    public Task AnAlertsPictureCanBeDrawn() => Take("alert", isDark =>
    {
        Stage stage = new(isDark, null);
        stage.Alert("Delete Photos?", "Everything in it goes too. It can't be undone.", "Delete", "Cancel");
        return stage;
    });

    [Fact]
    public Task ANotificationsPictureCanBeDrawn() => Take("notification", isDark =>
    {
        Stage stage = new(isDark, null) { ShowsNotification = true };
        stage.Notifications.Send("Files", null, "Copied 30 pictures to Harbour.");
        return stage;
    });

    [Fact]
    public void EveryPictureIsShownAndEveryOneShownIsThere()
    {
        var shown = Directory.GetFiles(Guidelines, "*.md", SearchOption.AllDirectories)
            .SelectMany(page => Shown().Matches(File.ReadAllText(page)).Select(match =>
                Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page)!, match.Groups[1].Value))))
            .Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(Directory.GetFiles(Path.Combine(Guidelines, "pictures"), "*.png").Order(StringComparer.Ordinal), shown);
    }

    [GeneratedRegex(@"!\[[^\]]+\]\(([^)]+\.png)\)")]
    private static partial Regex Shown();

    private static Task Take(string name, Func<bool, Stage> set)
    {
        var light = set(false).Draw();
        var both = light.IsScreen ? light : Beside(light, set(true).Draw());
        Assert.True(both.Pixels.Distinct().Take(4).Count() == 4, "There's next to nothing in it.");
        var path = Path.Combine("docs/hig/pictures", $"{name}.png");
        if (Environment.GetEnvironmentVariable("RHODIUM_RECORD") is not { Length: > 0 } repository)
        {
            Assert.True(File.Exists(Path.Combine(Repository.Root, path)), $"{path} hasn't been drawn.");
            return Task.CompletedTask;
        }

        return OnWindows.Run(() =>
        {
            Save(both, Path.Combine(repository, path));
            return Task.CompletedTask;
        });
    }

    private static Shot Beside(Shot left, Shot right)
    {
        var width = left.Width + right.Width;
        var pixels = new int[width * left.Height];
        for (var y = 0; y < left.Height; y++)
        {
            left.Pixels.AsSpan(y * left.Width, left.Width).CopyTo(pixels.AsSpan(y * width));
            right.Pixels.AsSpan(y * right.Width, right.Width).CopyTo(pixels.AsSpan((y * width) + left.Width));
        }

        return new Shot(pixels, width, left.Height, false);
    }

    private static void Save(Shot shot, string path)
    {
        using WriteableBitmap bitmap = new(new PixelSize(shot.Width, shot.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using (var into = bitmap.Lock())
        {
            for (var y = 0; y < shot.Height; y++)
                Marshal.Copy(shot.Pixels, y * shot.Width, into.Address + (y * into.RowBytes), shot.Width);
        }

        bitmap.Save(path, new PngBitmapEncoderOptions());
    }

    private sealed record Shot(int[] Pixels, int Width, int Height, bool IsScreen);

    /// <summary>A desktop with one thing on it.</summary>
    private sealed class Stage
    {
        private const int Width = 1024;
        private const int Height = 768;

        // The room around a window, which its shadow falls in.
        private const int Margin = 24;

        private readonly WindowManager windows = new();
        private readonly Dialogs dialogs;
        private readonly DesktopSession session;
        private readonly DesktopLook look;
        private readonly DesktopWindow? window;
        private DesktopWindow? behind;
        private DesktopWindow? alert;
        private TimeSpan now;

        public Stage(bool isDark, string? document)
        {
            look = new DesktopLook(new Appearance { IsDark = isDark, HasMotion = false });
            var typeface = Repository.System.Typeface;
            dialogs = new Dialogs(windows, typeface, Repository.System.Text, "");
            Notifications = new NotificationCenter(() => new DateTime(2027, 1, 24, 9, 41, 0));
            session = new DesktopSession(Width, Height, windows, look, dialogs, new Clipboard(), notifications: Notifications);
            if (document is not null)
            {
                InterfaceView view = new(InterfaceReader.Parse(document), typeface);
                window = new DesktopWindow("Atlas", view) { App = new DesktopApp("Atlas") { Quit = () => { } } };
                windows.Open(window);
            }

            var needsWallpaper = window is { Kind: not DocumentKind.Window };
            session.Show(look, needsWallpaper ? Repository.System.Wallpaper(Width, Height, look.Appearance) : null);
            Update();
            Update();
        }

        public NotificationCenter Notifications { get; }

        public bool ShowsNotification { get; init; }

        public InterfaceView View => window!.View;

        public T Find<T>(string name) where T : InterfaceElement => (T)View.Document.Find(name)!;

        /// <summary>Goes to a control as Tab does, so its ring shows.</summary>
        public void GoTo(string name)
        {
            for (var tries = 0; tries < 20 && View.Focused?.Name != name; tries++)
                Press(DesktopKey.Tab);
            Assert.Equal(name, View.Focused?.Name);
        }

        public void Press(DesktopKey key) => Update(new KeyPress(key));

        /// <summary>Opens the same window again, behind the first.</summary>
        public void OpenBehind()
        {
            behind = window;
            DesktopWindow front = new("Atlas", new InterfaceView(View.Document, Repository.System.Typeface)) { App = window!.App };
            windows.Open(front);
            Update();
        }

        public void OpenStatusItem()
        {
            var place = session.PlaceOf(window!);
            var (x, y) = (place.X + (place.Width / 2), place.Y + (place.Height / 2));
            session.Update(new DesktopInput(x, y, true, [], now));
            session.Update(new DesktopInput(x, y, false, [], now));
        }

        public void Alert(string heading, string message, params string[] buttons)
        {
            alert = dialogs.ShowAlert(null, heading, message, buttons, cancel: buttons.Length - 1);
            Update();
        }

        public Shot Draw()
        {
            Update();
            var pixels = new int[Width * Height];
            session.Draw(new FramePainter(pixels, Width, Height, Repository.System.Typeface));
            var area = Seen();
            var seen = new int[area.Width * area.Height];
            for (var y = 0; y < area.Height; y++)
                pixels.AsSpan(((area.Y + y) * Width) + area.X, area.Width).CopyTo(seen.AsSpan(y * area.Width));
            return new Shot(seen, area.Width, area.Height, window?.Kind == DocumentKind.Shell);
        }

        private Rect Seen()
        {
            if (ShowsNotification)
                return new Rect(Width - 340, 0, 340, 110);
            if (alert is not null)
                return alert.Area.Inset(-Margin);
            if (behind is not null)
            {
                var (one, two) = (behind.Area, windows.Front!.Area);
                var (left, top) = (Math.Min(one.X, two.X), Math.Min(one.Y, two.Y));
                return new Rect(left, top, Math.Max(one.Right, two.Right) - left, Math.Max(one.Bottom, two.Bottom) - top).Inset(-Margin);
            }

            return window!.Kind switch
            {
                DocumentKind.Shell => new Rect(0, 0, Width, Height),
                DocumentKind.Drawer => new Rect(Width - 400, 0, 400, 260),
                DocumentKind.StatusItem => new Rect(Width - 400, 0, 400, 120),
                _ when View.Document.Menus.Count > 0 => new Rect(0, 0, 400, 150),
                _ when View.Document.Toolbar is not null || View.Document.Sidebar is not null => window.Area.Inset(-Margin),

                // Without its round corners, which belong to the window.
                _ => window.Content with { Height = window.Content.Height - look.WindowCorners.Bottom },
            };
        }

        private void Update(params KeyPress[] keys)
        {
            now += TimeSpan.FromSeconds(1);
            session.Update(new DesktopInput(Width / 2, Height - 1, false, keys, now));
        }
    }
}
