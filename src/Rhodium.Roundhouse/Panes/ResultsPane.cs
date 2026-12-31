using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Testing;

namespace Rhodium.Roundhouse.Panes;

/// <summary>What came of testing the app, or what it printed on Rhodium, under whatever is open. It's only there when there's something to look at.</summary>
public sealed class ResultsPane : Border
{
    private const double Tallest = 160;

    private readonly TextBlock header = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private IReadOnlyList<ResultLine> lines = [];

    public ResultsPane()
    {
        header.Classes.Add("header");
        AutomationProperties.SetLiveSetting(header, AutomationLiveSetting.Polite);
        var close = Keys.Make(Words.Of("close"), () => Closed?.Invoke());
        (close.Height, close.FontSize) = (23, 12);
        CloseKey = close;
        DockPanel.SetDock(close, Dock.Right);
        var strip = Fill.With("Chrome", new Border
        {
            Height = 34,
            Padding = new Thickness(10, 0),
            BorderThickness = new Thickness(0, 1),
            Child = new DockPanel { Children = { close, header } },
        });
        DockPanel.SetDock(strip, Dock.Top);

        List = new ListBox
        {
            Focusable = true,
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = new Thickness(0, 4, 0, 6),
            ItemTemplate = new FuncDataTemplate<ResultLine>((line, _) => line is null ? null : RowFor(line)),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
        List.Classes.Add("rows");
        List.Classes.Add("results");
        List.ContainerPrepared += (_, e) => AutomationProperties.SetName(e.Container, NameOf(lines[e.Index]));
        List.SelectionChanged += (_, _) => Choose();

        // The one that's chosen can be gone back to.
        List.Tapped += (_, _) => Choose();

        // Before the list, which has an Enter of its own.
        List.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers != KeyModifiers.None)
                return;
            if (e.Key == Key.Escape)
                Closed?.Invoke();
            else if (e.Key is Key.Down or Key.Up && List.SelectedIndex < 0 && lines.Count > 0)
                ChooseFirst();
            else if (e.Key == Key.Enter && List.SelectedItem is ResultLine line)
                Entered?.Invoke(line);
            else
                return;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);

        Fill.With("Pane", this);
        MaxHeight = Tallest;
        Child = new DockPanel { Children = { strip, List } };
        IsVisible = false;
    }

    /// <summary>Someone chose a line, to see where it's from.</summary>
    public event Action<ResultLine>? Chose;

    /// <summary>Someone wants to work on the line that's chosen.</summary>
    public event Action<ResultLine>? Entered;

    /// <summary>Someone has seen enough.</summary>
    public event Action? Closed;

    public ListBox List { get; }

    internal Button CloseKey { get; }

    /// <summary>What's in the list.</summary>
    public IReadOnlyList<ResultLine> Lines => lines;

    internal string Heading => header.Text ?? "";

    public void Show(string heading, IReadOnlyList<ResultLine> shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        header.Text = heading;
        if (!ReferenceEquals(lines, shown))
        {
            List.ItemsSource = lines = shown;
            AutomationProperties.SetName(List, shown is [{ Kind: ResultKind.FailedTest }, ..] ? Words.Of("failedTests") : Words.Of("printed"));
        }

        IsVisible = true;
    }

    /// <summary>Adds lines, and stays at the last of them for someone who was there.</summary>
    public void KeepAtEnd(Action add)
    {
        ArgumentNullException.ThrowIfNull(add);
        var isAtEnd = List.SelectedIndex < 0 && (List.Scroll is not { } scroll || scroll.Offset.Y >= scroll.Extent.Height - scroll.Viewport.Height - 4);
        add();
        if (isAtEnd && IsVisible && lines.Count > 0)
            List.ScrollIntoView(lines.Count - 1);
    }

    /// <summary>Gives the list the keyboard.</summary>
    public void TakeKeyboard()
    {
        if (List.SelectedItem is { } row && List.ContainerFromItem(row) is { } container)
            container.Focus(NavigationMethod.Tab);
        else
            List.Focus(NavigationMethod.Tab);
    }

    // Going to the list isn't choosing anything in it, or the file that's open would change on the way past.
    private void ChooseFirst()
    {
        List.SelectedIndex = 0;
        TakeKeyboard();
    }

    private void Choose()
    {
        if (List.SelectedItem is ResultLine line)
            Chose?.Invoke(line);
    }

    private static string NameOf(ResultLine line)
    {
        var said = line.Kind == ResultKind.FailedTest ? $"{line.Heading}, {line.Words}" : line.Words;
        return line.Place is { } at ? $"{said}, {Words.With("fileLine", at.Name, $"{at.Line}")}" : said;
    }

    private static DockPanel RowFor(ResultLine line)
    {
        TextBlock place = new() { Text = line.Place is { } at ? Words.With("fileLine", at.Name, $"{at.Line}") : "", Margin = new Thickness(12, 0, 0, 0) };
        place.Classes.Add("detail");
        DockPanel.SetDock(place, Dock.Right);
        if (line.Kind != ResultKind.FailedTest)
        {
            // Its own words, so they're as they were written.
            TextBlock said = new() { Text = line.Words, TextWrapping = TextWrapping.Wrap, FontFamily = TextPane.Face, FontSize = 12, LineHeight = 18, FontFeatures = [FontFeature.Parse("-liga"), FontFeature.Parse("-calt")] };
            said.Classes.Set("error", line.Kind == ResultKind.Error);
            return new DockPanel { Margin = new Thickness(0, 1), Children = { place, said } };
        }

        DockPanel top = new() { Children = { place, new StrongText { Text = line.Heading, TextTrimming = TextTrimming.CharacterEllipsis } } };
        DockPanel.SetDock(top, Dock.Top);
        TextBlock why = new() { Text = line.Words, TextWrapping = TextWrapping.Wrap };
        why.Classes.Add("detail");
        return new DockPanel { Margin = new Thickness(0, 4, 0, 5), Children = { top, why } };
    }
}
