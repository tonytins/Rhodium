# Rhodium's architecture

How the system works today: it boots to a command shell that runs Lua, and `desktop` opens a first, small desktop. Where this page and the
code differ, the code is right and this page needs fixing. What's planned is in [the roadmap](ROADMAP.md) and
[the designs](design/README.md).

## The pieces

```mermaid
flowchart TD
    Kernel["Rhodium.Kernel<br/>boot, disk, keyboard, network, screen, mouse"]
    Desktop["Rhodium.Desktop<br/>look, layout, drawing, windows"]
    Common["Rhodium.Common<br/>shell, Lua, apps, processes"]
    Interface["Rhodium.Interface<br/>documents, XML, string tables"]
    Files["rootfs/system<br/>Lua commands, modules, init.lua, fonts"]
    Apps["apps<br/>built-in apps"]
    Cosmos["Cosmos<br/>drivers, memory, files, network stack"]
    Kernel --> Desktop --> Common --> Interface
    Kernel --> Cosmos
    Files -- "built into" --> Kernel
    Apps -- "built into" --> Kernel
```

Cosmos runs the hardware. Rhodium decides what runs at boot, which failures matter, and what a person sees.

**What doesn't need hardware stays out of the kernel.** `Rhodium.Common` and `Rhodium.Desktop` never refer to Cosmos' kernel, so
they're tested on an ordinary computer, and Roundhouse will run the same code. They reach the machine through a few
interfaces the kernel fills in:

| Interface | What it gives | In the kernel |
| --- | --- | --- |
| `IShellConsole` | The screen, the keyboard, and the key that interrupts | `SystemConsole` |
| `IShellHost` | Halting, restarting, and turning off | `RhodiumKernel` |
| `ISystemInfo` | The version, memory, uptime, clock, disk space, network, and processes | `KernelSystemInfo` |
| `INetworkTools` | Looking up names and pinging | `NetworkTools` |
| `ITypeface` | How wide text is, and its letters as a mask | `CosmosTypeface` |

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

After each command, the supervisor ends apps that crashed and restarts the ones being kept.

An app can open a shell of its own. It has the same commands but no console, so it can't open the Lua prompt.

## Lua and apps

- **`foundation`** is the table Lua reaches the system through. Code declares what it needs, `system`, `network`, `shell`, or
  `files`, in a script's `-- Needs:` line or an app's `Info.xml`, and a function outside that says which is missing. What a
  person types at the prompt has all of them.
- **The scopes aren't a sandbox.** They cover `foundation`, and Lua's own `io` library still opens any file.
- **An owner** (`LuaOwner`) is Lua that lasts, such as an app. Everything it sets up comes with an undo, and ending the
  owner runs them, newest first.
- **An app** is a folder ending in `.app`, with `Contents/Info.xml` and `Contents/Lua/main.lua`. `AppManager` opens it as an
  owner, inside a process the `Supervisor` keeps. Three failures within a minute count as a crash.
- **Everything runs on one thread.** While a script runs, nothing else does, so each run can be stopped.

## The desktop

`desktop` shows it and `appearance` changes how it looks. The shell doesn't know it's there: `RhodiumKernel` puts the two
together, handing the shell those commands, and `AppManager` a way to add `foundation.ui` to each app.

| Part | Decides |
| --- | --- |
| `InterfaceReader`, in `Rhodium.Interface` | What a `.uix` document says, or what's wrong with it. [The spec](interface/README.md) has the format |
| `InterfaceLayout` | Where each element goes |
| `InterfaceView` | What's checked, turned off, held down, or has the keyboard, and which button was pressed |
| `WindowManager` | Which windows are open, their order, and where they are |
| `DesktopSession` | Which of those the mouse or a key is for |
| `DesktopLook` | Every colour and size, from the theme and accent someone chose |
| `AppWindows` | Which windows are whose, and when an app is finished |

- **A frame** takes what the mouse and keyboard did, updates, then draws if anything looks different. Drawing changes nothing.
  With nothing new, the processor sleeps until the next interrupt.
- **Drawing is into memory,** a pixel at a time, then copied to the screen. The pointer goes on last, over a saved patch, so
  moving it draws nothing else.
- **Shadows** are worked out from the window's edges rather than kept as pictures, and text is kept once it's drawn.
- **The console is on the same screen,** so nothing may write to it while the desktop shows. What apps say then is held, up to
  200 lines, and printed at the prompt afterwards.
- **Windows outlast a visit.** Ctrl+Shift+Q goes back to the prompt with apps still open. When no window is left, it goes back
  by itself.
- Leaving writes how long frames took to the serial port.

Windows don't move yet, and there's no menu bar, dock, or wallpaper.

## Network

Rhodium uses the first adapter Cosmos finds. `net` reads its state each time rather than remembering what DHCP said.

`resolve` and `ping` check a name before sending anything, and wait up to 10 seconds at most. Two limits are Cosmos':

- Replies are checked for every 10 ms, so a quick one reads as 0 or 10 ms.
- Looking for a machine on the local network that isn't there can take a few seconds more, and can't be interrupted.

## Versions

The version is `GitInfo.txt`'s, with the last number counting the commits since it changed. `SystemVersion` carries it with
the commit, and whether the build had changes that weren't committed. The boot, a panic, and `info` all show the same text.

## Checking a change

`Rhodium.Common`, `Rhodium.Interface`, and `Rhodium.Desktop` have tests, which also run the commands in `rootfs/system/`. The kernel has none:
it's checked by booting it in QEMU, on x64 and ARM64. [AGENTS.md](../AGENTS.md#build-and-test) has the commands.
