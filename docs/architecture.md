# Rhodium's architecture

How the system works today: it boots to a command shell that runs Lua, and `desktop` opens a desktop with windows and menus. Where this page and the
code differ, the code is right and this page needs fixing. What's planned is in [the roadmap](ROADMAP.md) and
[the designs](design/README.md).

## The pieces

```mermaid
flowchart TD
    Kernel["Rhodium.Kernel<br/>boot, disk, keyboard, network, screen, mouse"]
    Desktop["Rhodium.Desktop<br/>look, layout, drawing, windows, menus"]
    Common["Rhodium.Common<br/>shell, Lua, apps, processes"]
    Interface["Rhodium.Interface<br/>documents, XML, string tables"]
    Files["rootfs/system<br/>Lua commands, modules, init.lua, fonts, words, lock screen"]
    Apps["apps<br/>built-in apps"]
    Cosmos["Cosmos<br/>drivers, memory, files, network stack"]
    Airo["Rhodium.Airo and its Kit<br/>builds and tests apps, on an ordinary computer"]
    Roundhouse["Rhodium.Roundhouse and its Kit<br/>shows and edits interfaces, on an ordinary computer"]
    Kernel --> Desktop --> Common --> Interface
    Airo --> Desktop
    Roundhouse -- "its Kit" --> Airo
    Kernel --> Cosmos
    Files -- "built into" --> Kernel
    Apps -- "built into" --> Kernel
```

Cosmos runs the hardware. Rhodium decides what runs at boot, which failures matter, and what a person sees.

