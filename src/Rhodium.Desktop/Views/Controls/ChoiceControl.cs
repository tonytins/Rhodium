using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>Things to choose one of: which there are, and which it is. How they're shown is up to each kind.</summary>
internal abstract class ChoiceControl(ChoiceElement element, IControlHost host) : Control(element, host)
{
    public IReadOnlyList<InterfaceItem> Items { get; private set; } = element.Items;

    /// <summary>Which is chosen, counting from 0, or <see langword="null"/>.</summary>
    public int? Chosen { get; private set; }

    /// <summary>Whether one always has to be, so long as there are any.</summary>
    public virtual bool NeedsChoice => false;

    /// <summary>Whether choosing shows something else in the window, so everything has to be placed again.</summary>
    public virtual bool ChangesWhatShows => false;

    /// <summary>Where one of its things is in the view, which can be past its edge.</summary>
    public abstract Rect PlaceOf(int index);

    /// <summary>Scrolls until one can be seen.</summary>
    public virtual void Reveal(int index)
    {
    }

    /// <summary>Replaces what it holds. Nothing is chosen afterwards, unless something has to be.</summary>
    public virtual void SetItems(IReadOnlyList<InterfaceItem> items)
    {
        Items = items;
        StartOver();
    }

    /// <summary>Chooses from code, which reports nothing.</summary>
    /// <returns>Whether that's different.</returns>
    public bool SetChosen(int? index)
    {
        var isDifferent = Chosen != index;
        Chosen = index;
        if (index is { } shown)
            Reveal(shown);
        return isDifferent;
    }

    /// <summary>Chooses one because someone did.</summary>
    public void Choose(int? index)
    {
        if (index is { } shown)
            Reveal(shown);
        if (index == Chosen)
            return;

        Chosen = index;
        Host.Redraw();
        ChoiceMade();
        ReportChosen(ViewEventKind.Chosen);
    }

    /// <summary>The next one after a place that starts with a character, going around, so pressing it again moves on.</summary>
    public int? StartingWith(char character, int? after)
    {
        if (char.IsControl(character) || character == ' ')
            return null;
        var from = after ?? -1;
        for (var step = 1; step <= Items.Count; step++)
        {
            var index = (from + step) % Items.Count;
            if (Items[index].Text.StartsWith(character.ToString(), StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return null;
    }

    /// <summary>Puts back what's chosen when nobody has chosen yet.</summary>
    protected void StartOver() => Chosen = NeedsChoice && Items.Count > 0 ? 0 : null;

    protected virtual void ChoiceMade()
    {
    }

    protected void ReportChosen(ViewEventKind kind) => Host.Report(new ViewEvent(Element.Name!, kind)
    {
        Index = Chosen,
        Item = Chosen is { } index ? Items[index].Name : null,
    });
}
