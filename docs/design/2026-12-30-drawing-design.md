# The 0.4 drawing

**Status:** built, both phases. **For:** 0.4, Vela. **Date:** 2026-12-30.

Any change used to mean drawing the whole screen again, even a blinking caret. This draws only the parts that changed.

## What was measured

In QEMU, at 1024 by 768, with Terminal, Notes, and Calculator open. These are medians of short runs on a busy computer, so the gaps between them
mean more than the numbers.

| In milliseconds | x64 | ARM64 |
| --- | --- | --- |
| Copying a frame to the screen | 1.9 | 1.8 |
| Comparing a frame with the last, pixel by pixel | 7 to 11 | 6 to 8 |
| Drawing a frame after a key in Notes | 58.5 | 39.5 |
| The part of that spent on shadows | 31.2 | 18.0 |

A key changes about 4 of the screen's 192 tiles. So the time goes into drawing, not into showing what was drawn.

## Goals

- Typing, a caret, and a button draw only what's around them.
- The pixels are the same as if everything had been drawn.
- Nothing that draws has to know about it.

## Non-goals

- **Copying less to the screen.** There are 2 ms in it at most. Cosmos is adding this itself, and Rhodium can use it once it's there.
- **A lower resolution while something moves.** It would blur text, and it helps most where sending pixels is slow.

## How to know what changed

| | What it costs |
| --- | --- |
| Compare finished frames, as tgk does | Everything is drawn first, which is the slow part |
| Have each window and control say what it changed | Every place that changes something has to remember to, and one that forgets leaves old pixels behind |
| **Write down what's drawn, and compare that** | About 2 ms a frame to write down and compare |

The last was chosen. Each frame is a list of steps, such as a fill or a line of text. Each tile has a sum of the steps that touch it, and a tile whose
sum hasn't changed is left alone. The rest are put together into larger areas, and the steps are drawn there.

**Glass** shows more than what touches its own tile, since its blur reaches further. So the sum of a pane has everything drawn under any of it, and
a change there draws the whole pane. A blur is kept for as long as that sum is the same.

## The phases

- **Phase 5: Tiles.** What's above.
- **Phase 6: Shadows.** They're the largest part of what's left. One that's under another window needn't be drawn, and the rest can be kept. If
  dragging is still slow after that, shadows get simpler while something moves, and are drawn properly once it stops.

## Phase 5, once it was built

The same run, with each frame drawn both ways. All 110 frames matched on each processor.

| In milliseconds | x64, all of it | x64, tiles | ARM64, all of it | ARM64, tiles |
| --- | --- | --- | --- | --- |
| After a key in Notes | 23.5 | 5.4 | 15.7 | 3.9 |
| Dragging a window | 23.0 | 16.5 | 15.0 | 11.2 |

The computer was less busy than for the first table, so the two tables can't be compared with each other.

## Phase 6, once it was built

Most of a shadow's time went into working out a bell curve four times for each row and column of it, even where its window covered it all. That's
now a small table for each blur. The same run again, before and after:

| In milliseconds | x64, before | x64, after | ARM64, before | ARM64, after |
| --- | --- | --- | --- | --- |
| Shadows, after a key in Notes | 3.1 | 0.2 | 1.5 | 0.1 |
| All of the drawing, after a key in Notes | 5.4 | 2.1 | 3.1 | 1.2 |
| Shadows, dragging a window | 9.3 | 5.1 | 5.1 | 3.4 |
| All of the drawing, dragging a window | 16.1 | 11.7 | 11.2 | 9.2 |

Writing the steps down takes another 2 to 4 ms.

**Built differently:**

- **Shadows aren't simpler while something moves.** Dragging fits in about 16 ms with them, copying included, so there was nothing to gain that
  anyone would see.
- **A shadow under another window is still drawn.** Leaving it out has to allow for glass and rounded corners, which read what's under them. There
  was too little left in it to be worth that.

**Found out:** the slowest frames, of 200 ms to a second, aren't slow to draw. That time goes by before drawing starts, mostly while an app opens or
its code runs.

## Risks

- **Two different lists of steps could have the same sum.** With 64 bits, that's about once in 18 quintillion.
- **Something that's drawn but isn't in a step** would leave old pixels behind. Tests draw random things, and use the desktop at random, and compare
  every frame with one that's drawn whole.
- **A change to everything,** such as another theme, costs those 2 ms more than before.

## Credits

- [tgk](https://github.com/terminal-graphics/tgk), for the idea of tiles.
- [Cached Software Rendering](https://rxi.github.io/cached_software_rendering.html), by rxi, for summing up what touches each one.
