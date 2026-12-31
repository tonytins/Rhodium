# The 0.5 Roundhouse

**Status:** built. **For:** 0.5. **Date:** 2026-12-31.

0.5 brings Roundhouse, where Rhodium's interfaces are designed and its apps are worked on. It also writes down how Rhodium looks and behaves, as its
Human Interface Guidelines. They were drafted, and every window here was tried as a mockup, before this was agreed. Where a mockup and this page
differ, this page is right.

## Why

- **Interfaces are written by hand.** Placing something means booting Rhodium to see it, or guessing.
- **Agents write code well, and don't see the result as a person does.** The look is a person's to decide, and that takes a place to do it by hand.
- **The look was only in the code.** Each new window was drawn from the last, with nothing to check either against.

## Goals

- Design any of the five kinds of interface, drawn exactly as Rhodium draws it, in both shells and both appearances.
- Work on a whole app: its interfaces, Lua, tests, and `Info.xml`.
- Test it through airo, and run it on a real Rhodium through vdb.
- Work on the same files as a coding agent, at the same time, with neither losing anything.
- The guidelines, in `docs/hig/`, and a check of the look against them.

## Non-goals

- **A simulator.** VentureOS's was a second desktop to look after. The canvas shows the look, airo the behaviour, and vdb the real thing.
- **An agent, a chat, or a prompt** inside Roundhouse.
- **Completion,** or anything else that floats over the text.
- **Git.** Projects are ordinary folders, and people have a tool for it.
- **Drawing pictures and icons.**

**Saved for later,** since 0.5 is large as it is:

| | Until then |
| --- | --- |
| Find | Another editor |
| Renaming and deleting a project's files | The computer's own file manager. Roundhouse notices |
| Settings | Appearance follows the computer's, the accent is Rhodium's blue, and Rhodium is at this computer, port 28455 |

## What was considered

| Question | Chosen | Not chosen |
| --- | --- | --- |
| How the canvas draws | With Rhodium's own code, `InterfaceView` and `FramePainter`, into memory | Avalonia's controls made to look the same. They'd drift apart |
| What an edit changes | The text, with everything else read from it again | A model that's written back out, which loses comments and spacing |
| How Roundhouse talks to vdb | A client of its own in C#, on the handshake and cryptography `Rhodium.Common` has | Running the Swift `vdb`. Everyone using Roundhouse would need the Swift toolchain, and nobody has tried vdb on Windows |
| Tests | airo's kit, inside Roundhouse | Running `airo` and reading what it prints |
| Two things using Rhodium | vdb takes two connections | Taking turns. What's printed between turns would be missed, or come late |
| VentureOS's Roundhouse | Bring over the parts that worked, and build the windows again | Bring it over whole. Its main window is 2,600 lines in one file |

Sharing cryptography was turned down for `vdb` in 0.3, because a mistake would be on both sides and pass. The Swift `vdb` still checks it
independently, and the recorded conversations check all three.

## The windows

Each was tried as a mockup first. In short:

- **Welcome:** recent projects, Open, and New Project. Closing a project comes back here.
- **New Project:** a name, what it starts with, an identifier, and a folder.
- **The main window, with an interface open:** files and the outline at the left, the canvas with the text under it, and the inspector and palette at the
  right.
- **With code open:** the text has the room to itself.
- **With `Info.xml` open:** a form over its own text.
- **New Interface:** a kind and a name.

**The livery** goes around all of them. The bar's buttons are gold against its blue, and orange in dark, with white
text. A window that fills the screen has it only in the bar. White on gold alone is hard to read, so its letters have a dark edge. Window buttons and menus are the computer's own.

## Where the code goes

| Project | Holds | Depends on |
| --- | --- | --- |
| `src/Rhodium.Roundhouse` | The windows, and what's particular to Avalonia | The kit below, Avalonia, AvaloniaEdit, and NLog |
| `src/Rhodium.Roundhouse.Kit` | Projects, edits, saving, watching, tests, and the vdb client. It has no window, so all of it can be tested without one | `Rhodium.Airo.Kit`, `Rhodium.Desktop`, `Rhodium.Common`, and `Rhodium.Interface` |
| `tests/Rhodium.Roundhouse.Tests` | Both | xUnit, and Avalonia's own headless package |

Nothing depends on either one, and Avalonia never reaches a project the kernel uses.