vdb, in `tools/vdb`, is a Swift command for an ordinary computer. It shares no code with the rest, and meets Rhodium only over the
[network](#vdb).

**What doesn't need hardware stays out of the kernel.** `Rhodium.Common` and `Rhodium.Desktop` never refer to Cosmos' kernel, so
they're tested on an ordinary computer, and Roundhouse runs the same code. They reach the machine through a few
interfaces the kernel fills in:

| Interface | What it gives | In the kernel |
| --- | --- | --- |
| `IShellConsole` | The screen, the keyboard, and the key that interrupts | `SystemConsole` |
| `IShellHost` | Halting, restarting, and turning off | `RhodiumKernel` |
| `ISystemInfo` | The version, memory, uptime, clock, disk space, network, and processes | `KernelSystemInfo` |
| `INetworkTools` | Looking up names and pinging | `NetworkTools` |
| `ITypeface` | How wide text is, and its letters as a mask | `CosmosTypeface`, and `FixedWidthTypeface` for text in columns |

The kernel also gives `AppWindows` a way to read a PNG, `PngLoader`.

The kernel is compiled ahead of time, and not all of .NET links. `System.Xml` doesn't, for one, so `FlatXml` reads the part
of XML the formats use. The projects under it build with .NET's ahead-of-time analyzers, which catch most
problems, but only a kernel build catches them all.

## Boot

Limine loads the kernel, Cosmos starts the hardware, and `RhodiumKernel.BeforeRun` runs these steps in order:

| Step | Kind | What it does |
| --- | --- | --- |
| timer | Critical | Checks that Cosmos found one. Every wait depends on it |
| disk | Critical | Formats a disk in memory, mounts it at `/mnt`, and makes `/mnt/user` |
| system files | Optional | Writes the system's files and built-in apps to `/mnt/system`. Without it, the built-in commands still work |
| shell | Critical | Puts the shell together |
| clock | Optional | Checks that the hardware clock is set |
| network | Optional | Asks for an address over DHCP. Without a server, it gives up after 5 seconds |
| developer.local | Optional | In [a development build](vdb/README.md#a-development-build), trusts the computers it lists, turns vdb on, and opens the desktop after the boot |
| init.lua | Optional | Runs `/mnt/system/init.lua`, for up to 10 seconds, after the system says it started |

A step gives the reason it failed, or nothing. `BootSequence` decides what that means: a critical failure stops the machine
through `KernelPanic`, which says which step and why, and an optional one is reported as `Starting without …` and the boot
goes on. An exception counts as a failure.

After that, Cosmos calls `RhodiumKernel.Run` again and again. Each call reads a line and runs it.

## Failure

Nothing runs underneath to catch an exception, so each boundary catches everything at its edge:

- **A boot step:** `BootSequence`, as above.
- **A command:** `SystemShell.Execute` reports it and returns to the prompt.
- **Lua:** `LuaRunner` reports an error with where it happened. Code that was stopped, by Ctrl+C, Esc, or a time limit, gets
  only the reason.
- **An app:** its process ends, and everything it set up is undone.
- **The desktop:** `DesktopCommand` goes back to the console first, then says what went wrong.
- **The network:** a failure is a result with a reason, never an exception.

An exception in an interrupt or a timer's callback is outside all of these, and stops the machine. Rhodium has none of its
own yet.

## Output

What the system says about itself, such as the boot, a failure, or a panic, goes through `KernelLog` to the serial port and
then the screen, so a boot can be checked with no screen. Its serial lines start with `[Rhodium]`. What a command prints
goes to the screen alone.

While the desktop has the screen, `KernelLog` keeps what it would print there, and it comes up at the prompt afterwards.

A command can print in colours, each named by role. The console and anything that captures output leave them out, so there's
nothing to strip. The colours are for a window.

The console doesn't scroll back, so `help` waits when its list fills the screen.

## Storage

- **The disk is memory:** 32 MiB, formatted as FAT16 at every boot. Nothing on it survives a restart, a setting included.
  `MemoryBlocks` checks every request, and `RamDisk` hands it to Cosmos.
- **`/mnt/system` is the system's.** `SystemFiles.targets` builds `rootfs/system/` into the kernel, with each built-in app from
  `apps/<Name>.rproj/App/`, up to about 16 MB, and every boot writes them out. `foundation.files` and the file commands won't change it.
- **`/mnt/user` is the person's.** The shell starts there, and apps they add go in its `apps/`.
- `SystemPaths` holds the layout, and everything else asks it.

Cosmos' file names ignore case, so Rhodium's code does too.

## The shell

`SystemShell` puts it together. A line is split into a command and its arguments, and the name is looked for in this order:

1. **Built-in commands,** in C#, for what has to control the shell or the machine. Nothing can replace one.
2. **Registered commands,** which an app, `init.lua`, or the Lua prompt added while running. They go when their owner does.
3. **Script commands,** a file each in `/mnt/system/commands`.

After each command, the supervisor ends apps that crashed. It starts nothing again: the desktop does that for [its own parts](#the-desktop).

### Shells in windows

An app can open a shell of its own, a `ShellSession`. It has the same commands but no console, so it can't open the Lua prompt.
`ShellSessions` holds what's running in all of them, and Terminal is one app that uses it.

**Each command has a thread, and only one thread runs at a time.** Between frames, the desktop hands each command a turn of up to
8 ms and waits until it's back. A command gives its turn up when Lua checks whether to stop, so nothing else in the system has to be
safe with two threads. Four things follow from how Cosmos behaves:

- **Files can't be written by two threads at once.** Their contents come out wrong, which is why commands take turns.
- **A finished thread's memory is never given back,** so threads are kept and used again. Eight commands at once is the most.
- **Slow work that shares nothing happens apart,** at the same time as the desktop. Decoding a wallpaper does, through `BackgroundWork`.
- **Waiting on the network happens apart** too, beside the desktop, one command at a time. It can't be interrupted, so stopping one
  leaves it to finish out of sight.

A command written in C# doesn't give up its turn part way. Those are all quick.

Commands stop where they are while the console has the screen, and carry on at the next `desktop`.

## Lua and apps

- **`foundation`** is the table Lua reaches the system through. Code declares what it needs, `system`, `network`, `shell`, or
  `files`, in a script's `-- Needs:` line or an app's `Info.xml`, and a function outside that says which is missing. What a
  person types at the prompt has all of them.
- **The scopes aren't a sandbox.** They cover `foundation`, and Lua's own `io` library still opens any file.
- **An owner** (`LuaOwner`) is Lua that lasts, such as an app. Everything it sets up comes with an undo, and ending the
  owner runs them, newest first.
- **An app** is a folder ending in `.app`, with `Contents/Info.xml` and `Contents/Lua/main.lua`. `AppManager` opens it as an
  owner, inside a process the `Supervisor` keeps. Three failures within a minute count as a crash.
- **One piece of Lua runs at a time.** While an app's code runs, nothing else does, and it has a time limit. A command in a window
  [takes turns](#shells-in-windows) with the desktop.

## The desktop

`desktop` shows it and `appearance` changes how it looks. The shell doesn't know it's there: `RhodiumKernel` puts the two
together, handing the shell those commands, and `AppManager` a way to add `foundation.ui` and
`foundation.desktop` to each app.

| Part | Decides |
| --- | --- |
| `InterfaceReader`, in `Rhodium.Interface` | What a `.uix` document says, or what's wrong with it. [The spec](interface/README.md) has the format |
| `InterfaceLayout` | Where each element goes |
| `InterfaceView` | Which control the mouse and the keyboard are on, and what's reported to the app |
| `Control`, one for each in a view | What a control holds, and what a key or the mouse does to it |
| `ScrollBar`, `TextFlow` | How far something is scrolled, a page included, and where text wraps |
| `EditedText`, `TextHistory` | What's typed, where the caret is, what's selected, and what can be undone |
| `ColoredText` | Which parts of an area's output are in which role |
| `Clipboard` | What was copied last. There's one, and it lasts until a restart |
| `KeyboardOwner` | Who gets a key |
| `MenuBar` | Which menus are open, which line is lit, and which was chosen |
| `ChoiceMenu` | What a popup has open: where it goes, which line is lit, and which was chosen |
| `StandardMenus` | What's in the system's menu, and in a window's menus, wherever they are |
| `WindowMenus` | Which of a window's own menus fit in its row, and which wait in the last |
| `NotificationCenter` | Which notification shows, for how long, and which are kept |
| `OpenDrawer` | Which drawer is open, or which status item's controls, how far it has slid, and when it has arrived |
| `HistoryDrawer` | What the notification history shows, and how far it's scrolled |
| `WindowManager` | Which windows and shell screens are open or minimized, their order, where they are, which wait on an alert, the desktop behind them, the panel, the drawer, and status items |
| `ShellParts` | Which shell there is, which app has the desktop and which the panel, and what's done when one stops |
| `ShellQuestion` | How long there is to keep a shell that was just chosen |
| `DesktopShell` | Nothing. It opens what `ShellParts` says, notices when it stops, and says so |
| `RunningApps` | What the window for ending apps shows |
| `ScreenLock` | Whether the screen is locked. The `lock` command and vdb ask it too |
| `LockScreen` | What the lock screen shows, and which key opens it |
| `DesktopRoom` | Where the system's bar is, and what it leaves of the screen, for whatever has to keep clear of it |
| `WindowMouse` | What the mouse does to a window: raise, press, close, minimize, move, or resize |
| `Dialogs` | What an alert or an About window says, and how big it is |
| `DesktopSession` | Whether the mouse is for the menus or the windows. It puts the others together |
| `DesktopLook` | Every colour, corner, and size, from the `Appearance` someone chose |
| `LookSettings` | Every setting of the look, and what each can be. `appearance` and Settings both ask it |
| `Wallpapers` | Which pictures can go behind the windows, and how one covers the screen |
| `Backdrop` | Which picture is behind the windows now, and which is being read to take its place |
| `AppWindows` | Which windows are whose, when an app is finished, and when one that was asked for opens |
| `DesktopText` | The desktop's own words, from table 101 in `/mnt/system/strings` |

**A key goes to one of these, the first that wants it:** the lock screen, while it's up; the keys that lock; Ctrl+Shift+Q, which goes back to the prompt from anywhere else; Running Apps' keys, then
Running Apps itself while it's open; the menu that's open; what a
popup has open; the desktop's own keys; the panel, while the keyboard is on it; what's open at the side, unless an alert is in front; a menu's shortcut; then the window in front. In the window, the
control with the keyboard comes first, then the buttons.

| Key | Does |
| --- | --- |
| F10 | Opens the first menu, which in Taskbar is the window's own. Left from the system's menu goes to the bell and the status items |
| Ctrl+Alt+Delete, or Ctrl+Alt+Backspace | Opens Running Apps. ARM64 only has the second, since Cosmos' keyboard for it leaves out Delete |
| Ctrl+Alt+L | Locks the screen, and Space unlocks it |
| Alt+Tab, Alt+Shift+Tab | Goes to the next window, or back. The desktop comes after the last |
| Ctrl+Alt+arrow | Moves the window in front. With Shift, resizes it |
| Ctrl+Alt+Tab | Goes to the dock or the taskbar, or back |
| Ctrl+M | Minimizes the window in front |
| Ctrl+W, Ctrl+Q | Closes the window, or quits its app. A drawer that's open closes first |
| Escape | Closes what's open at the side |

- **A frame** takes what the mouse and keyboard did, updates, then draws if anything looks different. Drawing changes nothing.
  With nothing new, the processor sleeps until the next interrupt.
- **Large arrays come from `LargeArray`,** and pictures use theirs again. Cosmos needs each in one piece, and `new` gives back `null` when
  there isn't one that long, which would stop the machine.
- **Only the tiles that changed are drawn.** `TiledPainter` writes down everything the session draws, and sums up what touches each tile of 64 by
  64 pixels. A tile whose sum is what it was in the last frame is left alone. So nothing says what it changed, and nothing can forget to.
  Copying a whole frame to the screen takes about 2 ms, so all of it is still copied. The log says how many tiles were drawn as the desktop closes.
- **What's drawn has to be all in the steps.** A `Picture` or a `TextMask` counts by its `Id`, so what's in one can't change while it's shown.
  A new kind of drawing, or a new part of `Paint`, goes into the sum in `DrawingStep`.
- **Drawing is into memory,** a pixel at a time, then copied to the screen. The pointer goes on last, over a saved patch, so
  moving it draws nothing else.
- **What happens in a window is an event,** a `ViewEvent` of plain values. The view keeps them until the session has finished with
  the input, then the window's owner hears each one. What code changes isn't an event.
- **A picture is read when a window first needs it,** never while drawing. Its size is checked before it's decoded, and one that
  can't be read is reported on the serial port and left out.
- **The wheel** scrolls whatever is under the pointer, in any window, and leaves the order of the windows alone.
- **Glass** is what's behind it, blurred, with a tint strong enough that what's on it reads over any wallpaper. `KeptGlass` keeps each
  blur until what's drawn under any of the pane changes, and then the whole pane is drawn again. A drawer's is worked out once, for where it
  comes to rest.
- **A change to the look** made in a window shows with the next frame. A new wallpaper takes about half a second to read, so
  `Backdrop` reads it beside the desktop, and the one before stays until it's ready. It keeps the picture at the size of the screen, and lays
  the theme's veil over it, so another theme reads nothing. Only the first one is waited for, as the desktop opens.
- **Shadows** are worked out from the window's edges rather than kept as pictures. `ShadowEdge` keeps how each blur fades, and what a window
  covers of its own shadow is skipped. Text is kept once it's drawn.
- **The console is on the same screen,** so nothing may write to it while the desktop shows. What apps say then is held, up to
  200 lines, and printed at the prompt afterwards.
- **Windows outlast a visit.** Ctrl+Shift+Q, or Return to Command Shell in the system's menu, goes back to the prompt with apps still
  open.
- **Closing a window** asks its app first, when someone does it. Quitting doesn't ask.
- **What a popup opens** belongs to the session, not the window, since it can reach past the window's edge. It closes with its window, when
  its items or its place change, and when anything else is clicked.
- **Settings is an ordinary app** with the `system` scope, `SystemPaths.SettingsApp`. The system's menu opens it, and vdb's opens it at its
  Developer page. An app hears which part was asked for through `foundation.ui.onShow`.
- **Settings shows small copies of the wallpapers,** from `wallpaper/small`. Reading the four whole ones took two seconds and 90 MB.
- **A page scrolls in the view, not in the layout.** Everything on a `<Scroll>` has one place, as if the page were at its top, and the view
  moves it when it draws or looks for what's under the mouse. Whatever gets the keyboard is brought into view first, for a person and for an
  agent alike.
- **Notes keeps each note as a text file** in `/mnt/user/notes`, written at every change, and renamed as its first line changes. Text that
  can't be written stays in the window.
- **The shell has two parts,** each an ordinary app: the desktop, which is Files' until another is chosen, and the panel, which is Dock's
  or Taskbar's. `SystemPaths` says which those are.
- **There are two shells,** and `WindowManager.Shell` says which there is. `DesktopSession` notices when it changes, and gives the bar, the windows, and the drawer
  their new `DesktopRoom`. Nothing else asks: a window keeps its content and changes its frame, and goes back to where it was if nobody has moved it since.
- **In Taskbar the system still draws the bar,** with its menu, the bell, and the clock. The panel is given what's left in the middle, so all of that is
  there when Taskbar isn't. The system's menu lists every app.
- **A shell that was just chosen has to be kept.** The question is over everything, and no answer in 15 seconds is Go Back.
- **A part that stops is started again,** and a notification says so. After three times in a minute, an app that was chosen for the desktop gives
  way to Files. If it was Files or Taskbar, Dock comes back, and one of Dock's own is left out. The system's bar and the wallpaper are drawn by the system, so they're always there. A part that crashes
  has no alert, and one that someone quits comes back with nothing said or counted.
- **Running Apps is the system's own window,** over everything, with its document in the code so that it opens whatever is wrong with the disk. It
  ends an app without asking it. Restart Desktop ends both parts and forgets how often they stopped. Go Back to Dock is there in Taskbar.
- **The lock screen is a cover, not security.** While it's up, only Space does anything, nothing under it is drawn, and vdb is refused, pairing included.
  Apps and vdb's `log` go on as they were, and what apps say goes straight to the history. A Space that's held doesn't go on to type in a window.
- **Its document is `/mnt/system/lock.uix`,** a `<Shell>` with the time, the date, and the hint. When that can't be read there's a plain one in the code,
  and unlocking depends on neither.
- **An app has the desktop when it's asked for it.** The system asks for its part called `desktop`, as Settings is asked for a page, and the first
  `<Shell>` it opens in answer goes behind the windows.
- **Files' desktop looks at the home folder again** when an app opens or closes, each minute, and on each visit, since nothing says when a file
  changes.
- **A window that's minimized** is still open: its app hears nothing of it, and what changes in it shows once it's back. Dock and the
  Window menu both bring it back, so it can be reached if Dock can't run.
- **A drawer, or what's under a status item,** is one thing at a time, over the windows and under alerts and the menu bar. A click
  outside closes it once the click is over, so the button that opened it can close it. The notification history is one, drawn by
  the system, from before the format had `<Scroll>`.
- **A notification** goes through `NotificationCenter`, whoever sent it. The kernel makes one for as long as it runs, so the history
  outlasts a visit to the prompt.
- **One window too many** is refused and said once. It isn't held against the app when someone asked for it, since crashing the
  app would take the other hundred along. An app that opens them by itself still crashes.
- **An app opens another** by asking. It happens between frames, so neither one's code runs inside the other's, and an alert says
  when it can't.
- **An alert** holds up its own app's windows and no others. The system's hold up nothing.
- **An app that crashes** is closed between frames, and an alert says so. Its errors are at the prompt.
- **An app that quits** goes between frames too, once none of its code is running.
- Leaving writes how long frames took to the serial port.

On ARM64, Cosmos doesn't recognize Home, End, Page Up, Page Down,
or Delete, so they do nothing.

## airo

[airo](airo/README.md) runs an app's tests on the same shell, app manager, and desktop session the kernel uses.
`SimulatedSystem` puts them together in the kernel's place, and hands the session clicks and keys instead of a mouse and
keyboard, through the same [`Automation/`](#vdb) vdb uses. Nothing is drawn.

- **Each case has a disk of its own:** a temporary folder with a copy of `rootfs/system/`, deleted afterwards. A `FileRoot`
  makes it `/` to Lua, and takes away Lua's own ways to the computer's files. The kernel has no `FileRoot`.
- **Commands in windows** take their turns as they do in the kernel, on .NET's threads.
- **`Rhodium.Airo.Kit`** does the work, and **`Rhodium.Airo`** is the command line over it, so Roundhouse can use the Kit
  as well.

When `RhodiumKernel.OpenShell` changes what it puts together, `SimulatedSystem` has to follow.

## Roundhouse

Roundhouse opens an app's project, or an interface by itself. An interface is shown as Rhodium draws it, beside its outline and its text. It runs on macOS, Linux, and
Windows, and nothing in Rhodium refers to it.

**One thing is open at a time.** `Workbench` decides which window there is: the main one, or the welcome window when nothing is open. `OpenProject` has the project's files
and every document that's been opened in it, each with its own undo, until the project is closed. `Memory` keeps what was open lately, and what the last new project was
made with, in `Rhodium/Roundhouse/memory.json` in the computer's folder for such things.

**The kind of file decides the panes.** An `OpenDocument` is an interface, Lua, an `Info.xml`, or plain text, and says its own mistake, outline, and colours. Lua's mistakes
are found by the same Lua that Rhodium runs, and an `Info.xml`'s by the reader that opens apps. A mistake in any file that's been opened is said, whichever is showing.

**What's new is made whole.** `ProjectDraft` and `InterfaceDraft` say what's wrong with what's been asked for, and write it. A project is made beside its place and moved
there, so a failure leaves nothing behind.

**The text is the only copy.** `OpenFile` has it, with its undo and whether it's on the disk. `InterfaceReading` is what Rhodium's reader makes of it, and the canvas, the
outline, and the text's colours all come from that. An element goes by its place in the text, which `InterfaceDocument.SourceOf` gives for whatever is on the screen, so
choosing one anywhere chooses it everywhere. While the text has a mistake, the last good reading stays on show, turned off.

**The canvas is Rhodium's own drawing.** `InterfacePreview`, in `Rhodium.Desktop`, opens the interface on a desktop of its own, through the same `DesktopSession` the kernel
runs, with blank items where an app's code would put some. The kit compiles the kernel's `CosmosTypeface`, `FixedWidthTypeface`, and `PngLoader`, over Cosmos' own package,
so the letters and pictures are the kernel's too. The two have to be on the same version of Cosmos, which a test checks.

**An edit is new text.** `InterfaceEdit` works out what the text becomes when something is added, changed, placed, moved, or deleted, through `FlatXmlEditor`, which leaves
everything around it as it was written. Rhodium's reader has to accept the result, or the edit isn't made and the status line says why. An edit is one step of undo.
`ElementFields` says what an element has to change, and `PaletteItem` what can be added. The inspector and the palette show those and ask for edits, and decide nothing.

**Tests run in both shells at once.** `TestRun` copies the project, and has airo's kit run the copy's tests on a thread for each shell, so the files can be worked on
meanwhile. `TestSummary` makes one account of the two, and `FilePlace` finds the file and line in what airo said. `ProjectStamp` tells when any file has changed since,
whoever changed it, and the results then say they're from before.

**Running goes through vdb.** `AppRunner` builds the app, reaches Rhodium, pairs if that's needed, sends the app, and opens it. `RhodiumLink` is the connection, on the
handshake and the cryptography in `Rhodium.Common`, and stays open to hear what the app prints. `RhodiumKeys` has the files `vdb` keeps, so a computer that's paired in one is
paired in both. `RunOutput` picks out the app's own lines, and finds the file and line an error is about.

**Its words are in tables.** `Words` reads the `.cst` files in the kit's `Strings/`. A key that's missing shows as its number and name, and is logged. The reader's own
messages, about a mistake in the text, stay in code.

**The disk is watched, not trusted.** The window saves when typing pauses, and looks at the file twice a second. A change from outside is taken as one step of undo, and
a save never writes over one that hasn't been seen. The kit keeps no clock and starts nothing by itself, so its tests don't wait for anything.

**Its packages have .NET inside.** `tools/roundhouse/package.sh` builds one for each system, and Velopack makes it a Mac app, a Windows installer, or an AppImage.
`VelopackApp` runs before anything else, since the Windows installer starts Roundhouse to finish setting up. Nothing looks for updates.

The windows, with everything particular to Avalonia, are in `Rhodium.Roundhouse`. Its colours come from `DesktopLook`, apart from the livery around the window and the
colours of the text. The computer's own window buttons and menus are used where it has them.

## Network

Rhodium uses the first adapter Cosmos finds. `net` reads its state each time rather than remembering what DHCP said.

`resolve` and `ping` check a name before sending anything, and wait up to 10 seconds at most. Two limits are Cosmos':

- Replies are checked for every 10 ms, so a quick one reads as 0 or 10 ms.
- Looking for a machine on the local network that isn't there can take a few seconds more, and can't be interrupted.

## vdb

[vdb](vdb/README.md) sends apps to a running Rhodium, and lets an agent use them, over [a protocol](vdb/protocol.md) of its own.

| Part | Decides |
| --- | --- |
| `VdbListener`, in the kernel | How much of a frame goes to the network, and who has the two connections |
| `VdbSession` | What each message means, and when a connection is over |
| `VdbHandshake`, `VdbChannel` | The keys, the code to compare, and whether a message opens |
| `VdbAccess` | Whether vdb is on, which computers are trusted and connected, and which connection is pairing or sending an app |
| `VdbInstall` | Whether an app arrived whole, and putting it in place |
| `VdbApps`, in the desktop | Closing, opening, and what apps print, as an `IVdbHost` |
| `VdbWindows`, in the desktop | Which windows a computer can reach, and what each command does with one |
| `VdbQuestion`, in the desktop | The alert that asks whether to trust a computer |

- **It listens only while the desktop shows and vdb is on.** `vdb on` and the `vdb` command work at the prompt too.
- **Two can be connected,** such as someone's tools and their agent's. One app is sent at a time, and one computer pairs at a time.
- **A line has the app it's from** when that app's own code is running. `Supervisor.Current` says which that is.
- **It's read between frames, for 8 ms at most** between them, on the desktop's own thread. While an app is arriving, it waits up to 4 ms for the next
  piece, since Cosmos' network thread needs a turn to bring it.
- **Nothing it does waits for the other side.** The computer asks for each part of a long answer, and a send that finds no room gives up
  after a second.
- **`Automation/`, in the desktop, uses windows by name,** for vdb and airo alike. `WindowUser` finds a control and checks that a person
  could use it, and `DesktopHands` gives the session the clicks and keys. `WindowReport` puts a window into words, and `DesktopCamera`
  draws one again off the screen.
- **Everything but the socket is plain C#.** `VdbSession` is given bytes and the time, and gives bytes back, so a test can play a whole
  conversation, and does.
- **Trust lasts until a restart,** as does Rhodium's own key, since the disk does too.
- **`Cryptography/`** has what .NET's own classes can't do on Cosmos: X25519, SHA-256, HMAC, HKDF, and ChaCha20-Poly1305.

## Versions

The version is `GitInfo.txt`'s, with the last number counting the commits since it changed. `SystemVersion` carries it with
the commit, and whether the build had changes that weren't committed. The boot, a panic, and `info` all show the same text.

## Checking a change

`Rhodium.Common`, `Rhodium.Interface`, `Rhodium.Desktop`, airo, and Roundhouse have tests, which also run the commands in
`rootfs/system/`. A built-in app has its own, which airo runs. The kernel has none: it's checked by booting it in QEMU, on x64 and ARM64. [AGENTS.md](../AGENTS.md#build-and-test) has the commands.
