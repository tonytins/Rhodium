using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Drawers;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Keyboard;
using Rhodium.Desktop.Lock;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Time;
using Rhodium.Vdb;

namespace Rhodium.Desktop;

/// <summary>What the mouse and keyboard did since the last frame.</summary>
/// <param name="Keys">The keys pressed, in order.</param>
/// <param name="Now">The time since the desktop opened.</param>
/// <param name="Wheel">How many notches the wheel turned, towards the end of what it scrolls when it's more than 0.</param>
public readonly record struct DesktopInput(
    int X, int Y, bool IsButtonDown, IReadOnlyList<KeyPress> Keys, TimeSpan Now, int Wheel = 0);

/// <summary>
/// One visit to the desktop. It's told what the mouse and keyboard did, passes it to whichever part it's for, and says
/// whether there's anything new to draw. The parts have the rules.
/// </summary>
public sealed class DesktopSession
{
    // How far a window goes for one press of a key.
    private const int KeyStep = 24;

    // How far one notch of the wheel goes, which is three rows of a list.
    private const int WheelStep = DesktopLook.RowHeight * 3;

    // More than anyone can turn it in a frame, so a mouse that reports nonsense can't overflow anything.
    private const int MostWheel = 100;

    private readonly int width;
    private readonly int height;
    private DesktopRoom room;
    private readonly WindowManager windows;
    private DesktopLook look;
    private Picture? wallpaper;
    private readonly Dialogs dialogs;
    private readonly Clipboard clipboard;
    private readonly SystemMenu system;
    private readonly MenuBar menus;
    private readonly WindowMouse mouse;
    private readonly NotificationCenter notifications;
    private readonly ScreenLock screenLock;
    private readonly LockScreen lockScreen;
    private readonly OpenDrawer drawer;
    private readonly Dictionary<DesktopWindow, BarMenu> statusItems = [];
    private readonly BarMenu bell;
    private (DesktopWindow? Front, int Minimized, DesktopApp? Beside, Rect Row) menusAreFor;
    private readonly VdbAccess? vdb;
    private readonly Func<IReadOnlyList<ListedApp>>? listApps;
    private (int Changes, IReadOnlyList<TrustedComputer>? Connected) itemsAreFor = (-1, null);
    private int notificationsDrawn;
    private DateTime? clockShows;
    private DesktopWindow? panelInUse;
    private (int X, int Y) pointer;
    private bool wasButtonDown;
    private bool menusHaveMouse;
    private bool drawerHasMouse;

    // What a popup has open, and whether a click that started while it was has yet to end.
    private ChoiceMenu? choices;
    private bool choicesHaveMouse;

    // What was open beside the windows when the mouse went down somewhere else.
    private DrawerContent? clickedAwayFrom;
    private bool isFirstFrame = true;

    /// <param name="desktopApp">
    /// The app the system's menu can always open, so there's something to do when every window is closed.
    /// </param>
    /// <param name="notifications">What apps have said, and the clock. Left out, there's neither.</param>
    /// <param name="vdb">Which computer is connected, for the menu bar to say so. Left out, none ever is.</param>
    /// <param name="openSettings">Opens Settings, at one of its pages if it's given one. Left out, the menus don't offer it.</param>
    /// <param name="showRunningApps">Shows what's open, to end some of it. Left out, neither the menus nor its keys do anything.</param>
    /// <param name="apps">What gives every app there is to open, for a shell with nothing else on the screen to open them from.</param>
    /// <param name="screenLock">Whether the screen is locked. Left out, nothing here locks it.</param>
    public DesktopSession(
        int width, int height, WindowManager windows, DesktopLook look, Dialogs dialogs, Clipboard clipboard,
        (string Name, Action Open)? desktopApp = null, NotificationCenter? notifications = null, VdbAccess? vdb = null,
        Action<string?>? openSettings = null, Action? showRunningApps = null, AppWindows? apps = null,
        ScreenLock? screenLock = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(clipboard);
        this.width = width;
        this.height = height;
        room = new DesktopRoom(width, height, windows.Shell);
        this.windows = windows;
        this.look = look;
        this.dialogs = dialogs;
        this.clipboard = clipboard;
        this.vdb = vdb;
        listApps = apps is null ? null : apps.List;
        system = new SystemMenu(() => IsFinished = true, desktopApp, openSettings, showRunningApps, screenLock is null ? null : screenLock.Lock);
        menus = new MenuBar(dialogs.Typeface, room);
        mouse = new WindowMouse(windows, room);
        drawer = new OpenDrawer(room.Inside);
        this.notifications = notifications ?? new NotificationCenter();
        this.notifications.StartOver();

        // Only the desktop can be locked, and this is a new visit to it.
        this.screenLock = screenLock ?? new ScreenLock();
        this.screenLock.Open();
        lockScreen = new LockScreen(this.screenLock, dialogs.Text, dialogs.Typeface, () => this.notifications.Now, width, height);
        bell = new BarMenu(dialogs.Text["notifications"], BarTitle.Bell, [])
        {
            Pressed = ToggleHistory,
            Opened = () => drawer.Content is HistoryDrawer,
            HasNews = () => this.notifications.HasUnseen,
        };
    }

