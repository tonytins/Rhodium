using Avalonia;
using Avalonia.Automation;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Roundhouse.Panes;

/// <summary>What's in the interface, one row for each element, inside the one it belongs to.</summary>
public sealed class OutlinePane : DockPanel
{
    private const double Indent = 12;

    private readonly AvaloniaList<OutlineRow> rows = [];
    private bool isFollowing;

    public OutlinePane()
    {
        TextBlock header = new() { Text = Words.Of("outline"), Margin = new Thickness(12, 9, 12, 4) };
        header.Classes.Add("header");
        SetDock(header, Dock.Top);
        List = new ListBox
        {
            ItemsSource = rows,
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = new Thickness(0, 0, 0, 6),
            ItemTemplate = new FuncDataTemplate<OutlineRow>((row, _) => row is null ? null : RowFor(row)),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(List, Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
        List.Classes.Add("rows");
        AutomationProperties.SetName(List, Words.Of("outline"));
        List.ContainerPrepared += (_, e) =>
        {
            var row = rows[e.Index];
            AutomationProperties.SetName(e.Container, row.Detail.Length > 0 ? $"{row.Kind}, {row.Detail.ReplaceLineEndings(" ")}" : row.Kind);
        };
        List.SelectionChanged += (_, _) =>
        {
            if (!isFollowing && List.SelectedItem is OutlineRow row)
                Chose?.Invoke(row.Element);
        };
        List.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Delete or Key.Back) || e.KeyModifiers != KeyModifiers.None)
                return;
            Deleted?.Invoke();
            e.Handled = true;
        };
        Children.AddRange([header, List]);
    }

    /// <summary>Someone chose an element here.</summary>
    public event Action<int>? Chose;

    /// <summary>A key asks for the chosen element to go.</summary>
    public event Action? Deleted;

    public ListBox List { get; }

    /// <summary>Gives the chosen row the keyboard.</summary>
    public void TakeKeyboard()
    {
        if (List.SelectedItem is { } row && List.ContainerFromItem(row) is { } container)
            container.Focus(NavigationMethod.Tab);
        else
            List.Focus(NavigationMethod.Tab);
    }

    /// <summary>Shows an outline, and what's chosen in it. Rows that haven't changed stay as they are, so the list keeps its place.</summary>
    public void Show(IReadOnlyList<OutlineRow> outline, int? chosen)
    {
        ArgumentNullException.ThrowIfNull(outline);
        isFollowing = true;
        try
        {
            var same = 0;
            while (same < rows.Count && same < outline.Count && rows[same] == outline[same])
                same++;

            // A row is known by its place, so one added in the middle changes every row after it.
            rows.RemoveRange(same, rows.Count - same);
            rows.AddRange(outline.Skip(same));
            Choose(chosen);
        }
        finally
        {
            isFollowing = false;
        }
    }

    private void Choose(int? chosen)
    {
        if (List.SelectedIndex == (chosen ?? -1))
            return;
        List.SelectedIndex = chosen ?? -1;
        if (chosen is { } row)
            List.ScrollIntoView(row);
    }

    private static DockPanel RowFor(OutlineRow row)
    {
        TextBlock kind = new() { Text = row.Kind, Margin = new Thickness(row.Depth * Indent, 0, 6, 0) };
        SetDock(kind, Dock.Left);
        TextBlock detail = new()
        {
            // One long line would be a row of its own height.
            Text = row.Detail.ReplaceLineEndings(" "),
            TextAlignment = TextAlignment.Right,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        detail.Classes.Add("detail");
        return new DockPanel { Children = { kind, detail } };
    }
}
