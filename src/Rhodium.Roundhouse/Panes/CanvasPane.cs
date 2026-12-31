using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Threading;
using Rhodium.Desktop.Shells;
using Rhodium.Roundhouse.Interfaces;
using DocumentKind = Rhodium.Interface.Documents.DocumentKind;

namespace Rhodium.Roundhouse.Panes;

/// <summary>The room an interface is drawn in, and the strip under it that says how: which shell and appearance, how big a screen, and how close.</summary>
internal sealed class CanvasPane
{
    private readonly TextBlock size = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly PopupKey screens;
    private readonly ChoiceKeys zoom;
    private readonly ChoiceKeys shells;
    private readonly ChoiceKeys appearances;
    private OpenInterface? open;

    // What someone chose, or null while it goes by the room there is.
    private bool? chosenFit;
    private bool isDrawingDue;

    public CanvasPane()
    {
        screens = new PopupKey(Words.Of("screen"), chosen => Look(Options with { Screen = CanvasOptions.Screens[chosen] }));
        (screens.Button.Height, screens.Button.FontSize) = (23, 12);
        zoom = new ChoiceKeys(chosen => Zoom(chosen == 0), Words.Of("fit"), Words.Of("fullSize"));
        shells = new ChoiceKeys(chosen => Look(Options with { Shell = (ShellKind)chosen }), Words.Of("dock"), Words.Of("taskbar"));
        appearances = new ChoiceKeys(chosen => Look(Options with { IsDark = chosen == 1 }), Words.Of("light"), Words.Of("dark"));
        Room = new ScrollViewer { Content = View, Focusable = false };
        Room.SizeChanged += (_, _) => Fit();

        StackPanel looks = new() { Orientation = Orientation.Horizontal, Spacing = 8, Children = { shells.Row, appearances.Row } };
        DockPanel.SetDock(looks, Dock.Right);
        size.Classes.Add("header");
        Strip = Panes.Fill.With("Chrome", new Border
        {
            Height = 34,
            Padding = new Thickness(10, 0),
            BorderThickness = new Thickness(0, 1),
            Child = new DockPanel
            {
                Children = { looks, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { size, screens.Button, zoom.Row } } },
            },
        });
    }

    /// <summary>Someone wants to see it another way.</summary>
    public event Action? Changed;

    /// <summary>It has caught up with what was typed.</summary>
    public event Action? Drawn;

    public InterfaceCanvasView View { get; } = new();

    public ScrollViewer Room { get; }

    public Border Strip { get; }

    public CanvasOptions Options { get; private set; } = new();

    /// <summary>What's drawn, or <see langword="null"/>.</summary>
    public InterfaceCanvas? Shown { get; private set; }

    /// <summary>Why it can't be drawn, or <see langword="null"/>.</summary>
    public string? Problem { get; private set; }

    /// <summary>Draws another interface from now on, or nothing.</summary>
    public void Open(OpenInterface? opened)
    {
        (open, chosenFit, Shown, Problem) = (opened, null, null, null);
        Draw();
    }

    public void Look(CanvasOptions changed)
    {
        Options = changed;
        Draw();
        Changed?.Invoke();
    }

    public void Zoom(bool isFit)
    {
        chosenFit = isFit;
        Fit();
        Changed?.Invoke();
    }

    /// <summary>Draws once for everything typed before there's time to.</summary>
    public void DrawSoon()
    {
        if (isDrawingDue)
            return;
        isDrawingDue = true;
        Dispatcher.UIThread.Post(() =>
        {
            if (isDrawingDue)
                Draw();
            Drawn?.Invoke();
        }, DispatcherPriority.Background);
    }

    public void Draw()
    {
        isDrawingDue = false;
        (Shown, Problem) = open?.Draw(Options) ?? (null, null);
        View.Show(Shown, open?.Chosen, Options.IsDark);
        Fit();
    }

    /// <summary>Brings the strip up to date.</summary>
    public void Refresh()
    {
        if (open?.Reading?.Document.Window is { } window)
        {
            var isWindow = window.Kind == DocumentKind.Window;
            size.Text = Words.With("size", $"{window.Width}", $"{window.Height}");
            size.IsVisible = isWindow;
            screens.Button.IsVisible = !isWindow;
        }
        else
        {
            size.IsVisible = screens.Button.IsVisible = false;
        }

        screens.Show([.. CanvasOptions.Screens.Select(NameOf)], CanvasOptions.Screens.ToList().IndexOf(Options.Screen));
        (shells.Chosen, appearances.Chosen) = ((int)Options.Shell, Options.IsDark ? 1 : 0);
    }

    internal static string NameOf((int Width, int Height) screen) => Words.With("size", $"{screen.Width}", $"{screen.Height}");

    private void Fit()
    {
        var hasRoom = View.FitsIn(Room.Bounds.Size);
        var isFit = chosenFit ?? !hasRoom;
        var bars = isFit ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        (Room.HorizontalScrollBarVisibility, Room.VerticalScrollBarVisibility) = (bars, bars);
        View.IsFit = isFit;
        zoom.Chosen = isFit ? 0 : 1;

        // There's nothing to choose for a window with room to spare.
        zoom.Row.IsVisible = open?.Reading?.Document.Window.Kind is { } kind && (kind != DocumentKind.Window || !hasRoom);
    }
}
