using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Time;

namespace Rhodium.Desktop.Lock;

/// <summary>
/// What covers the desktop while it's locked: the time, the date, and how to open it. It has every key while it's up, and only Space does
/// anything.
/// </summary>
/// <remarks>Opening it never depends on its document, which can only change how it looks.</remarks>
internal sealed class LockScreen(ScreenLock screenLock, DesktopText text, ITypeface typeface, Func<DateTime?> clock, int width, int height)
{
    /// <summary>
    /// How long after the last Space another is still from the same press. A key that's held starts to repeat after half a second, and would
    /// otherwise go on to type in a window, or press a button in it.
    /// </summary>
    internal static readonly TimeSpan HeldFor = TimeSpan.FromSeconds(0.7);

    // What's shown when the system's own can't be.
    private const string Plain = """
        <Interface>
          <Shell style="cover"/>
          <Style name="cover" theme="dark" backgroundColor="#06080D"/>
          <Style name="time" textColor="#FFFFFF" fontSize="64"/>
          <Style name="small" textColor="#FFFFFF"/>
          <Text name="time" x="16" right="16" y="120" alignment="center" style="time"/>
          <Text name="date" x="16" right="16" y="220" alignment="center" style="small"/>
          <Text name="hint" x="16" right="16" bottom="40" alignment="center" style="small"/>
        </Interface>
        """;

    private DesktopWindow? cover;
    private DateTime? shows;
    private bool hasShown;
    private TimeSpan now;
    private TimeSpan? lastSpace;

    /// <summary>Whether it's on the screen.</summary>
    public bool IsUp => cover is not null;

    /// <summary>Whether it has to be drawn again.</summary>
    public bool NeedsDrawing { get; set; }

    /// <summary>Takes its place over the desktop.</summary>
    public void Arrive()
    {
        cover = new DesktopWindow("", new InterfaceView(Read(), typeface));
        cover.Fill(new(0, 0, width, height), new(0, 0, width, height));
        Say("hint", text["unlockHint"]);
        (hasShown, lastSpace, NeedsDrawing) = (false, null, true);
    }

    /// <summary>Whether a key is for it, rather than for whatever is under it.</summary>
    public bool Wants(KeyPress key) => screenLock.IsLocked || (IsSpace(key) && now - lastSpace < HeldFor);

    public void Press(KeyPress key)
    {
        if (!IsSpace(key))
            return;
        lastSpace = now;
        screenLock.Open();
        cover = null;
    }

    /// <summary>Hears what time it is, on the desktop's clock.</summary>
    public void Hear(TimeSpan now) => this.now = now;

    /// <summary>Follows the clock on the wall.</summary>
    /// <returns>Whether it looks different.</returns>
    public bool Tick()
    {
        var time = clock();

        // It's only put into words when the minute changes.
        time = time?.AddTicks(-(time.Value.Ticks % TimeSpan.TicksPerMinute));
        if (!hasShown || time != shows)
        {
            (shows, hasShown, NeedsDrawing) = (time, true, true);
            Say("time", time is { } known ? WallClock.FormatTime(known) : "");
            Say("date", time is { } day ? WallClock.FormatDate(day) : "");
        }

        var needsDrawing = NeedsDrawing;
        NeedsDrawing = false;
        return needsDrawing;
    }

    /// <summary>Draws it over the wallpaper. It changes nothing.</summary>
    public void Draw(IPainter painter, DesktopLook look)
    {
        if (cover is not null)
            WindowPainter.Draw(painter, look, cover, isFront: true, down: null);
    }

    private static bool IsSpace(KeyPress key) => key is { Key: DesktopKey.Character, Character: ' ' };

    private void Say(string name, string words) => cover?.View.SetText((LabelledElement)cover.View.Document.Find(name)!, words);

    private InterfaceDocument Read()
    {
        if (screenLock.Document is not { } path)
            return InterfaceReader.Parse(Plain);
        try
        {
            var document = InterfaceReader.Load(path);
            if (document.Window.Kind == DocumentKind.Shell && Array.TrueForAll(["time", "date", "hint"], name => document.Find(name) is TextElement))
                return document;
            screenLock.Report($"{path} needs a <Shell>, with a <Text> for each of time, date, and hint.");
        }
        catch (Exception exception) when (exception is InterfaceException or IOException or UnauthorizedAccessException or OutOfMemoryException)
        {
            screenLock.Report($"{path} couldn't be read: {exception.Message}");
        }

        return InterfaceReader.Parse(Plain);
    }
}
