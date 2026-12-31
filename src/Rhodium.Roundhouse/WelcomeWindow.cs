using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Rhodium.Roundhouse.Menus;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.TitleBars;

namespace Rhodium.Roundhouse;

/// <summary>What's there with nothing open: what was worked on lately, with the last already chosen, and ways to start or open something else.</summary>
internal sealed class WelcomeWindow : Window
{
    private readonly Memory memory;
    private readonly AppMenu menu;
    private readonly WindowParts parts;
    private readonly TextBlock none = new() { Text = Words.Of("noRecent"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Func<string, Task> open;
    private List<(RecentPlace Place, bool IsThere)> shown = [];

    /// <param name="open">Opens one of the recent ones.</param>
    /// <param name="commands">What else can be done from here.</param>
    public WelcomeWindow(Memory memory, Func<string, Task> open, FileCommands commands, WindowParts parts)
    {
        (this.memory, this.open, this.parts) = (memory, open, parts);
        Title = Words.Of("welcome");
        (Width, Height, CanResize) = (640, 374, false);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = new WindowIcon(Logo());
        menu = new AppMenu([commands.ForWelcome(Close, !parts.HasMenuBar)]);
        if (parts.HasMenuBar)
            NativeMenu.SetMenu(this, menu.MakeNative());

        List = new ListBox
        {
            Background = Brushes.Transparent,
            BorderThickness = default,
            ItemTemplate = new FuncDataTemplate<RecentPlace>((place, _) => place is null ? null : RowFor(place)),
        };
        List.Classes.Add("rows");
        ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(List, Words.Of("recent"));
        List.ContainerPrepared += (_, e) =>
        {
            var place = shown[e.Index].Place;
            AutomationProperties.SetName(e.Container, $"{place.Name}, {WhereIs(place)}");
        };
        List.SelectionChanged += (_, _) => Refresh();
        List.DoubleTapped += (_, e) =>
        {
            if (e.Source is Visual source && source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null)
                OpenChosen();
        };

        NewProject = Wide(Keys.Make(commands.NewProject.Title, commands.NewProject.Run));
        Remove = Keys.Make(Words.Of("removeFromList"), RemoveChosen);
        Open = Keys.MakeDefault(Words.Of("open"), OpenChosen);
        LiveryBar bar = new() { Title = SmallWindow.TitleOf(Title) };
        Content = Assemble(bar, commands);
        bar.Attach(this, parts.IsBarMerged);
        AddHandler(KeyDownEvent, OnKeys, RoutingStrategies.Tunnel);
        Activated += (_, _) =>
        {
            Classes.Remove("behind");

            // One that was missing may be back, such as with its drive. Otherwise the rows stay, and so does the keyboard.
            if (!shown.SequenceEqual(memory.Recent.Select(place => (place, place.IsThere))))
                Load(Chosen?.Path);
        };
        Deactivated += (_, _) => Classes.Add("behind");
        Load(null);
        Opened += (_, _) => TakeKeyboard();
    }

    /// <summary>Whether it's closing because Roundhouse is.</summary>
    internal bool IsQuitting { get; private set; }

    internal ListBox List { get; }

    internal Button NewProject { get; }

    internal Button Remove { get; }

    internal Button Open { get; }

    private RecentPlace? Chosen => List.SelectedItem as RecentPlace;

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        IsQuitting = e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown;
    }

    private void Load(string? chosen)
    {
        var recent = memory.Recent;
        shown = [.. recent.Select(place => (place, place.IsThere))];
        List.ItemsSource = recent;
        List.SelectedIndex = recent.Count == 0 ? -1 : Math.Max(0, recent.ToList().FindIndex(place => place.Path == chosen));
        none.IsVisible = recent.Count == 0;
        Refresh();
    }

    private void Refresh()
    {
        Remove.IsEnabled = Chosen is not null;
        Open.IsEnabled = Chosen is { IsThere: true };

        // With nothing to go on with, there's something to start.
        NewProject.Classes.Set("answer", Chosen is null);
    }

    private void TakeKeyboard()
    {
        if (Chosen is null)
            NewProject.Focus();
        else if (List.ContainerFromIndex(List.SelectedIndex) is { } row)
            row.Focus();
        else
            List.Focus();
    }

    private void OpenChosen()
    {
        if (Chosen is { IsThere: true } place)
            _ = open(place.Path);
    }

    private void RemoveChosen()
    {
        if (Chosen is not { } place)
            return;
        var at = List.SelectedIndex;
        memory.Remove(place.Path);
        var next = memory.Recent;
        Load(next.Count == 0 ? null : next[Math.Min(at, next.Count - 1)].Path);
        UpdateLayout();
        TakeKeyboard();
    }

    private void OnKeys(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && FocusManager?.GetFocusedElement() is not Button)
            OpenChosen();
        else if (e.Key is Key.Delete or Key.Back && e.KeyModifiers == KeyModifiers.None && List.IsKeyboardFocusWithin)
            RemoveChosen();
        else if (parts.HasMenuBar || !menu.Run(e))
            return;
        e.Handled = true;
    }

