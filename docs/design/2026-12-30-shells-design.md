# The 0.4 shell screens

**Status:** built, all four phases. **For:** 0.4, Vela. **Date:** 2026-12-30.

0.4 lets the desktop be arranged in more than one way, gives an app the whole screen, and adds a lock screen. It also adds a way out
when part of the desktop stops working. [The design](2026-12-27-rhodium-design.md) has the look and the format as a whole. This says what 0.4
adds, and the order it's built in.

## The words

- **A shell** is an arrangement of the desktop: which app has the desktop, which has the panel, and where menus go.
- **A shell screen** is what a `<Shell>` document describes: an interface with no window around it.
- **The command shell** is the prompt.

## Why these together

- **One arrangement doesn't suit everybody.** Someone who comes from Windows looks for a taskbar and for menus in the window.
- **What can be replaced can break.** Once any app can have the desktop, there has to be a way back that doesn't depend on that app.
- **They share the same pieces.** A desktop, an app that fills the screen, and a lock screen are all one interface with no frame, in different
  places.

## Goals

- Two shells, **Dock** and **Taskbar**, that run the same apps with no change to them.
- `<Shell>`, with its spec, drawing, and tests.
- A desktop with icons on it, from Files, that any app can take the place of.
- A way back from anything that goes wrong, short of leaving the desktop.
- A lock screen.

## Non-goals

- **A mobile shell.** It wants touch, and one window filling the screen at a time. Nothing here should get in its way, and nothing is built for it.
- **Shells that people write themselves.** There are two, and the system has both. A format for them can come when there's a third.
- **Security.** The lock screen is a cover. Space opens it, and nothing should suggest otherwise.
- **Locking by itself** after a while.
- **Remembering the choice after a restart.** That comes with 0.5's disk.

## What was considered

| Question | Chosen | Not chosen |
| --- | --- | --- |
| What a shell is | A few choices: an app for the desktop, an app for the panel, and where menus go | One app that does it all, as Explorer is on Windows. When it stops, the desktop and the taskbar go together |
| Who draws menus and window frames | The system, in both shells | The shell. Every app would then depend on each shell getting them right |
| Taskbar's menu, clock, and bell | The system's bar, moved to the bottom. The panel app has only the row of windows | The panel app. The clock and the way to Settings would go whenever it crashed |
| What's on the desktop | The home folder | A Desktop folder of its own, which is one more place to look |
| Who can have the desktop | Any app that says it has one | Only the system's |
| After a shell is chosen | Ask whether to keep it, and go back after 15 seconds | Just change. Someone who can't find their way in the new one would be stuck there |
| Where a crash is dealt with | The supervisor counts, and one part of the desktop decides what comes back | Each part looking after itself |

Haiku has its desktop and its Deskbar as separate programs, and a window for stopping apps behind Ctrl+Alt+Del. KDE lets someone choose a whole
arrangement at once. Hudini shows the same interfaces with menus along the top or in the window.

## The two shells

| | Dock | Taskbar |
| --- | --- | --- |
| Desktop | Files | Files |
| Panel | Dock, floating above the bottom | Taskbar, in the bar along the bottom |
| The system's bar | At the top, 23 high | At the bottom, 35 high |
| Menus | In the bar, for the window in front | In each window, under its title |
| Window buttons | At the left, close first, sharing a row with the toolbar | At the right, close last, in a title bar of their own |
| Open apps from | The dock | The system's menu, which lists them |
| Minimized windows go to | The dock | Their button in the taskbar |

- **Dock is the default,** and what the system goes back to.
- **An app isn't told which it's in.** It gives its menus and its content, and the system puts them where they go. A window keeps the size of its
  content, so in Taskbar it's taller by a title bar of 26 and a row of menus of 23. One with no menus has no row for them.