    /// <summary>What the desktop looks like now.</summary>
    public DesktopLook Look => look;

    /// <summary>What's behind the windows, or <see langword="null"/> for a plain colour.</summary>
    public Picture? Wallpaper => wallpaper;

    /// <summary>Changes how it looks.</summary>
    /// <param name="wallpaper">What goes behind the windows, as big as the screen, or <see langword="null"/> for a plain colour.</param>
    public void Show(DesktopLook look, Picture? wallpaper)
    {
        ArgumentNullException.ThrowIfNull(look);
        (this.look, this.wallpaper) = (look, wallpaper);
        (windows.NeedsDrawing, lockScreen.NeedsDrawing) = (true, true);
    }

    /// <summary>Whether the lock screen covers everything, and the mouse has nothing to point at.</summary>
    public bool IsCovered => lockScreen.IsUp;

    /// <summary>Whether someone asked to go back to the prompt.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>What has the keyboard: the window in front, or what an app has open beside it.</summary>
    public DesktopWindow? Focused => IsOnDrawer && drawer.Content is AppContent { Window: var beside } ? beside : windows.Front;

    /// <summary>Where a status item is in the menu bar. It's empty when there's no room for it.</summary>
    public Rect PlaceOf(DesktopWindow statusItem) => statusItems.TryGetValue(statusItem, out var item) ? menus.PlaceOf(item) : default;

    /// <summary>How big the screen is.</summary>
    public (int Width, int Height) Size => (width, height);

    /// <summary>Whether the mouse button is held down, so whatever is under it is in use.</summary>
    internal bool IsButtonDown => wasButtonDown;

    internal MenuBar Menus => menus;

    /// <summary>What a popup has open to choose from, or <see langword="null"/>.</summary>
    internal ChoiceMenu? Choices => choices;

    /// <summary>Where the mouse was in the last frame.</summary>
    internal (int X, int Y) Pointer => pointer;

    internal OpenDrawer Drawer => drawer;

    // An alert is over a drawer, and so is what's over everything, so it's what someone is looking at.
    private bool IsOnDrawer => drawer.Content is not null && windows.Front is not { IsAlert: true } && windows.Above is null;

    // The panel can go at any time, and the keyboard goes back to the window in front when it does.
    private bool IsOnPanel => panelInUse is not null && panelInUse == windows.Panel;

