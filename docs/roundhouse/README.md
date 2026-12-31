# Roundhouse

Roundhouse is where apps for Rhodium are made. This page gets it running, then makes an app with it, from an empty window to one that's tested.

[Rhodium](../../README.md) is a hobby operating system, with a desktop of its own. It usually runs in QEMU, a program that acts as a second computer. An app for
it is a window described in XML, and Lua code that says what the window does. Roundhouse draws the window as Rhodium would and runs the app's tests, so you
only need Rhodium to see the app run there. It runs on macOS, Linux, and Windows.

## Getting it

There are no downloads yet. With the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a copy of this repository, this opens it:

```sh
dotnet run --project src/Rhodium.Roundhouse
```

Or make [a package](#making-the-packages), which runs without .NET. The packages aren't signed, so macOS and Windows warn about them:

| On | Open | The first time |
| --- | --- | --- |
| macOS | The `.zip`, and move Roundhouse to Applications | macOS refuses. In System Settings, under Privacy & Security, choose Open Anyway |
| Windows | `setup.exe`, which installs it for your account, or the `.zip`, which only needs unpacking | Windows may stop it. Choose More info, then Run anyway |
| Linux | The `.AppImage`, once it's allowed to run: `chmod +x Roundhouse-*.AppImage` | It needs FUSE's `fusermount`. Without it, add `--appimage-extract-and-run` |

Nobody has tried it on [Windows](../known-issues.md#rh-11-roundhouse-is-untried-on-windows) yet. It never looks for updates, or connects to anything but Rhodium on
the same computer.

## A first app

It's a tally: a number, and a button that adds one to it.

### Start it

1. In the welcome window, choose **New Project…**
2. Name it `Tally`, and choose **Create**.

Its folder is `Tally.rproj`, and its window is on the canvas in the middle. At the left are its files, and under them the outline of what's in the window.
Everything is saved as you go.

### Lay it out

1. In the palette at the bottom right, choose **Text**. In the inspector above it, make **Text** `0`, and **Name** `count`. Enter finishes a field.
2. Choose **Button**. Make its **Text** `Add`, and its **Name** `add`.
3. The button is over the number. Further down the inspector, make **Top** `56`.

![Tally's window on the canvas, with its button chosen](tally.png)

What you see is what Rhodium will show. **Dock** and **Taskbar**, under the canvas, are the two ways Rhodium's desktop can be arranged, and **Light** and **Dark** are its two looks.
The text at the bottom is the same window, and changing either one changes the other.

### Make it work

Choose `main.lua` in the files. One line is there, which opens the window. Add this under it:

```lua

window:on("add", function()
  window:setText("count", tostring(tonumber(window:text("count")) + 1))
end)
```

`add` and `count` are the names from the inspector. When the button is pressed, the number is read, and one more is written in its place.

### Test it

Choose `opening.lua` in the files. It has a test that the window opens. Add another under it:

```lua

test.case("Counts", function(app)
  app:press("add")
  app:press("add")
  test.equal(app:text("count"), "2")
end)
```

Then choose **Test**, at the top right. The tests use the app as a person would, in both Dock and Taskbar. The bottom of the window says `2 passed`. When one
fails, a list opens, and choosing a line in it goes to the one that failed.

### Run it on Rhodium

This part needs Rhodium itself, and [the tools that build it](../../README.md#building-it).

1. In the repository, start it with `./run.sh --vdb`, which lets this computer send it apps.
2. At its prompt, type `vdb on`, and then `desktop`.
3. In Roundhouse, choose **Run**. The first time, both show six digits. If they're the same, choose **Trust** on Rhodium and **Pair** in Roundhouse.

Tally opens there. What it prints is listed under the open file in Roundhouse, and **Run** sends it again after a change. Rhodium keeps everything in memory, so
restarting it means pairing again.

## Finding things

| Part | What it's for |
| --- | --- |
| Files | What the app is made of. `Info.xml` says its name and what it may use, and opens as a form |
| Outline | What's in the window, or a code file's functions |
| Canvas | The window as Rhodium draws it. Click something to choose it |
| Inspector | What can be changed about whatever is chosen, and where it is |
| Palette | What can be added |
| Text | The file itself |

Everything works from the keyboard. F6 goes to the next part and Shift+F6 back, and the menus have the other shortcuts. Another editor, or a coding agent, can
work on the same files: what it changes shows at once, and can be undone.

## Where to go next

- [What a window can have](../interface/README.md), and what Lua can do with it
- [What a test can do](../airo/testing.md)
- [How an app should look and behave](../hig/README.md)
- The built-in apps, in [`apps/`](../../apps), which open in Roundhouse like any other. Calculator is a good first one to read
- [`samples/`](../../samples), where Sampler shows every control

## What it keeps

What was open lately, and a log for when something goes wrong, are in `Rhodium/Roundhouse`, in `~/Library/Application Support` on macOS, `~/.local/share` on Linux, and
`%LocalAppData%` on Windows. The key that Rhodium trusts is in `~/.config/vdb`, which [vdb](../vdb/README.md) shares.

## Making the packages

```sh
tools/roundhouse/package.sh                 # every system this computer can make one for
tools/roundhouse/package.sh linux-x64       # or only some
```

They go in `dist/roundhouse/`. The systems are `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`, `win-x64`, and `win-arm64`. macOS' can only be made on a Mac. Linux's
need `mksquashfs`, from `squashfs-tools`, or `squashfs` in Homebrew. [Velopack](https://velopack.io) puts them together.
