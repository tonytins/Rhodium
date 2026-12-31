using Rhodium.Storage;

namespace Rhodium.Desktop.Drawing;

/// <summary>What's behind each pane of glass, blurred, for as long as it stays the same.</summary>
internal sealed class KeptGlass
{
    // The menu bar, the panel, a drawer or a status panel, and one more that was here a moment ago. A frame with more keeps them all.
    private const int MostKept = 4;

    private readonly List<Pane> panes = [];

    /// <summary>Begins a frame, which wants nothing yet.</summary>
    public void Begin()
    {
        foreach (var pane in panes)
            pane.IsWanted = false;
    }

    /// <summary>Finds a blur from an earlier frame, and holds on to it for this one.</summary>
    /// <param name="under">What's drawn under it, summed up.</param>
    public Pane? Find(Rect area, int reach, Fingerprint under)
    {
        foreach (var pane in panes)
        {
            if (pane.Area != area || pane.Reach != reach || pane.Under != under)
                continue;
            pane.IsWanted = true;
            return pane;
        }

        return null;
    }

    /// <summary>Makes room for a blur, in place of one this frame doesn't want if it can.</summary>
    /// <exception cref="OutOfMemoryException">There's no room for it.</exception>
    public Pane Make(Rect area, int reach, Fingerprint under)
    {
        // One for the same place is the first to go, since what was under it has changed.
        var spare = panes.FindIndex(pane => !pane.IsWanted && pane.Area == area);
        if (spare < 0 && panes.Count >= MostKept)
            spare = panes.FindIndex(pane => !pane.IsWanted);

        int[] room = [];
        if (spare >= 0)
        {
            room = panes[spare].Blurred;
            panes.RemoveAt(spare);
        }

        if (room.Length < area.Width * area.Height)
            room = LargeArray.Of<int>(area.Width * area.Height);
        Pane made = new(area, reach, under, room) { IsWanted = true };
        panes.Add(made);
        return made;
    }

    /// <summary>Forgets every blur, when one of them may be half done.</summary>
    public void Clear() => panes.Clear();

    /// <param name="Blurred">The blur, row by row, with room to spare after it.</param>
    internal sealed record Pane(Rect Area, int Reach, Fingerprint Under, int[] Blurred)
    {
        public bool IsWanted { get; set; }

        /// <summary>Whether the blur has been worked out, rather than only having room.</summary>
        public bool IsBlurred { get; set; }
    }
}