    /// <summary>Takes what happened since the last frame.</summary>
    /// <returns>Whether the desktop looks different, and needs drawing.</returns>
    public bool Update(DesktopInput input)
    {
        var wasCovered = IsCovered;
        lockScreen.Hear(input.Now);
        KeepUp();
        UpdatePointer(input);
        ReportWhatsLeft();
        foreach (var key in input.Keys)
        {
            // What came before may have closed a window, or brought another forward.
            KeepUp();
            Press(key, input.Now);
            ReportWhatsLeft();
        }

        KeepUp();
        menus.Tick(input.Now);
        if (screenLock.IsLocked)
            notifications.SetAside();
        else
            notifications.Tick(input.Now);
        if (IsFinished)
            drawer.Close();
        drawer.Tick(input.Now, look.Appearance.HasMotion);

        var needsDrawing = isFirstFrame || windows.NeedsDrawing || menus.NeedsDrawing || notificationsDrawn != notifications.Changes;
        needsDrawing |= drawer.TakeNeedsDrawing();
        notificationsDrawn = notifications.Changes;
        isFirstFrame = false;
        windows.NeedsDrawing = false;
        menus.NeedsDrawing = false;
        foreach (var window in windows.All)
        {
            // What changes in a window that's minimized shows once it's back.
            window.View.Tick(input.Now);
            if (!windows.IsShown(window))
                continue;
            needsDrawing |= window.View.NeedsDrawing;
            window.View.NeedsDrawing = false;
        }

        // Nothing under it can be seen, and all of it is drawn again once it's gone.
        if (!screenLock.IsLocked)
            return needsDrawing || wasCovered;
        if (!IsCovered)
            Cover();
        return lockScreen.Tick();
    }

    // What's open stays as it is, except for what was only open to be chosen from, and whatever the mouse had hold of.
    private void Cover()
    {
        LetGo();
        menus.Close();
        mouse.Over(-1, -1, isFree: false);
        lockScreen.Arrive();
    }

    /// <summary>
    /// Puts a window where it can be used, as someone going to it would: in front, with nothing open over it, and with the keyboard.
    /// </summary>
    /// <param name="keepsChoices">Whether what one of its popups has open stays, for a key that's meant for it.</param>
    /// <returns>Why it can't be, or <see langword="null"/>.</returns>
    internal string? GoTo(DesktopWindow window, bool keepsChoices = false)
    {
        KeepUp();
        if (windows.Above is { } above)
            return $"{above.Title} is open over it";
        if (!keepsChoices || choices?.Window != window)
            CloseChoices();
        var isDrawer = drawer.Content is AppContent { Window: var beside } && beside == window;
        if (windows.IsWaiting(window) || (isDrawer && !IsOnDrawer))
            return "it's waiting for an alert to be answered";

        menus.Close();
        LeavePanel();
        if (isDrawer)
        {
            drawer.Arrive();
            return null;
        }

        // Closing a drawer runs its app's code, which can do anything to the windows.
        drawer.Close();
        windows.Raise(window);
        KeepUp();
        return windows.Front == window ? null : "it closed, or something opened in front of it";
    }

    /// <summary>Forgets the clicks so far, so that the next one is never the second of two.</summary>
    internal void ForgetClicks()
    {
        foreach (var window in windows.All)
            window.View.ForgetClick();
    }

    /// <summary>Whether a click at a point would land on a window, rather than on something over it or off the screen.</summary>
    internal bool CanReach(DesktopWindow window, int x, int y)
    {
        if (choices is not null || x < 0 || x >= width || y < 0 || y >= height || room.Bar.Contains(x, y))
            return false;
        return IsDrawerAt(x, y) ? drawer.Content is AppContent { Window: var beside } && beside == window : windows.At(x, y) == window;
    }

    /// <summary>Whether a key would go to an app's window or its menus, or move the window, rather than leave it for something else.</summary>
    internal bool IsForWindow(KeyPress key) =>
        OwnerOf(key, menus.Find(key)) is KeyOwner.Window or KeyOwner.Choices or KeyOwner.Shortcut or KeyOwner.Drawer or KeyOwner.Windows;