**The kit reads fonts and pictures with the kernel's own code.** This changed while phase 2 was built. The plan was VentureOS's Skia typeface, whose letters are shaped
differently from Rhodium's, so the canvas could only have come close. Cosmos' font and PNG readers turned out to run on ordinary .NET, so the kit compiles the kernel's
`CosmosTypeface`, `FixedWidthTypeface`, and `PngLoader` itself, over the same version of Cosmos. It doesn't refer to the kernel project, and a test holds the two versions
together.

In the kit, each part decides one thing:

| Part | Decides |
| --- | --- |
| The open file | Its text, its undo, and whether it's on the disk |
| The document | What the text says: Rhodium's reading of it, or the mistake and the last good one |
| Edits | What the text becomes when something is added, moved, placed, or deleted |
| The project | Which files there are, and which changed outside |
| Tests | What's running, and what failed where |
| Rhodium | Whether it's paired, connected, or sending, and what was printed |

**From VentureOS:** `FlatXmlEditor` with its tests, the rules for names, the coloured bar as a title bar (`TitleBars`, `TitleBarPanel`, and
`MacTitleBar`), the log, and the packaging scripts. Its designer worked with fixed positions, and its simulator, tabs, and welcome window are left
behind.

**A change to `Rhodium.Desktop`:** the canvas needs a window's frame, a drawer, and a status item's panel drawn without a running system.
`InterfacePreview` opens the interface on a desktop of its own, through the same session Rhodium has, and draws that.

## Text, saving, and undo

- **The text is the only copy.** The canvas, outline, inspector, and form are all read from it, so they can't disagree.
- **An edit is checked before it's kept.** The result goes through Rhodium's reader, and one it would refuse isn't made.
- **Typing isn't checked first.** It can be wrong for as long as it takes, with the last good reading on show and turned off.
- **It saves when typing pauses,** when another file or window is chosen, and before Test and Run. A file is written beside the old one and takes its place.
- **A change from outside** is noticed by what's in the file, so Roundhouse's own saves aren't mistaken for one. It becomes one step of undo. If something
  was typed and not saved yet, that's the step before it.
- **A file deleted outside** while it's open stays open, and the status line says so. Typing in it makes it again.
- **A file that isn't UTF-8,** or is over 1 MiB, is refused with the reason, and never written to.
- **When it can't save,** the status line says so and it tries again. Closing asks first, and says what would be lost.

## Testing and running

- **Test** saves, then runs airo's kit in both shells, away from the window. A failure in only one shell names it. One that every test shares is said once.
- **Stop** ends it after the test it's on. A test that never ends has airo's limit of 30 seconds.
- **Run** saves, builds the `.app` in a temporary folder, sends it, and opens it.
- **The connection stays open** to hear what the app prints, until the project is closed. If it breaks, the status line says so, and Run connects again.
- **Keys are shared with `vdb`,** in `~/.config/vdb`, so a computer that's paired in one is paired in both.

### Changes to vdb

- **Two connections.** A third is told `two are connected`. One app is sent at a time, and one computer pairs at a time, since those have one place to go on
  Rhodium. The plug in the menu bar lists both.
- **Which app a line is from.** A new command, `listen`, is like `log`, but a line an app printed comes as `from <identifier> <text>`. What the system says still comes as
  `out`. `log` stays as it is, so nothing that uses it changes.
- **Both are additions,** so the protocol stays `vdb/2`. Rhodium names `listen` when a computer connects. Without it, Roundhouse uses `log`.

### Changes to airo

- **A failure names the project's own file,** `App/Lua/main.lua:118`, instead of the simulated disk's, cut short.

## The guidelines

They're in [`docs/hig/`](../hig/README.md), and read as a formal set of guidelines, as Apple's and GNOME's do: the principles, then colour, type, layout, and
writing, then each control with the same parts. They were written in phase 5, once Roundhouse had tried them, and the look is checked against them then.

Two small changes to the system came from them: only the list with the keyboard wears the accent, and `Running Apps` has no ellipsis, since it only
opens a window.

## Phases

Each leaves everything working, and ends with its tests passing and the result looked at.

### Phase 1: The guidelines and mockups

Done.

### Phase 2: The canvas

Roundhouse opens a `.uix` file and shows it.

