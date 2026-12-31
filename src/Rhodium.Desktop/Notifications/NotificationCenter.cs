using Rhodium.Desktop.Drawing;
using Rhodium.Time;

namespace Rhodium.Desktop.Notifications;

/// <summary>Something an app said while someone was doing something else.</summary>
/// <param name="App">Who said it.</param>
/// <param name="Time">When, or <see langword="null"/> when the hardware clock isn't set.</param>
public sealed record Notification(string App, Picture? Icon, string Text, DateTime? Time);

/// <summary>
/// Decides which notification shows, which wait, and which are kept. It lasts as long as the system does, so what's sent while the
/// prompt shows is there at the next visit to the desktop.
/// </summary>
/// <param name="clock">Gives the time, or <see langword="null"/> when nobody knows it.</param>
public sealed class NotificationCenter(Func<DateTime?>? clock = null)
{
    /// <summary>How many the history keeps. The oldest goes first.</summary>
    public const int MostKept = 50;

    /// <summary>How many can wait to be shown. Any more go straight to the history.</summary>
    public const int MostWaiting = 10;

    /// <summary>The longest one's text can be. The rest is cut.</summary>
    public const int MostCharacters = 200;

    /// <summary>How long each shows for.</summary>
    public static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(5);

    private readonly List<Notification> kept = [];
    private readonly Queue<Notification> waiting = [];
    private TimeSpan? ends;
    private bool isReading;

    /// <summary>Everything that's kept, newest first.</summary>
    public IReadOnlyList<Notification> Kept => kept;

    /// <summary>The one that shows now, on its own.</summary>
    public Notification? Toast { get; private set; }

    /// <summary>Whether something arrived since the history was last open.</summary>
    public bool HasUnseen { get; private set; }

    /// <summary>The time now, if anybody knows it.</summary>
    public DateTime? Now => clock?.Invoke();

    /// <summary>Goes up whenever any of this changes.</summary>
    internal int Changes { get; private set; }

    /// <summary>Whether the history is open. What arrives then is seen already, so it isn't shown on its own.</summary>
    internal bool IsReading
    {
        get => isReading;
        set
        {
            isReading = value;
            Changes++;
            if (!value)
                return;
            waiting.Clear();
            (Toast, ends, HasUnseen) = (null, null, false);
        }
    }

    public void Send(string app, Picture? icon, string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(app);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        text = text.Trim();
        if (text.Length > MostCharacters)
            text = text[..(char.IsHighSurrogate(text[MostCharacters - 1]) ? MostCharacters - 1 : MostCharacters)].TrimEnd() + "…";

        Notification notification = new(app, icon, text, Now);
        kept.Insert(0, notification);
        if (kept.Count > MostKept)
            kept.RemoveAt(MostKept);
        Changes++;
        if (IsReading)
            return;

        HasUnseen = true;
        if (waiting.Count < MostWaiting)
            waiting.Enqueue(notification);
    }

    public void Clear()
    {
        kept.Clear();
        waiting.Clear();
        (Toast, ends, HasUnseen) = (null, null, false);
        Changes++;
    }

    /// <summary>The desktop is starting over, and so is its time. One that was showing gets its whole turn again.</summary>
    internal void StartOver() => (ends, isReading) = (null, false);

    /// <summary>Leaves what has arrived for the history, since nobody would see it shown.</summary>
    internal void SetAside()
    {
        if (Toast is null && waiting.Count == 0)
            return;
        waiting.Clear();
        (Toast, ends) = (null, null);
        Changes++;
    }

    /// <summary>Shows each one that's waiting in turn.</summary>
    internal void Tick(TimeSpan now)
    {
        if (Toast is not null && ends is null)
            ends = now + ShownFor;
        if (Toast is not null && now < ends)
            return;
        if (Toast is null && waiting.Count == 0)
            return;

        Toast = waiting.TryDequeue(out var next) ? next : null;
        ends = Toast is null ? null : now + ShownFor;
        Changes++;
    }

    /// <summary>When one arrived, with the day only when it wasn't today.</summary>
    internal string Describe(Notification notification) => notification.Time is not { } time ? ""
        : time.Date == Now?.Date ? WallClock.FormatTime(time)
        : WallClock.FormatShort(time);
}