    /// <summary>Draws the desktop as it is. It changes nothing.</summary>
    public void Draw(IPainter painter)
    {
        ArgumentNullException.ThrowIfNull(painter);
        if (IsCovered)
        {
            DrawBackdrop(painter);
            lockScreen.Draw(painter, look);
            return;
        }

        var first = windows.FirstSeen;
        if (first == windows.Windows.Count || !windows.Windows[first].IsScreen)
        {
            DrawBackdrop(painter);
            if (windows.Desktop is { } desktop)
                WindowPainter.Draw(painter, look, desktop, desktop == windows.Front, down: null);
        }

        // A drawer is over the windows and under the alerts at the front. What's under a status item is part of the menu bar.
        var isFromBar = drawer.Content is { Edge: null };
        var behind = windows.BehindAlerts;
        for (var index = first; index <= windows.Windows.Count; index++)
        {
            if (index == behind && !isFromBar)
                DrawerPainter.Draw(painter, look, drawer);
            if (index == windows.Windows.Count)
                break;
            var window = windows.Windows[index];
            WindowPainter.Draw(painter, look, window, window == windows.Front, PushedOn(window), OpenMenuOf(window));
        }

        if (!room.IsBarAtBottom)
            DrawPanel(painter);
        if (isFromBar)
            DrawerPainter.Draw(painter, look, drawer);
        if (notifications.Toast is { } toast)
            DrawToast(painter, toast);
        if (choices is not null)
            MenuPainter.Draw(painter, look, choices);
        MenuPainter.DrawBar(painter, look, menus);
        if (room.IsBarAtBottom)
            DrawPanel(painter);
        MenuPainter.DrawOpen(painter, look, menus);
        if (windows.Above is not { } above)
            return;
        painter.Fill(room.Screen, Corners.Square, new Paint(DesktopLook.Shade));
        WindowPainter.Draw(painter, look, above, isFront: true, PushedOn(above));
    }

    private void DrawPanel(IPainter painter)
    {
        if (windows.Panel is { } panel)
            PanelPainter.Draw(painter, look, panel, IsOnPanel, width);
    }

    // The window in front is the only one whose menus can be open.
    private int OpenMenuOf(DesktopWindow window) => window == windows.FrontBelow ? menus.OpenIndex - menus.InBar : -1;

    private WindowButton? PushedOn(DesktopWindow window) => mouse.Pushed is var (pushed, button) && pushed == window ? button : null;

    /// <summary>Draws one window on the backdrop, as if nothing else were open.</summary>
    internal void Draw(IPainter painter, DesktopWindow window)
    {
        DrawBackdrop(painter);
        if (drawer.Content is AppContent { Window: var beside } && beside == window)
            DrawerPainter.Draw(painter, look, drawer);
        else
            WindowPainter.Draw(painter, look, window, window == windows.Front, down: null);
        if (choices?.Window == window)
            MenuPainter.Draw(painter, look, choices);
    }

    private void DrawBackdrop(IPainter painter)
    {
        Rect screen = new(0, 0, width, height);
        if (wallpaper is not null)
            painter.DrawPicture(wallpaper, screen);
        else
            painter.Fill(screen, Corners.Square, new Paint(look.Backdrop));
    }

    // It's only to be read, so a click goes to whatever it's over.
    private void DrawToast(IPainter painter, Notification toast)
    {
        const int Side = 10;
        const int End = 11;
        var height = CardPainter.HeightOf(toast, hasMore: false, painter.Typeface);
        var y = room.IsBarAtBottom ? room.Inside.Bottom - End - height : room.Inside.Y + End;
        Rect area = new(width - Side - CardPainter.Width, y, CardPainter.Width, height);
        painter.DrawShadow(area, look.FrontShadow);
        CardPainter.Draw(painter, look, area, toast, notifications.Describe(toast), more: null, isDown: false);
    }

    private void ToggleHistory()
    {
        if (drawer.Content is HistoryDrawer)
            drawer.Close();
        else
            drawer.Open(new HistoryDrawer(notifications, dialogs.Text, dialogs.Typeface));
    }

    private void ToggleStatusPanel(DesktopWindow item)
    {
        if (drawer.Content is StatusPanel { Window: var open } && open == item)
            drawer.Close();
        else
            drawer.Open(new StatusPanel(item, EditingIn(item), menus.PlaceOf(statusItems[item])));
    }

    private MenuLine[] EditingIn(DesktopWindow window) => [.. StandardMenus.Editing(window.View, dialogs.Text, clipboard)];

    // Apps open and close their own drawers, and one can go with its app.
    private void FollowDrawer()
    {
        if (windows.Drawer is { } opened)
        {
            if (drawer.Content is not AppDrawer { Window: var known } || known != opened)
                drawer.Open(new AppDrawer(opened, windows, EditingIn(opened)));
        }
        else if (drawer.Content is AppDrawer)
        {
            drawer.Close();
        }

        if (drawer.Content is StatusPanel { Window: var item } && !windows.IsOpen(item))
            drawer.Close();
    }

