# The 0.2 desktop

**Status:** built, and documented in [the architecture](../architecture.md) and [the format's spec](../interface/README.md). The controls, Files, and
Terminal were one phase, and are three, so there are seven. **For:** 0.2, Carina. **Date:** 2026-12-29.

How [the design](2026-12-27-rhodium-design.md)'s desktop gets built: in what order, in which projects, and how each step is
known to work. What it looks like, what the format holds, and which part decides what are settled there, and aren't repeated
here.

## Why this needs a plan

0.2 is the largest release. Nearly every part of it leans on another: a control needs the drawing, the drawing needs the
look, and none of it can be judged until a window is on a screen. Building one layer at a time would leave nothing to look
at until the end.

So each phase ends with something that runs in QEMU, and the first is the smallest window worth having.

## Goals

- Files, Dock, Terminal, and Calculator, running on a desktop with a menu bar, in light and dark.
- The parts of the format the design gives 0.2, each with its spec.
- Built-in apps tested by airo, from the first one on.
- A way back to the command shell, always.

## Non-goals

- **Roundhouse and vdb.** They're 0.3.
- **Settings.** The look is changed with an `appearance` command. Nothing on the disk outlasts a restart yet, so there's
  nothing to save it to.
- **Notes, TextEdit, and System Monitor.** They're 0.6.
- **Copying and previewing files,** which come later, and **tooltips.** What's only an icon is named in its menu instead.
- **Starting in the desktop.** The system still boots to the prompt, and `desktop` opens it, until the desktop has earned it.

## What was considered

| Question | Chosen | Not chosen |
| --- | --- | --- |
| Order | One window through every layer, then wider | The whole reader, then all the drawing, then the session: nothing to see until late. Moving VentureOS's desktop over whole and restyling it: the parts that did too much would come too |
| First app | Calculator, which needs only text, buttons, and stacks, and is the look's benchmark | Files, which needs lists, fields, a sidebar, scroll bars, and menus |
| Where the code goes | A project of its own, `Rhodium.Desktop` | In `Rhodium.Common`, where nothing would stop the shell from reaching into the desktop |
| When airo arrives | Before Files and Terminal, so they're tested as they're written | Last, with four apps to test after the fact |

## Where the code goes

| Project | Gets | May refer to |
| --- | --- | --- |
| `Rhodium.Interface` | The reader: a document's text to its elements, or what's wrong and where | .NET and CSTNet, as now |
| `Rhodium.Desktop`, new | Layout, drawing, the look, windows, menus, the session, and the Lua tables for them | `Rhodium.Common` and `Rhodium.Interface` |
| `Rhodium.Kernel` | Canvas, mouse, keyboard, picture decoding, and the frame loop | All three |
| `Rhodium.Airo.Kit` and `Rhodium.Airo`, new | Building and testing an app, on an ordinary computer | All but the kernel |

- **The shell doesn't know there's a desktop.** `Rhodium.Common` never refers to `Rhodium.Desktop`. The app manager takes a
  way to add to an app's `foundation` table, and the desktop hands it one. VentureOS's app manager held the desktop's windows
  itself.
- **Apps get two tables.** `foundation.ui` opens windows and is every app's. `foundation.desktop` opens and lists apps, for
  Dock, and needs the `system` scope.
- **An app has one copy.** It lives in `apps/<Name>.rproj/`, with its tests beside it, and the kernel's build puts its `App/`
  folder in `/mnt/system/apps/`. VentureOS kept a second copy in `rootfs/`, and the two could differ.

## Phases

Each leaves the project building for x64 and ARM64 with its tests passing, and is checked by booting it.

### Phase 1: One window

`Rhodium.Desktop`, and Calculator from end to end.

- The reader, for `<Interface>`, `<Window>`, `<Text>`, `<FormattedText>`, `<Button>`, `<VStack>`, `<HStack>`, and `<Style>`.
- The palette, the accent rule for any colour, sizes, buttons, the readout, pinstripes, and shadows.
- The painter, fonts, the pointer, and a frame loop, opened by `desktop` and left with Ctrl+Shift+Q.
- `foundation.ui`, as far as Calculator uses it, and the spec for the elements above.

**Done when** Calculator does sums by mouse and by keyboard in QEMU, a broken document is refused at the prompt with a line
number, and leaving returns to a working prompt.

**Measured here:** how long a frame takes at 1024 by 768, with and without shadows and pinstripes, and when only the pointer
moved. VentureOS drew the whole screen for every movement of the mouse. Here, the pointer is to be drawn over a saved patch,
so moving it costs next to nothing.

**Found out,** in QEMU on an Apple silicon Mac, which emulates both processors:

| With one window open | x64 | ARM64 |
| --- | --- | --- |
| Drawing everything | 7.7 ms | 3.7 ms |
| The same, without its shadow | 3.1 ms | 2.4 ms |
| Copying it to the screen | 0.9 ms | 0.4 ms |

- Pinstripes cost nothing that could be measured.
- Moving the pointer is the copy and little else, since the patch takes under 0.1 ms. Cosmos always copies the whole screen.
- The first frame to show new text takes up to about 30 ms, while its letters are drawn. They're kept after that.
- The mouse works on ARM64, with QEMU's `virtio-mouse-device`.

The shadow is over half of an x64 frame, and there's one for each window. If phase 2's many windows are slow, it's the first
thing to look at.

Built differently from the plan:

- **`keys`** is a new attribute on `<Button>`. Without it, Calculator could only be used from the keyboard by tabbing.
- **The `appearance` command** came early, with the theme, the accent, and pinstripes. Dark and the accents couldn't be
  looked at otherwise. Corners and transparency are still for phase 7.
- **The backdrop** is a plain neutral until there's wallpaper.
- **An app ends when its last window closes,** and the desktop goes back to the prompt when no window is left, since nothing
  on it could open another.

### Phase 2: The session

Many windows, and the parts that each decide one thing.

- **Windows:** order, moving, resizing, and closing, with the front one obvious. Minimizing comes in phase 7 with Dock,
  since nothing else can bring a window back.
- **Keyboard:** one part decides who gets a key. It's written and tested before menus or fields exist to argue over one.
- **Menus:** the menu bar, submenus, shortcuts, check marks, and the standard menus.
- **Apps:** which is in front, quitting, and one that crashes, which closes without taking the desktop with it.
- About, alerts, and words from the `.cst` tables, `<String>` included.

Until Files and Dock are here, apps are opened from the prompt, before `desktop`.

**Done when** Calculator and a sample app can be used side by side from the keyboard alone, one press of Escape does one
thing, and an app made to crash leaves the other running.

**Found out,** in QEMU as before, drawing everything:

| Windows open | x64 | ARM64 |
| --- | --- | --- |
| 2 or 3 | 14 ms | 13 ms |
| 16, overlapping | 65 ms | 32 ms |

These include the first frames to show new text, so they're a little high. A few windows are fine. Sixteen drag slowly on x64,
and windows that others hide completely are still drawn, which is the first thing to try.

Built differently from the plan:

- **Controls keep to an edge** with `right` and `bottom`, so a resized window has something to do with its room. Hudini writes
  this as offsets.
- **F10 opens the menu bar,** in place of Hudini's `hotkey` letters. A letter goes to the item that starts with it.
- **Ctrl+Alt+arrow** moves a window, and with Shift resizes it, so neither needs a mouse.
- **An alert's `cancel` has to be given** when there's a choice, rather than guessed.
- **The desktop stays** when its last window closes, since the menu bar has a way back.
- **`samples/`** holds Sampler, the sample app. It's built into the kernel only with `RHODIUM_SAMPLES=1`.
- **Alerts have no icon** until pictures are in.

### Phase 3: airo

`airo build` and `airo test`, from VentureOS's, run against `Rhodium.Desktop` with no screen.

- Calculator's tests come first, through its window as a person would use it.
- It adds one dependency, `System.CommandLine`, which is Microsoft's.

**Done when** `airo test` passes for Calculator, and fails when its arithmetic is broken on purpose.

**Found out:** Calculator's 31 cases take about a second, each on a system of its own.

Built differently from the plan, or from VentureOS's:

- **A project has no file of its own.** VentureOS's `Project.xml` held only a name, and the folder has one already. The
  bundle is named after it, as the kernel's build does. Roundhouse can bring the file back when it has something to keep.
- **Clicks and keys go through the real session,** so a button that's covered, off the window, or behind an alert can't be
  pressed. An app's own menu items are chosen directly: they're checked for being disabled, but the menu isn't opened.
- **A case fails when any of the app's code does,** a time limit included. VentureOS's looked for errors in what was printed.
- **Text is measured roughly,** since only Cosmos can read the font.

### Phase 4: The controls

It was one phase with Files and Terminal. The controls were enough on their own, and the apps are easier to judge once those
have settled.

- Fields and text areas, with selection, undo, and a clipboard shared by every app.
- Lists, the icon grid, scroll bars, sidebars, and toolbars.
- `<Slider>`, `<ProgressBar>`, `<Region>`, `<Pane>`, and `<Box>`. Sampler shows and tests them, with the rest.
- What airo needs to use each of them.

**Done when** every control in Sampler works by mouse and by keyboard in QEMU, in light and dark, and airo's tests for it pass.

**Found out,** in QEMU as before:

- Drawing Sampler, with the frames that show new text included, takes 18 ms on x64 on average, and 89 at most.
- **A long text is slow once.** Giving an area 58,000 characters in 800 paragraphs takes 0.8 seconds on ARM64, since every line
  has to be measured. Typing in it afterwards only wraps the paragraph that changed, and keeps up.
- **ARM64 is missing keys.** Cosmos 3.0.99 doesn't know Home, End, Page Up, Page Down, or Delete from QEMU's
  `virtio-keyboard-device`, so they do nothing there. Everything they do has another way.

Built differently from the plan, or from Hudini:

- **A toolbar is only a row.** Hudini has elements for a toolbar's items and for a title that can be typed in. Here, buttons and
  a field go in it as they are, and a field takes the title's place.
- **An item chooses its pane,** in the document, so moving between pages needs no code and can't leave none showing.
- **Buttons can be `joined` and have a `symbol`,** which Back and Forward needed.
- **One function hears everything a control does,** and the event says what kind it was.
- **What an app draws is a list of shapes,** kept by the system. Drawing a window never waits for an app.
- **The caret doesn't blink,** so a window with a field in it isn't drawn twice a second for nothing.
- **Tab always goes to the next control,** so nobody gets stuck in an area. A tab can't be typed there.

### Phase 5: Files

It was one phase with Terminal, which turned out to need a design of its own.

- Files as an ordinary app that's also the default desktop app.
- What it needs from the system: buttons that choose a pane, files that can be moved, a way to open another app, and an alert
  that can ask for a name.

**Done when** Files can reach any folder, open an app, rename and delete a file, and make a folder.

**Found out,** in QEMU as before:

- A folder of 400 files opens in about half a second on either processor, and the time grows faster than the number of files.
  Around a thousand would reach the 5 seconds an app's code is allowed, and the folder wouldn't open.
- Cosmos moves a folder with everything in it. It refuses to change only the capitals in a name, so that goes by way of another
  name.

Built differently from the plan:

- **Files isn't kept running.** The system's menu always has Open Files, and `desktop` opens it when no window is. That's a way
  back from an empty desktop without an app that runs with nothing to show.
- **The system opens apps, and says when one won't.** An app only asks, with `foundation.desktop.open`, and hears nothing back.
- **`foundation.desktop` doesn't list apps yet.** Dock is what needs that.
- **A new name is asked for in an alert** with a field, rather than typed over the old one in place.
- **What can't be changed is turned off,** and the line at the bottom says `read-only`, in the system's folder.

### Phase 6: Terminal

A window onto the command shell, with a shell of its own.

**There's no `<Terminal>` element.** Ghostty, Windows Terminal, and Kwi each have a control for it, because the programs they run
repaint a grid of characters with escape codes. Rhodium's commands print lines, and a text area shows lines. What's worth
taking from all three is the split between the session, which runs things, and the view, which shows them.

| Part | What it does |
| --- | --- |
| The shell's session, from `foundation.openShell` | Runs a line, reports what it prints as it's printed, says when it's done, and can be stopped. History and completing names are its own, not Terminal's |
| `<TextArea>` | Gains a mode where only what comes after the output can be edited, colour on parts of its text, a monospace style, and a way to pass Up, Down, and Tab to the app |
| Terminal | A short piece of Lua that joins the two |

- **Colour is by role.** A command names one, such as `warning`, and there are no escape codes. Output that's captured stays plain.
- **The screen is dark in both themes,** with the dark theme's roles. Folders get one new role, a fixed light blue, since the
  accent marks state.
- **The font** is Fira Code at 13 pixels, from VentureOS, with its licence.
- **The prompt** is the folder and `>`. The title is the folder too, with the command while one runs. `ls` keeps one name to a
  line, so its output can be used by something else.
- **The caret** is a block that doesn't blink, and an outline when the window isn't in front.
- **Typing goes to the bottom.** New output doesn't pull the view down when someone has scrolled up.
- **Ctrl+C copies** when something is selected, and otherwise stops the command.
- **Two things ask first,** with Cancel as the default: pasting several lines, which shows them, and closing while a command runs.
- **It keeps 2,000 lines** to begin with, until that's measured.
- **Each session is a window.** Tabs would be a control for every app, later. There are no splits, and no programs that take over
  the screen. A grid control would earn its place with those.

It begins with a throwaway test of the one thing nobody has tried: running a command on a second thread, so the desktop carries
on. Today, a `ping` can hold it still for 8 seconds. If Cosmos can't do that safely, the desktop is redrawn between lines instead,
and a command that prints nothing still holds it up.

**Done when** Terminal runs every command that doesn't need the console, and a slow one can be stopped.

**Found out,** in QEMU as before:

- A second thread works on both processors, but two threads writing files at once leaves the wrong contents in them. So commands
  take turns with the desktop, 8 ms at a time, and only waiting on the network happens beside it.
- Cosmos never gives back a finished thread's memory. The system faulted after a few hundred, so threads are used again.
- 2,000 lines is fine. A frame takes about 21 ms while a command prints thousands of lines, with the slowest under 100, and about
  the same when typing below a full window.

Built differently from the plan:

- **Up to 8 commands run at once,** in every window together.
- **A command waiting on the network can't be interrupted.** Stopping it gives the prompt back, and it finishes out of sight.
- **Stop shows no shortcut in its menu,** since Ctrl+C is Copy's there. Ctrl+C and Escape both stop.
- **What's typed while a command runs is kept,** and waits for the prompt. Enter does nothing until then.
- **Quitting doesn't ask,** as closing a window does.
- **The folder colour** has a darker blue in light, for windows that aren't dark.

### Phase 7: Dock and finish

- `<Panel>` and `<Shelf>`, with Dock on them, `<StatusItem>`, and minimizing. The menu bar and Dock survive any app.
- `<Drawer>`, and notifications: toasts, the bell, and the history in a drawer. `<Scroll>` isn't due until 0.4, so the system
  scrolls the history itself.
- Wallpaper, glass, and the `appearance` command: light, dark, accent, pinstripes, corners, and transparency.
- Every accent and custom colours checked for contrast, ARM64 booted, and the architecture, README, and AGENTS.md brought up
  to date.

**Done when** 0.2 is: a desktop someone can open, use, and leave, with nothing in it that can't be got out of.

**Found out,** in QEMU as before:

- Glass at 86% didn't leave enough contrast for text over a black or a white wallpaper. Drawers and status panels are at 89%.
- Blurring at every step of a slide made frames as slow as 90 ms. The blur is now worked out once, for where the drawer
  comes to rest. A desktop with drawers in use averages about 25 ms a frame, and the one that works out the blur can still take 90.
- A hundred windows work, slowly: a frame takes about a fifth of a second. The hundred-and-first used to crash the app
  after three tries. It's refused now, and a notification says why.

Built differently from the plan:

- **A panel is only a shelf,** as wide as its icons. There's one, and its app needs the `system` scope.
- **Dock is kept running by the system,** which starts it again if it ends. A Window menu also has the minimized windows.
- **The history is drawn by the system,** as planned. The arrows scroll it, since ARM64 has no Page keys yet, and Tab moves between cards.
- **`appearance` also turns motion off.**
- **Terminal is the first to use notifications.** It says when a command has finished out of sight.
- **Crashes are still an alert.** Someone's work may have gone with the app, so it shouldn't pass by in 5 seconds.

## How it's checked

- **Tests** cover what can be decided without a screen: the reader, layout, who has the keyboard, windows' order, and
  contrast on every accent. Drawing is tested by what it asks the painter for, not by comparing pictures.
- **QEMU** covers the rest, driven off-screen, with pictures compared by eye to the mockups.
- **By hand, on purpose:** odd orders, empty folders, long names, quitting halfway, and a hundred windows.
- VentureOS's 640 or so tests of its desktop are a list of what it had to get right. Those for behaviour that's kept come
  over with it, and those that pin its old look or format don't.

## Risks

- **Phase 1 is the heaviest,** since it needs a little of everything. If it grows, shadows and custom accents can move to
  phase 2 without holding anything up.
- **Six elements have no built-in app in 0.2:** `<Slider>`, `<ProgressBar>`, `<Region>`, `<Pane>`, `<Box>`, and `<StatusItem>`. A
  sample won't show what's awkward about them as well as an app would, so they may change once Settings and System Monitor
  use them. Any that isn't ready moves to 0.4 rather than holding up the release.
- **A sliding drawer** redraws a tall strip of glass in every frame. If phase 1's numbers say that's too much, it appears at
  once instead.
- **Drawing cost** is known for one window only. If a frame takes too long, the order to give things up is the blur of shadows, then glass.
- **What's built into the kernel tops out near 16 MB.** VentureOS's four wallpapers take 4.6 MB, and its fonts half of one.
  There's room, but not for many more pictures.
- **Running commands in the background** is untried. Cosmos has a scheduler, but Rhodium has never used a second thread, and
  Cosmos' sockets aren't safe across them. Phase 6 finds out first.
- **Lua's own `io` library gets past an app's scopes.** It doesn't matter while every app is built in. It has to be settled
  before anyone else's app runs.