    private DockPanel Assemble(LiveryBar bar, FileCommands commands)
    {
        TextBlock version = new() { Text = Words.With("version", Program.Version.Number), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
        version.Classes.Add("header");
        Image logo = new() { Source = Logo(), Width = 76, Height = 76 };
        RenderOptions.SetBitmapInterpolationMode(logo, BitmapInterpolationMode.HighQuality);
        StackPanel keys = new()
        {
            Spacing = 8,
            Children =
            {
                NewProject,
                Wide(Keys.Make(commands.OpenProject.Title, commands.OpenProject.Run)),
                Wide(Keys.Make(commands.OpenInterface.Title, commands.OpenInterface.Run)),
            },
        };
        DockPanel.SetDock(keys, Dock.Bottom);
        var side = Fill.With("Chrome", new Border
        {
            Width = 190,
            Padding = new Thickness(16),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new DockPanel { Children = { keys, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { logo, version } } } },
        });
        DockPanel.SetDock(side, Dock.Left);

        var bottom = Fill.With("Chrome", new Border
        {
            Padding = new Thickness(10, 8),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { Remove, Open } },
        });
        DockPanel.SetDock(bottom, Dock.Bottom);
        TextBlock header = new() { Text = Words.Of("recent"), Margin = new Thickness(12, 9, 12, 4) };
        header.Classes.Add("header");
        DockPanel.SetDock(header, Dock.Top);
        none.Classes.Add("header");
        var main = Fill.With("Pane", new Border { Child = new DockPanel { Children = { bottom, header, new Panel { Children = { List, none } } } } });

        DockPanel inside = new() { Children = { side, main } };
        inside.Classes.Add("inside");
        DockPanel.SetDock(bar, Dock.Top);
        return new DockPanel { Children = { bar, inside } };
    }

    private static string WhereIs(RecentPlace place) => place.IsThere ? place.Folder : Words.With("missingFrom", place.Folder);

    private static DockPanel RowFor(RecentPlace place)
    {
        AppIcon icon = new(18);
        icon.Show(place.Icon, place.Name);
        DockPanel.SetDock(icon, Dock.Left);
        TextBlock name = new() { Text = place.Name, Margin = new Thickness(8, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 200 };
        DockPanel.SetDock(name, Dock.Left);
        TextBlock where = new()
        {
            Text = WhereIs(place),
            TextAlignment = TextAlignment.Right,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        where.Classes.Add("detail");
        if (!place.IsThere)
        {
            name.Classes.Add("quiet");
            icon.Opacity = 0.5;
        }

        ToolTip.SetTip(where, place.Path);
        return new DockPanel { Children = { icon, name, where } };
    }

    private static Bitmap Logo() => new(AssetLoader.Open(new Uri("avares://Roundhouse/Assets/Roundhouse.png")));

    private static Button Wide(Button key)
    {
        key.HorizontalAlignment = HorizontalAlignment.Stretch;
        return key;
    }
}