    // Whatever was just done had nothing to do with what's open, unless it closed it or opened another.
    private void LeaveDrawer(DrawerContent? wasOpen)
    {
        FollowDrawer();
        if (wasOpen is not null && drawer.Content == wasOpen)
            drawer.Close();
    }

    private BarMenu ForStatusItem(DesktopWindow item)
    {
        var face = item.View.Document.Window.Status!;
        var picture = face.Image is { } image ? item.View.FindPicture(image) : null;

        // With neither a title nor a picture that could be read, there'd be nothing to see.
        var title = item.Title.Length > 0 || picture is not null ? item.Title : item.App?.Name ?? "?";
        var lines = StandardMenus.ForStatusItem(item, dialogs.Text);
        Action pressed = item.View.Document.Roots.Count > 0 ? () => ToggleStatusPanel(item) : () => item.ReportMenu(face.Name ?? "");
        return new BarMenu(title, BarTitle.Status, lines)
        {
            Picture = picture,
            Pressed = pressed,
            Opened = () => drawer.Content is StatusPanel { Window: var open } && open == item,
        };
    }

    // It's the system's, so no app can put one there that looks like it. One computer can have two connections, such as someone's tools
    // and their agent's.
    private BarMenu ForComputers(IReadOnlyList<TrustedComputer> connected)
    {
        string[] said = [.. connected.Distinct().Select(computer =>
            dialogs.Text.With(connected.Count(other => other == computer) > 1 ? "computerConnectedTwice" : "computerConnected", computer.Name))];
        return new(string.Join(", ", said), BarTitle.Plug,
        [
            .. said.Select(line => new MenuLine(line) { Disabled = () => true }),
            MenuLine.Separator,
            new MenuLine(dialogs.Text["disconnect"]) { Chosen = vdb!.Disconnect },
            .. system.OpenSettings is { } openSettings ? (MenuLine[])[new(dialogs.Text["developerSettings"]) { Chosen = () => openSettings("developer") }] : [],
        ]);
    }

