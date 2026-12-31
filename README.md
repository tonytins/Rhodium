# Rhodium

A hobby operating system written in C# on [Cosmos](https://github.com/CosmosOS/Cosmos), with a desktop in the spirit
of early Aqua and apps written in Lua.

> **It's early.** Rhodium boots to a prompt that runs commands and Lua, with a network. Type `help` for a list. `desktop`
> opens the desktop, with your files on it, a dock, notifications, and five apps: Files, Terminal, Notes, Calculator, and Settings, which
> changes its wallpaper, colours, and more, or puts a taskbar in the dock's place. Running Apps, in the Rh menu, gets out of anything that's stuck. Ctrl+Alt+L locks the screen, which only covers it, and Space unlocks it. Ctrl+Shift+Q comes back to the prompt. Everything runs from memory, so nothing you save
> survives a restart.

## What it will be

- **A kernel in C#,** compiled ahead of time, that boots in QEMU on x64, with ARM64 kept building.
- **A desktop** with compact windows, in light and dark, with one accent colour you choose. It has a menu bar and a dock, or a taskbar with
  menus in the windows.
- **Apps as bundles:** a folder with an interface in XML and its behaviour in Lua. The built-in apps use the same API as
  any other.
- **Its own tools:** [Roundhouse](#roundhouse) is an IDE with an interface designer, [airo](docs/airo/README.md) builds apps and
  runs their tests without booting anything, and [vdb](docs/vdb/README.md) sends them to a running system, where
  [an agent](docs/vdb/README.md#letting-an-agent-use-it) can use them.

[The architecture](docs/architecture.md) is how it works today. [The design](docs/design/2026-12-27-rhodium-design.md)
says how the rest will, and [the roadmap](docs/ROADMAP.md) says in what order.

## Building it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Cosmos' tools, which bring QEMU with them:

```sh
dotnet tool install -g Cosmos.Tools
cosmos install
```

On Windows, Cosmos has [an installer](https://github.com/CosmosOS/Cosmos/releases) instead. Then, from this folder:

```sh
./run.sh              # build the kernel and boot it in a window
./run.sh --headless   # or with only its messages, in the terminal; Ctrl+C stops it
./run.sh --vdb        # or so that vdb can send it apps from this computer
```

## Roundhouse

Roundhouse starts an app, or opens one, with its interfaces, its Lua, and what `Info.xml` says it is in one window. It shows an interface exactly as
Rhodium draws it, in either shell, light or dark, beside its text. Choose something on the canvas, in the outline, or in the text, and it's chosen in
all three. It saves as you type, and takes in what another editor or a coding agent changes. Add a control from the palette, then change it, place it
by its edges, or move it in its stack, without writing the text yourself. Any of it can be undone. Test runs the app's tests in both shells, and goes to the
line that failed. Run opens the app on Rhodium, and shows what it prints there.

```sh
dotnet run --project src/Rhodium.Roundhouse                              # start an app, or go on with one
dotnet run --project src/Rhodium.Roundhouse -- apps/Calculator.rproj
```

For Run, boot Rhodium with `./run.sh --vdb`, and type `vdb on` and then `desktop` at its prompt. The first time, both sides show a code to compare. Roundhouse
looks for Rhodium on this computer only.

[Its guide](docs/roundhouse/README.md) makes a first app, and says how to package it to run without .NET.

It only needs the .NET SDK. It's meant for macOS, Linux, and Windows, and [hasn't been tried on Windows yet](docs/known-issues.md#rh-11-roundhouse-is-untried-on-windows).

## Where it comes from

Rhodium starts over from [VentureOS](https://github.com/tonytins/VentureOS), by the same author. The parts that worked
come across, and the interface format, the look, and the desktop's structure are rebuilt.

## Contributing

Ideas and questions are welcome as issues. [AGENTS.md](AGENTS.md) has the rules every change follows, for people as well
as coding agents.

## Licence

Rhodium is under the [Mozilla Public License 2.0](LICENSE). Changes to its files stay open, and apps written for it can
use any licence. Work from elsewhere keeps its own:

- Open Sans, the desktop's font, is under [the Apache License 2.0](rootfs/system/fonts/OpenSans-LICENSE.txt).
- Fira Code, Terminal's font, is under [the SIL Open Font License 1.1](rootfs/system/fonts/FiraCode-OFL.txt).
- [The wallpapers](rootfs/system/wallpaper/CREDITS.txt) are in the public domain or under CC0.
- [The interface format's spec](docs/interface/README.md) is in the public domain.
- [The Human Interface Guidelines](docs/hig/README.md) are in the public domain, but for the wallpaper in some of their pictures.

## Credits

The look learns from Mac OS X's early Aqua and GNOME's Human Interface Guidelines. The interface format grew out of
[Hudini](https://github.com/tonytins/Hudini)'s UIScript, which was inspired by The Sims Online's interface files.