- Both projects, the livery, and the computer's window buttons and menus.
- The canvas, for all five kinds, in both shells and appearances, with Fit and Full Size.
- The outline, the text with its colours, and choosing something in any of the three.
- A mistake said by line, and saving, undo, and changes from outside.
- **Checked by** comparing the canvas with Rhodium's own drawing of every interface in `apps/` and `samples/`, pixel for pixel.

Built. The canvas was the same as Rhodium in QEMU for every one, and for the lock screen, apart from what a running system adds: the pointer, the words it fills in, and
the name of the app in front in the menu bar. Test and Run aren't in the bar until phase 4, when they do something.

### Phase 3: The designer

- `FlatXmlEditor`, the inspector, the palette, and moving within a stack.
- Placing by edges, and deleting.
- **Checked by** trying every item in the palette in every kind and place it's allowed, on Rhodium's reader, and by adding and undoing until the text is as it began.

Built. The palette was tried at every element of every interface in the repository. Four things came out differently from the mockups:

- **Styles, strings, and panes are chosen from what the interface has,** rather than typed, so one that isn't there can't be asked for. Renaming one renames what
  uses it. Renaming a control doesn't change the Lua that calls it.
- **What's typed in a field counts on Enter, or on leaving it.** Escape or Undo puts back what it said first.
- **The palette has controls and layouts.** Items, tabs, rows, menus, and styles are added in the text, and can be changed, moved, and deleted like the rest.
- **The window is at least 960 by 540,** which is what the inspector and the canvas's buttons need side by side.

Roundhouse's own words moved to `.cst` tables, as Rhodium's are.

### Phase 4: Projects

- Welcome, New Project, New Interface, and the file list.
- Lua, tests, and the `Info.xml` form.
- Pairing and Run, with both changes to vdb, on both sides, in the recorded conversations, and in its documentation.
- airo's file names.
- **Checked by** making an app from nothing, with an agent working on it at the same time, and running it on Rhodium in QEMU.

Built. An app was started from Welcome and given a button, while an agent wrote its Lua and a test. It was paired with Rhodium in QEMU, tested, and run, and
the agent used it there while Roundhouse showed what it printed. Four things came out differently from the mockups or this page:

- **Opening is two commands,** Open Project and Open Interface, since a computer's own window for it picks a folder or a file, and not either.
- **What's typed in the form counts on Enter, or on leaving the field,** as in the inspector, and not with each letter.
- **Run says `Connecting to Rhodium` first,** and `Sending` once there's something to send to. A port that's forwarded to nothing takes 8 seconds to give up on.
- **`vdb log` has `--names`,** which is how the Swift side uses `listen`.

### Phase 5: The finish

- `docs/hig/`, with its numbers held to the code by a test, and the look checked against it.
- The two changes to the system.
- Packages for macOS, Linux, and Windows, the keyboard and screen readers, and a guide for someone who has never seen Rhodium.

Built. Velopack makes the packages, which was agreed during this phase. They aren't signed.

The plan was that if 0.5 had to be cut, the packages would go first. It runs from the repository without them, as airo does.

## Risks

- **It's the largest release so far.** Phase 2 is useful alone, since it shows interfaces without booting, so stopping early still leaves something.
- **`Rhodium.Desktop` was made for one machine and one session.** Two canvases at once, or tests in both shells at once, may find something shared that shouldn't be.
- **Two connections use more memory,** and [it already runs low](../known-issues.md). The hour-long run is done again with both connected.
- **Avalonia's own controls** need Rhodium's look, and a popup or a menu may not take all of it.
- **The computers I can't check.** Windows, and Linux outside a container, need Tony Bark's eyes. So does a real macOS window.
- **What `vdb` trusts can do anything on Rhodium.** Roundhouse becomes one more program holding that key.

## Dependencies

All were approved for Roundhouse in `AGENTS.md`: Avalonia 12, AvaloniaEdit and its TextMate add-on 12.0, NLog 6.2, and, in phase 5, Velopack 1.2. The tests also need `Avalonia.Headless`, which is part of
Avalonia and isn't named there. Avalonia is at 12.2.2, which works with AvaloniaEdit 12.0. **The TextMate add-on isn't used.** It was
planned for Lua, and would have brought four packages and a native library. Lua's own parser finds the mistakes, and a small reader in the kit tells the words apart for the
colours and the outline, as an interface's colours come from the reader that read it. The kit also has `Cosmos.Kernel.System`, at the kernel's version, for its fonts and pictures.

## Still open

- **0.5's nebula.**
- **The logo,** which is VentureOS's for now.