    private void KeepUpItems()
    {
        var connected = vdb?.Connected ?? [];
        if (itemsAreFor != (windows.StatusChanges, connected))
        {
            itemsAreFor = (windows.StatusChanges, connected);
            statusItems.Clear();
            foreach (var item in windows.StatusItems)
                statusItems[item] = ForStatusItem(item);

            // The newest is nearest the menus, and the first to go when there's no room.
            menus.ShowItems([.. windows.StatusItems.Reverse().Select(item => statusItems[item]), .. connected.Count == 0 ? (BarMenu[])[] : [ForComputers(connected)], bell]);
        }

        // It's only put into words when the minute changes.
        if (notifications.Now is { } now)
        {
            now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute));
            if (now != clockShows)
                menus.ShowClock(WallClock.FormatShort(now));
            clockShows = now;
        }
    }

    // Most of what happens in a window is passed on where it happens. The Edit menu, and code that changes a region's size,
    // work on a view directly. Hearing of it can close windows, so what's left is looked at again each time.
    private void ReportWhatsLeft()
    {
        for (var index = windows.All.Count - 1; index >= 0; index--)
        {
            if (index < windows.All.Count)
                windows.All[index].Report();
        }
    }

    // New windows get a place, and the bar shows the front one's menus.
    private void KeepUp()
    {
        if (windows.Shell != room.Shell)
            MoveTo(new DesktopRoom(width, height, windows.Shell));
        windows.PlaceNew(room, menus.PanelRoom);
        FollowDrawer();
        KeepUpItems();
        KeepUpChoices();
        KeepUpWindowMenus();
        var front = windows.FrontBelow;
        var beside = IsOnDrawer ? drawer.Content?.App : null;
        var now = (front, windows.MinimizedChanges, beside, front?.MenuRow ?? default);
        if (menus.Menus.Count > 0 && menusAreFor == now)
            return;

        menusAreFor = now;
        if (!room.IsBarAtBottom)
            menus.Show([StandardMenus.ForSystem(system, dialogs), .. StandardMenus.InBar(front, windows, dialogs, clipboard, beside)]);
        else if (beside is not null && beside != front?.App)
            menus.Show([StandardMenus.ForSystem(system with { Apps = listApps }, dialogs)], new WindowMenus(StandardMenus.Beside(beside, dialogs), dialogs.Typeface));
        else
            menus.Show([StandardMenus.ForSystem(system with { Apps = listApps }, dialogs)], front?.Menus, now.Item4);
    }

    // Nothing that was open, or being dragged, is where it was.
    private void MoveTo(DesktopRoom next)
    {
        room = next;
        LetGo();
        menus.MoveTo(room);
        drawer.MoveTo(room.Inside);
        menusAreFor = default;
        menus.Show([]);
        windows.NeedsDrawing = true;
    }

    private void LetGo()
    {
        CloseChoices();
        LeavePanel();
        mouse.MoveTo(room);
        (menusHaveMouse, drawerHasMouse, choicesHaveMouse, clickedAwayFrom) = (false, false, false, null);
    }

    // A window behind others shows its menus too. They come from its document, which never changes, so it's done once for each.
    private void KeepUpWindowMenus()
    {
        if (!room.IsBarAtBottom)
            return;
        foreach (var window in windows.All)
        {
            if (!window.HasMenuRow && window != windows.FrontBelow)
                continue;
            window.Menus ??= new WindowMenus(StandardMenus.InWindow(window, windows, dialogs, clipboard), dialogs.Typeface);
            window.Menus.Fit(window.MenuRow.Width);
        }
    }

    // A popup asks from inside its window, and what it opens reaches past that, so it's opened here.
    private void KeepUpChoices()
    {
        foreach (var window in windows.All)
        {
            if (window.View.TakeOpening() is not { } popup || !HasPopups(window) || !window.View.CanChooseIn(popup))
                continue;
            var isHeld = wasButtonDown && popup.Area.Offset(window.Content.X, window.Content.Y).Contains(pointer.X, pointer.Y);
            (choices, windows.NeedsDrawing) = (new ChoiceMenu(window, popup, dialogs.Typeface, room.Inside, isHeld ? pointer : null), true);
        }

        if (choices is not null && (IsFinished || !HasPopups(choices.Window) || !choices.IsStillFor))
            CloseChoices();

        // Anything over the window, such as an alert, is what someone is looking at now.
        bool HasPopups(DesktopWindow window) => window == windows.Front || window == Focused;
    }

    private void CloseChoices()
    {
        if (choices is null)
            return;
        (choices, windows.NeedsDrawing) = (null, true);
    }

    // Its window hears of the choice once the menu has gone, since what it does can open another.
    private void SettleChoices()
    {
        windows.NeedsDrawing = true;
        if (choices is not { IsFinished: true, Window: var window })
            return;
        CloseChoices();
        window.Report();
    }

    // Whichever part the button went down on has the mouse until it comes up.
    private void UpdatePointer(DesktopInput input)
    {
        var (x, y) = (input.X, input.Y);
        var wentDown = input.IsButtonDown && !wasButtonDown;
        var cameUp = !input.IsButtonDown && wasButtonDown;
        var hasMoved = (x, y) != pointer;
        wasButtonDown = input.IsButtonDown;
        pointer = (x, y);
        if (screenLock.IsLocked)
            return;

        // While a popup is open, a click anywhere else only closes it.
        if (wentDown && choices is not null)
        {
            choicesHaveMouse = true;
            choices.PointerDown(x, y);
            SettleChoices();
            return;
        }

        if (choices is not null && (hasMoved || cameUp))
        {
            if (hasMoved)
                choices.PointerMoved(x, y);
            if (cameUp)
                choices.PointerUp(x, y);
            SettleChoices();
        }

        if (choicesHaveMouse)
        {
            choicesHaveMouse = !cameUp;
            return;
        }

        if (wentDown)
        {
            LeavePanel();
            var isOnRow = !menus.IsOpen && GoToMenuRowAt(x, y);
            menusHaveMouse = windows.Above is null && (menus.IsOpen || isOnRow || IsBarAt(x, y));
            drawerHasMouse = !menusHaveMouse && IsDrawerAt(x, y);

            // It closes once the click is over, so that the button that opened it finds it open, and closes it.
            var isOnAlert = !menusHaveMouse && windows.Front is { IsAlert: true } && windows.At(x, y) is { IsAlert: true };
            clickedAwayFrom = drawerHasMouse || isOnAlert ? null : drawer.Content;
            if (menusHaveMouse)
                menus.PointerDown(x, y);
            else if (!drawerHasMouse)
                mouse.Down(x, y, input.Now);
            else if (drawer.HasArrived)
                drawer.Content!.PointerDown(x - drawer.Area.X, y - drawer.Area.Y, input.Now);
            return;
        }

        // A menu opened from the keyboard keeps the line that's lit until the mouse really moves.
        if (hasMoved && (menus.IsOpen || menusHaveMouse))
            menus.PointerMoved(x, y, input.Now);
        var inDrawer = drawerHasMouse && drawer.HasArrived ? drawer.Content : null;
        if (cameUp && menusHaveMouse)
            Choose(menus.PointerUp(x, y));
        else if (cameUp && drawerHasMouse)
            inDrawer?.PointerUp(x - drawer.Area.X, y - drawer.Area.Y);
        else if (cameUp)
            mouse.Up(x, y);
        else if (input.IsButtonDown && drawerHasMouse)
            inDrawer?.PointerMoved(x - drawer.Area.X, y - drawer.Area.Y);
        else if (input.IsButtonDown && !menusHaveMouse)
            mouse.Moved(x, y);
        if (cameUp)
        {
            LeaveDrawer(clickedAwayFrom);
            (menusHaveMouse, drawerHasMouse, clickedAwayFrom) = (false, false, null);
        }

        mouse.Over(x, y, isFree: !input.IsButtonDown && !menus.IsOpen && choices is null);

        // While the button is down, the mouse is already doing something with what the wheel would move.
        if (input.Wheel == 0 || input.IsButtonDown || menus.IsOpen)
            return;
        var distance = Math.Clamp(input.Wheel, -MostWheel, MostWheel) * WheelStep;
        if (choices is not null)
        {
            choices.Wheel(x, y, distance);
            SettleChoices();
            return;
        }

        if (!IsDrawerAt(x, y))
            mouse.Wheel(x, y, distance);
        else if (drawer.HasArrived)
            drawer.Content!.Wheel(x - drawer.Area.X, y - drawer.Area.Y, distance);
    }

    // The panel can be in the bar, and what's on it is its own.
    private bool IsBarAt(int x, int y) => room.Bar.Contains(x, y) && windows.Panel?.Area.Contains(x, y) != true;

    // The menus are the front window's, so pressing another's brings it forward first, and what's open beside the windows closes.
    private bool GoToMenuRowAt(int x, int y)
    {
        if (windows.Above is not null || room.Bar.Contains(x, y) || IsDrawerAt(x, y)
            || windows.At(x, y) is not { } window || !window.MenuRow.Contains(x, y) || windows.IsWaiting(window))
            return false;
        drawer.Close();
        windows.Raise(window);
        KeepUp();
        return windows.FrontBelow == window;
    }

    // The panel is over a drawer, and so are the alerts at the front.
    private bool IsDrawerAt(int x, int y)
    {
        if (windows.Above is not null || drawer.Content is not { } content || !drawer.Area.Contains(x, y))
            return false;
        return content.Edge is null || (windows.Panel?.Area.Contains(x, y) != true
            && !(windows.Front is { IsAlert: true } && windows.At(x, y) is { IsAlert: true }));
    }

    private KeyOwner OwnerOf(KeyPress key, MenuLine? shortcut)
    {
        var isWanted = IsOnDrawer ? drawer.Content!.Wants(key) : windows.Front?.View.Wants(key) == true;
        return KeyboardOwner.Of(key, new(menus.IsOpen, shortcut is not null, isWanted, IsOnPanel, IsOnDrawer, choices is not null, windows.Above is not null,
            lockScreen.Wants(key)));
    }

    private void Press(KeyPress key, TimeSpan now)
    {
        var shortcut = menus.Find(key);
        switch (OwnerOf(key, shortcut))
        {
            case KeyOwner.LockScreen:
                lockScreen.Press(key);
                break;
            case KeyOwner.Lock:
                system.Lock?.Invoke();
                break;
            case KeyOwner.Exit:
                IsFinished = true;
                break;
            case KeyOwner.RunningApps:
                ShowRunningApps();
                break;
            case KeyOwner.Choices:
                choices!.Press(key);
                SettleChoices();
                break;
            case KeyOwner.Menu:
                Choose(menus.Press(key));
                break;
            case KeyOwner.MenuBar:
                menus.OpenFirst();
                break;
            case KeyOwner.PanelToggle when IsOnPanel:
                LeavePanel();
                break;
            case KeyOwner.PanelToggle:
                drawer.Close();
                GoToPanel();
                break;
            case KeyOwner.Panel:
                PressOnPanel(key, now);
                break;
            case KeyOwner.Drawer when key is { Key: DesktopKey.Escape } or { Character: 'w', Control: true }:
                drawer.Close();
                break;
            case KeyOwner.Drawer:
                if (drawer.HasArrived)
                    drawer.Content!.Press(key, now);
                break;
            case KeyOwner.Windows when key.Key == DesktopKey.Tab:
                LeavePanel();
                drawer.Close();
                windows.Cycle(isBackward: key.Shift);
                if (windows.Front is { IsDesktop: true } desktop)
                    desktop.View.ShowFocus();
                break;
            case KeyOwner.Windows:
                MoveFront(key);
                break;
            case KeyOwner.Shortcut:
                Choose(shortcut);
                break;
            default:
                if (windows.Front is { } window)
                {
                    window.View.Press(key, now);
                    window.Report();
                }

                break;
        }
    }

    // It has nowhere to go but over what's open, so menus are put away first.
    private void ShowRunningApps()
    {
        if (system.ShowRunningApps is not { } show)
            return;
        CloseChoices();
        menus.Close();
        LeavePanel();
        show();
    }

    private void GoToPanel()
    {
        if (windows.Panel is not { } panel || panel.View.Document.Roots is not [var shelf, ..])
            return;

        // A click leaves the shelf with the keyboard and nothing chosen on it, so it has to arrive again.
        panel.View.Unfocus();
        if (panel.View.Focus(shelf))
            (panelInUse, windows.NeedsDrawing) = (panel, true);
    }

    // Opening something is what it's for, so the keyboard goes back to the windows afterwards, as it does with Escape.
    private void PressOnPanel(KeyPress key, TimeSpan now)
    {
        if (windows.Panel is not { } panel)
            return;
        panel.View.Press(key, now);
        panel.Report();
        if (key.Key is DesktopKey.Escape or DesktopKey.Enter || key is { Key: DesktopKey.Character, Character: ' ' })
            LeavePanel();
    }

    private void LeavePanel()
    {
        if (panelInUse is null)
            return;
        panelInUse.View.Unfocus();
        (panelInUse, windows.NeedsDrawing) = (null, true);
    }

    private void Choose(MenuLine? line)
    {
        if (line is not { CanChoose: true })
            return;
        var wasOpen = drawer.Content;
        line.Chosen?.Invoke();
        LeaveDrawer(wasOpen);
    }

    // With Shift, the arrows change its size instead.
    private void MoveFront(KeyPress key)
    {
        if (windows.Front is not { IsScreen: false } window)
            return;

        var (x, y) = key.Key switch
        {
            DesktopKey.Left => (-KeyStep, 0),
            DesktopKey.Right => (KeyStep, 0),
            DesktopKey.Up => (0, -KeyStep),
            _ => (0, KeyStep),
        };
        if (key.Shift)
            windows.Resize(window, window.View.Width + x, window.View.Height + y);
        else
            windows.Move(window, window.Area.X + x, window.Area.Y + y, room);
        window.Report();
    }
}