- **The app's own menu** has About and Quit. In Taskbar, About goes in Help, and Quit at the end of File, so a window always has both.
- **Taskbar's system menu** opens upwards. It lists the apps, then what it has in Dock.
- **A button in the taskbar** brings its window forward. Pressing the front one's minimizes it. The front one's button is raised and bold, and a
  minimized one's is flat with a dashed edge, so neither depends on colour.
- **When there are too many buttons,** they get narrower, with the names shortened, and then the row scrolls.
- **Everything asks for the room that's left.** Where windows can go, where new ones open, and where notifications and drawers sit all come from one
  value that the shell sets, in place of the menu bar's height.

### Choosing one

Settings gets a **Desktop** page, with a picture of each shell and a line that says what it does. Under them is a popup of the apps that can
have the desktop.

Choosing a shell changes to it at once, then asks:

> **Keep Taskbar?**
> Dock comes back in 15 seconds.

Go Back is the default, and Escape presses it too. Open windows stay open either way. It asks only for a shell. Another app for the desktop
doesn't change how anything is reached.

## `<Shell>`

The main design has [the element](2026-12-27-rhodium-design.md#shell), and the three places it can go. What this adds:

- **A shell screen goes in the app place** unless the system asked for a desktop. An app opens one as it does a window, with `foundation.ui.open`.
- **Its menus** are in the bar in Dock. In Taskbar they're a row along the top of its own room.
- **It counts as a window** for quitting: an app whose shell screen closes, with nothing else open, ends.
- **It takes its turn among the windows.** In front, it covers them. Alt+Tab goes between it and them, Ctrl+M minimizes it, and Ctrl+W closes it, so it's
  never in the way.

**Postcard** is a sample that uses it: a drawing filling the screen, with a caption, and a menu to go to the next. Like Sampler, it isn't built in.

### The desktop

- **An app says it has a desktop** with `desktop="true"` in its `Info.xml`. Settings lists those, whoever made them. An app needs no scope for it,
  since it gets nothing a window doesn't have.
- **The system asks for it by the way it already asks an app to show a part of itself.** The app is started if it isn't open, then asked for its part
  called `desktop`. The `<Shell>` it opens in answer goes in the desktop place. If it opens none, that's a failure like any other.
- **Files shows the home folder,** as icons down the left side, and then in further columns. It uses the `<Grid>` its windows do, which gains
  `flow="down"` for filling a column before the next. An icon does what it does in a window: open, rename, delete, and the menus. A folder opens in a window. What changes in one shows in the other.
- **Names sit on a dark plate,** so they can be read over any wallpaper.
- **When there are more than fit,** the last place says how many more there are, and opens the folder in a window. A desktop doesn't scroll.
- **With no window in front, the desktop app is the active one,** so its menus are in the bar. In Taskbar they're in no window, so a desktop has them
  only in Dock. Everything in Files' desktop menus can also be done in a Files window.
- **The keyboard reaches it** with Alt+Tab, after the last window.

## When something goes wrong

The desktop app and the panel app are the shell's **parts**. The system keeps each running, as it does Dock now.

1. **A part that stops is started again,** and a notification says so: `Dock stopped, and was started again.` The rest carries on.
2. **One that stops three times in a minute is replaced.** An app chosen for the desktop gives way to Files. If it was Files or the panel, the
   whole shell goes back to Dock.
3. **If one of Dock's own parts keeps stopping,** it's left out. The system's bar and the wallpaper are always there, since no app draws them, and
   Settings and every app can still be opened from it.

Each step says what happened, once. One part of `Rhodium.Desktop` decides all of this, and is told what stopped and when, so it can be tested
with no screen. Being quit from Running Apps doesn't count as a failure.

**Files is one app.** If it stops while it has the desktop, its windows close with it, and only the desktop comes back. Other apps' windows stay.

### Running Apps

Ctrl+Alt+Del opens a small window that the system draws itself, over everything but the lock screen. **Running Apps…** in the system's menu
opens it too, since the computer Rhodium's virtual machine runs on often keeps those keys for itself.

- **The list** has every app that's open, with Desktop or Panel beside the ones that are parts.
- **Quit App** ends the chosen one without asking it. The line beside the button says what that means: `Changes that aren't saved are lost.`, or
  for a part, `Starts again by itself.` Files' also says that its windows close.
- **Restart Desktop** ends both parts and starts them again, and forgets how often they've stopped. Other apps' windows stay open.
- **Go Back to Dock** is there in any other shell, and doesn't ask to be kept.
- **Lock Screen,** and Close, which is the default.

An app's code can hold the desktop up for 5 seconds before the system stops it, as now. The window opens after that.

## The lock screen

A clock with the date under it, over the darkened wallpaper, and a line that says `Press Space to unlock`.

- **It's opened** by Lock Screen in the system's menu, by Ctrl+Alt+L, from Running Apps, and by the `lock` command. At the prompt with no desktop
  showing, `lock` says there's nothing to lock.
- **Only Space does anything.** The mouse doesn't, nor does Ctrl+Alt+Del, nor the way back to the prompt.
- **Nothing else is drawn.** Apps keep running, and what they say waits in the history.
- **vdb is refused** while it's up, pictures included, and told that the screen is locked. Pairing is too, since nobody could read the code.
- **It's a `<Shell>` document of the system's.** If it can't be read, the system draws a plain clock and the same line. Unlocking never depends on
  the document.

## Where the code goes

| Where | Gets |
| --- | --- |
| `Rhodium.Interface/Documents` | `<Shell>`, and `flow` on `<Grid>` |
| `Rhodium.Common/Bundles` | `desktop="true"` in `Info.xml` |
| `Rhodium.Desktop/Shells`, new | The two shells, the room each leaves, which app has which place, and what comes back after a failure |
| `Rhodium.Desktop/Windows` | Shell screens in their places, title bars, menus in windows, and Running Apps |
| `Rhodium.Desktop/Menus` | A bar at the top or the bottom, and a row of menus for a window |
| `Rhodium.Desktop/Lock`, new | The lock screen |
| `apps/Taskbar.rproj`, `samples/Postcard.rproj` | The apps, with their tests |

`foundation.desktop` gains the list of open windows, bringing one forward, and minimizing it, for Taskbar. Those need the `system` scope, as Dock's do.
There are no new dependencies.

`DesktopSession` and `WindowManager` both use the menu bar's height directly now. Taking that out comes first, with nothing looking any
different, so the rest has one place to ask.

## Phases

Each leaves the project working on x64 and ARM64, with its tests passing, and is checked by booting it.

### Phase 1: Shell screens

- The room that's left becomes one value, with nothing looking any different.
- `<Shell>` in the app place, in the spec, the reader, the drawing, airo, and vdb.
- Postcard.

**Done when** Postcard fills the screen in QEMU, windows open over it, and it can be left and closed from the keyboard.

**Built differently:**

- **A shell screen is one of the windows,** in place of always being behind them. Behind them, it couldn't cover the screen while anything was
  open. That also leaves nothing for `modal="true"` to do, or for a limit of one at a time, so there's neither.
- **It has no sidebar,** as well as no toolbar.
- **Its size is 0 until it's on a screen,** since only the screen knows. A region hears of it with `resized`, as it does in a window.
- **What's under it isn't drawn,** the wallpaper included.

### Phase 2: The desktop, and the way out

- The desktop place, `desktop="true"`, and Files' icons.
- The parts, what comes back when one stops, and Running Apps.
- Settings' Desktop page, with the popup for the desktop app.

**Done when** an app sent by vdb has the desktop, crashes three times, and Files comes back with every other window still open.

**Built differently:**

- **The supervisor starts nothing again.** `kept="true"` has gone from `Info.xml`, and one part of the desktop looks after both apps. With two of
  them deciding, each would have started what the other had given up on.
- **An app that's opened again with only the desktop** hears `nil` from `foundation.ui.onShow`, so Files can open a window from the dock.
- **A grid that flows down never scrolls.** It tells its app how many fit, and Files makes the last place.
- **Ctrl+Alt+Backspace opens Running Apps too.**

**Found out:**

- **Ctrl+Alt+Del arrives in QEMU on x64.** On ARM64, Cosmos' keyboard has no Delete, Home, End, Page Up, or Page Down, in any app.
- **Nothing says when a file changes,** so the desktop looks again when an app opens or closes, each minute, and on each visit.

### Phase 3: Taskbar

- The system's bar at the bottom, title bars, and menus in windows.
- The Taskbar app.
- Choosing a shell in Settings, and the question afterwards.

**Done when** every built-in app can be used in Taskbar by mouse and by keyboard, and nobody answering the question brings Dock back with
the same windows open.

**Built differently:**

- **A shelf is a row of buttons because of where it is.** The format gains nothing for it. `panel="true"` in `Info.xml` keeps Dock and Taskbar out of lists of apps.
- **Minimize is in File** in Taskbar, since there's no Window menu for it to be in.
- **F10 opens the window's first menu** in Taskbar. The system's is to the left of it.
- **Menus that don't fit a narrow window** go in one more at the end.
- **The system's menu has no line for Files or Settings** in Taskbar, since they're in its list of apps. Past 20, the rest are in a submenu.
- **A resizable window that's too tall is made shorter,** and gets its height back with Dock.

**Found out:**

- **A panel that loses its place has to end before it's told anything.** Told first, its code failed on its closed window until it counted as a crash.
- **After a click on the dock, the keyboard couldn't move along it.** That was already so in Dock.

### Phase 4: The lock screen, and the finish

- The lock screen, its shortcut, and `lock`.
- Contrast on every accent in both shells, icon names over every wallpaper, and an hour of switching shells and crashing parts.
- The architecture, the README, AGENTS.md, and the guides to vdb and testing.

**Done when** 0.4 is: someone can change shells and change back, lose any part of the desktop and carry on, and lock the screen.

**Built differently:**

- **A Space that's held doesn't type.** Any that comes within 0.7 seconds of the last is still from the same press, so unlocking can't press a button.
- **What was up when it locked is there afterwards,** an alert or a drawer included. Only menus close, and whatever was being dragged is let go.
- **A computer can still connect,** and is told why each thing it asks for is refused. Its `log` goes on, if that had begun.
- **Ctrl+Alt+L is the system's,** so a document that uses it as a shortcut is refused.

**Found out:**

- **A minimized window's button was too faint** in dark, with glass over a bright picture. Its outline is the text's colour now.
- **A Taskbar made to fail every time** was started twice more in QEMU, then Dock came back with the same windows open.

## How it's checked

- **The shells and what comes back** with tests that need no screen: every part stopping, in both shells, in every order.
- **Apps in both shells.** The built-in apps' own tests run in Dock and again in Taskbar, unchanged. One that passes in only one is a mistake in the system.
- **The odd cases:** a chosen desktop app that's deleted, that opens nothing, or that opens two; changing shells with an alert, a drawer, or a menu
  open; locking while dragging; two hundred files in the home folder; and a window too tall for Taskbar.
- **QEMU, by eye,** on both processors, in light and dark, against the mockup.

## Risks

- **Phase 3 is the largest.** Menus have only ever been in one place, and a window's frame has only ever had one shape. If it runs long, the taskbar's
  scrolling row can move to phase 4.
- **Windows are taller in Taskbar.** One laid out for the whole height of a small screen may not fit. Settings and Files are the ones to watch.
- **Files does two jobs in one process,** so the desktop crashing takes its windows too. Splitting it in two would cure that, and cost a second copy of everything
  it does. It's worth it only if Files turns out to crash.
- **More is drawn.** Icons over the wallpaper, and two bars' worth of controls, haven't been measured.
- **Ctrl+Alt+Del may never arrive,** since the host computer can keep it. Ctrl+Alt+Backspace and the system's menu are the other ways in.
