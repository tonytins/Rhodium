# Known issues

What's wrong with Rhodium, slow, or not to be relied on yet, and what's known about each. Plans are in [the roadmap](ROADMAP.md).

| Id | Issue | Kind | Status |
| --- | --- | --- | --- |
| [RH-1](#rh-1-memory-can-run-very-low) | Memory can run very low | Risk | Open |
| [RH-2](#rh-2-running-out-of-memory-in-one-piece-can-stop-the-machine) | Running out of memory in one piece can stop the machine | Risk | Open |
| [RH-3](#rh-3-the-desktop-pauses-while-an-app-opens) | The desktop pauses while an app opens | Slow | Open |
| [RH-4](#rh-4-a-tall-windows-bottom-can-be-out-of-reach-in-taskbar) | A tall window's bottom can be out of reach in Taskbar | Limit | Open |
| [RH-5](#rh-5-notes-overwrites-a-note-that-was-changed-elsewhere) | Notes overwrites a note that was changed elsewhere | Bug | Open |
| [RH-6](#rh-6-the-desktops-icons-can-be-a-minute-behind) | The desktop's icons can be a minute behind | Limit | Open |
| [RH-7](#rh-7-a-crash-on-the-desktop-closes-files-windows) | A crash on the desktop closes Files' windows | Limit | Open |
| [RH-8](#rh-8-some-keys-do-nothing-on-arm64) | Some keys do nothing on ARM64 | Cosmos | Open |
| [RH-9](#rh-9-nobody-else-has-reviewed-vdbs-cryptography) | Nobody else has reviewed vdb's cryptography | Risk | Open |
| [RH-10](#rh-10-real-hardware-is-untried) | Real hardware is untried | Risk | Open |
| [RH-11](#rh-11-roundhouse-is-untried-on-windows) | Roundhouse is untried on Windows | Risk | Open |
| [RH-12](#rh-12-roundhouses-packages-arent-signed) | Roundhouse's packages aren't signed | Limit | Open |

## Open

### RH-1: Memory can run very low

**Kind:** risk · **Seen:** 2026-12-31, 0.4

In an hour of switching shells, crashing the desktop, and opening apps, free memory fell to 12 MiB of 978 on x64, and to 87 of 759 on ARM64. It
recovered each time, and nothing failed. An hour the day before got down to 28 MiB on x64.

**Known so far:** it swings rather than falling steadily, so it doesn't look like a leak. What uses the memory hasn't been looked into.

### RH-2: Running out of memory in one piece can stop the machine

**Kind:** risk · **Seen:** 2026-12-30, 0.3

Cosmos never moves what's in use, so after a long run there can be plenty of memory free and no room in one piece for something large. Its `new` then
gives back `null`, and writing to that stops the machine.

**Known so far:** Rhodium's own large arrays come from `LargeArray`, which reports it instead. Those made inside .NET and Cosmos can't be made to.
RH-1 makes this more likely.

In an hour of vdb with two computers connected, 0.5 on ARM64 refused 7 of 233 pictures of the whole screen for this reason, and carried on. x64 refused
none. Earlier hours with one connected had no refusals, so the second may make them likelier, but that isn't established.

### RH-3: The desktop pauses while an app opens

**Kind:** slow · **Seen:** 2026-12-31, 0.4

Some frames take from 200 ms to about a second, and nothing on the screen moves meanwhile. In the same hour as RH-1, there were 304 of them in
about 14,800.

**Known so far:** 289 of the 304 spent most of that before drawing began. They come mostly while an app opens or its code runs, but which part of that is slow
hasn't been measured. Drawing was the slow part until 0.4, and [its design](design/2026-12-30-drawing-design.md) has the numbers.

### RH-4: A tall window's bottom can be out of reach in Taskbar

**Kind:** limit · **Seen:** 2026-12-30, 0.4

Taskbar gives each window a row for its menus, which makes it taller. One that isn't `resizable` can't get shorter to make up for it, so its bottom can
end up under the bar.

**Meanwhile:** keep such a window under 600 tall, as [the format's spec](interface/README.md) says. Every built-in app fits.

### RH-5: Notes overwrites a note that was changed elsewhere

**Kind:** bug · **Seen:** 2026-12-30, 0.4

When something else changes a note's file while Notes has it open, such as a command in Terminal, the next letter typed in Notes writes its own text over
that.

**Known so far:** Notes writes at every change and doesn't check the file first.

### RH-6: The desktop's icons can be a minute behind

**Kind:** limit · **Seen:** 2026-12-30, 0.4

A file that another app saves in the home folder can take up to a minute to show on the desktop.

**Known so far:** nothing tells an app that a file changed. Files looks again when an app opens or closes, each minute, and on each visit to the desktop.

### RH-7: A crash on the desktop closes Files' windows

**Kind:** limit · **Seen:** 2026-12-30, 0.4

Files draws the desktop's icons and its own windows in one process. When it crashes, the desktop comes back by itself, and its windows don't.

**Known so far:** splitting it in two would cure that, and cost a second copy of everything it loads.

### RH-8: Some keys do nothing on ARM64

**Kind:** Cosmos · **Seen:** 2026-12-29, 0.2

Delete, Home, End, Page Up, and Page Down do nothing in any app.

**Known so far:** Cosmos' keyboard for ARM64 doesn't recognize them.

**Meanwhile:** Ctrl+Alt+Backspace opens Running Apps in place of Ctrl+Alt+Delete.

### RH-9: Nobody else has reviewed vdb's cryptography

**Kind:** risk · **Seen:** 2026-12-29, 0.3

vdb's side in Rhodium is written by hand, from published standards. A mistake in it could let someone on the same network read or change what's sent.

**Known so far:** it's tested against the standards' own examples, and against Apple's swift-crypto.

**Meanwhile:** use vdb on a network you trust.

### RH-10: Real hardware is untried

**Kind:** risk · **Seen:** 2026-12-27, 0.1

Everything so far has run in QEMU. A real computer may not start, or may do something that never happens there.

### RH-11: Roundhouse is untried on Windows

**Kind:** risk · **Seen:** 2026-12-31, 0.5

Roundhouse is written for Windows too, and nobody has run it there. Its bar as the title bar, beside Windows' own buttons, is the likeliest part to be wrong.
Its installer has been made, on a Mac, and never opened.

### RH-12: Roundhouse's packages aren't signed

**Kind:** limit · **Seen:** 2026-12-31, 0.5

macOS refuses to open Roundhouse until someone allows it in System Settings, and Windows may warn about it.

**Known so far:** signing takes a paid developer account for each.

**Meanwhile:** [the guide](roundhouse/README.md#getting-it) says how to allow it.

## Closed

Nothing yet.

## Keeping it

- **What goes in:** something that's still there when the work that found it is over. What's found and fixed together only needs its commit.
- **The kinds:** a *bug* does the wrong thing. Something *slow* does the right thing too late. A *limit* works, up to a point. A *risk* hasn't gone wrong yet, or
  nobody has seen it. *Cosmos* is for what has to be fixed there.
- **An id is for good.** The next issue takes the next number, and none is used again. Commits, tests, and comments can name one, such as `RH-1`.
- **Say what was seen,** with the date, the version, and the numbers. Keep what's known apart from what's a guess.
- **When it's settled,** move it to Closed as *fixed*, with the cause and the commit, or *kept*, with the reason it's staying as it is. It's never deleted,
  since what fixed it can help with the next one.
- **GitHub's issues** are for what other people report. One that lasts gets an id here, with a link to it.
