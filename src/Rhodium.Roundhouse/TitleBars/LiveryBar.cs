using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Rhodium.Roundhouse.TitleBars;

/// <summary>
/// The bar along the top of a Roundhouse window, which is the window's title bar where the computer allows it
/// (<see cref="TitleBarRules.Merges()"/>), and is under the window manager's where it doesn't.
/// </summary>
/// <remarks>
/// The window's own buttons are the computer's: where macOS and Windows have them, or drawn at the right on Linux. Call <see cref="Attach"/>
/// once the bar has everything in it. How it looks is in <c>Look/Controls.axaml</c>.
/// </remarks>
public sealed class LiveryBar : Border
{
    public const double BarHeight = 38;

    /// <summary>The shortest title bar the bar's buttons fit in.</summary>
    private const double MinimumMacHeight = 34;

    // What macOS's buttons take at the left, with a gap after them. Avalonia doesn't say.
    private const double MacButtonsWidth = 70;

    private const double Edge = 10;

    private readonly TitleBarPanel content = new();
    private readonly StackPanel start = Row();
    private readonly StackPanel end = Row();
    private readonly StackPanel frameButtons = new() { Orientation = Orientation.Horizontal, Margin = new(4, 0, 0, 0), IsVisible = false };
    private readonly ContentControl title = new() { VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
    private readonly Button maximize;
    private Window? host;
    private bool isMerged;
    private bool areMacButtonsCentred;

    public LiveryBar()
    {
        Height = BarHeight;
        maximize = FrameButton(Words.Of("maximize"), "M 0.5,0.5 H 9.5 V 9.5 H 0.5 Z", ToggleMaximized);
        frameButtons.Children.AddRange(
        [
            FrameButton(Words.Of("minimize"), "M 0.5,8.5 H 9.5", () => host!.WindowState = WindowState.Minimized),
            maximize,
            FrameButton(Words.Of("close"), "M 0.5,0.5 L 9.5,9.5 M 9.5,0.5 L 0.5,9.5", () => host!.Close()),
        ]);
        end.Children.Add(frameButtons);
        content.Children.AddRange([start, title, end]);
        Child = content;
        DoubleTapped += OnDoubleTapped;
    }

    /// <summary>What's in the middle. It takes no clicks, so the bar can be dragged by it.</summary>
    public Control? Title
    {
        get => title.Content as Control;
        set => title.Content = value;
    }

    /// <summary>Adds something at the left.</summary>
    public void AddStart(Control control) => start.Children.Add(control);

    /// <summary>Adds something at the right, before the window's own buttons.</summary>
    public void AddEnd(Control control) => end.Children.Insert(end.Children.Count - 1, control);

    /// <summary>Makes this a window's bar.</summary>
    /// <param name="merged">Whether it's the window's title bar.</param>
    public void Attach(Window window, bool merged)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (host is not null)
            throw new InvalidOperationException("The bar already belongs to a window.");

        (host, isMerged) = (window, merged);
        window.PropertyChanged += OnHostPropertyChanged;
        if (merged)
        {
            window.ExtendClientAreaToDecorationsHint = true;
            window.ExtendClientAreaTitleBarHeightHint = Height;

            // The bar drags the window, and what's on it takes clicks.
            WindowDecorationProperties.SetElementRole(this, WindowDecorationsElementRole.TitleBar);
            foreach (var button in this.GetLogicalDescendants().OfType<Button>())
                WindowDecorationProperties.SetElementRole(button, WindowDecorationsElementRole.User);
            if (OperatingSystem.IsLinux() && window.TryFindResource("FrameOnly", out var theme) && theme is ControlTheme frameOnly)
                window.WindowDecorationsTheme = frameOnly;
            window.Opened += (_, _) =>
            {
                if (OperatingSystem.IsMacOS())
                    CentreMacButtons(window);
            };
        }

        Place();
    }

    /// <summary>The room to leave for window buttons the computer draws over the bar.</summary>
    /// <param name="margin">What the window says its decorations take.</param>
    internal static Thickness SystemButtonsInset(bool merged, bool drawsButtons, bool macOS, WindowState state, Thickness margin)
    {
        if (!merged || drawsButtons)
            return default;
        if (macOS)
            return state == WindowState.FullScreen ? default : new Thickness(MacButtonsWidth, 0, 0, 0);
        return new Thickness(margin.Left, 0, margin.Right, 0);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("macos")]
    private void CentreMacButtons(Window window)
    {
        if (areMacButtonsCentred || window.WindowState == WindowState.FullScreen || !MacTitleBar.CentreButtons(window))
            return;
        areMacButtonsCentred = true;

        // The title bar is as tall as macOS wants now, and the bar follows it.
        window.ExtendClientAreaTitleBarHeightHint = -1;
        Place();
    }

    // In full screen, macOS would keep the toolbar that centres the buttons on a strip of its own, over the bar.
    [System.Runtime.Versioning.SupportedOSPlatform("macos")]
    private void LeaveMacButtons(Window window)
    {
        if (!areMacButtonsCentred)
            return;
        MacTitleBar.LeaveButtons(window);
        areMacButtonsCentred = false;
        window.ExtendClientAreaTitleBarHeightHint = BarHeight;
        Height = BarHeight;
    }

    private void OnHostPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == Window.WindowStateProperty && isMerged && OperatingSystem.IsMacOS() && host is { IsVisible: true } window)
        {
            if (window.WindowState == WindowState.FullScreen)
                LeaveMacButtons(window);
            else
                CentreMacButtons(window);
        }

        if (change.Property == Window.WindowDecorationMarginProperty || change.Property == Window.WindowStateProperty)
            Place();
    }

    private void Place()
    {
        var window = host!;
        var drawsButtons = isMerged && OperatingSystem.IsLinux() && window.WindowState != WindowState.FullScreen;
        frameButtons.IsVisible = drawsButtons;
        maximize.IsVisible = window.CanResize;
        Call(maximize, window.WindowState == WindowState.Maximized ? Words.Of("restore") : Words.Of("maximize"));
        if (areMacButtonsCentred)
            Height = window.WindowDecorationMargin.Top is >= MinimumMacHeight and var tall ? tall : BarHeight;
        var system = SystemButtonsInset(isMerged, drawsButtons, OperatingSystem.IsMacOS(), window.WindowState, window.WindowDecorationMargin);
        content.Margin = new Thickness(Edge + system.Left, 0, (drawsButtons ? 2 : Edge) + system.Right, 0);
    }

    private void ToggleMaximized()
    {
        if (host is { CanResize: true })
            host.WindowState = host.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (isMerged && e.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) is null)
            ToggleMaximized();
    }

    private static StackPanel Row() =>
        new() { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };

    private static Button FrameButton(string name, string shape, Action press)
    {
        Button button = new()
        {
            Content = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(shape), Width = 10, Height = 10 },
            Focusable = false,
        };
        button.Classes.Add("frame");
        Call(button, name);
        button.Click += (_, _) => press();
        return button;
    }

    private static void Call(Button button, string name)
    {
        AutomationProperties.SetName(button, name);
        ToolTip.SetTip(button, name);
    }
}
