# Project Guidelines

## Project structure

Rhodium is a hobby operating system by Tony Bark, written in C# on the
[Cosmos](https://github.com/CosmosOS/Cosmos) gen3 framework, which compiles the kernel ahead of time and boots it with
Limine. It targets x64 and ARM64 and runs in QEMU. It starts over from
[VentureOS](https://github.com/tonytins/VentureOS), taking the parts that worked. Where the two disagree, Rhodium's own
decisions win.

It's early: it boots to a command shell that runs Lua, and `desktop` opens a desktop with windows and menus. This file holds the rules every
change follows, including rules for parts that aren't here yet. Read the guide for the work at hand rather than all of
the docs.

| Working on | Read |
| --- | --- |
| What Rhodium is, and why | [The design](docs/design/2026-12-27-rhodium-design.md) |
| How it works now | [docs/architecture.md](docs/architecture.md) |
| What comes next | [docs/ROADMAP.md](docs/ROADMAP.md) |
| What's already known to be wrong | [docs/known-issues.md](docs/known-issues.md) |
| How something should look, behave, or read | [docs/hig/README.md](docs/hig/README.md), the guidelines |
| The interface format | [docs/interface/README.md](docs/interface/README.md), the spec |
| Sending apps to a running system | [docs/vdb/README.md](docs/vdb/README.md), and [its protocol](docs/vdb/protocol.md) |
| An app, or its tests | [docs/airo/testing.md](docs/airo/testing.md) |
| Using Roundhouse, or packaging it | [docs/roundhouse/README.md](docs/roundhouse/README.md) |
| Bringing code from VentureOS | [Bringing code over](#bringing-code-over) and [the design's list](docs/design/2026-12-27-rhodium-design.md#what-comes-from-ventureos) |
| The kernel | [C# and Cosmos](#c-and-cosmos) and [Never crash](#never-crash-outranks-feature-work) |
| Roundhouse | [Its design](docs/design/2026-12-31-roundhouse-design.md), and [how it works now](docs/architecture.md#roundhouse) |
| The desktop, a window, or a control | [The desktop](#the-desktop) and [Interface](#interface) |
| Anything a person reads | [Voice](#voice) |

- `src/Rhodium.Kernel` is the kernel, on Cosmos. `RhodiumKernel` is its entry point: the boot steps, then the shell.
  `Storage/` is the RAM disk the system runs from, which starts empty at every boot, and `Network/` the adapter.
  `SystemConsole` and `KernelSystemInfo` give the shell the machine, `KernelLog` writes to the serial port and the
  console, and `KernelPanic` stops a boot that can't go on. `Desktop/` is the `desktop` command, with its frame loop, keys,
  font, and PNG reader, and `Vdb/` the socket vdb is heard on. `SystemFiles.targets` builds `rootfs/system/` and the apps into it, and
  `Bootloader/limine.conf` boots it.
- `src/Rhodium.Common` is what doesn't need hardware, and never refers to the kernel. `Startup/` decides what a failed boot
  step means, and `Storage/` keeps a disk's blocks in memory. `Shell/` runs a line typed at the prompt: `SystemShell` puts
  the whole shell together, and `Commands/` holds the commands built into it, and `Sessions/`
  runs commands for windows, and other slow work, beside the desktop. `Scripting/` runs Lua and gives it the
  `foundation` table, `Vdb/` is Rhodium's side of vdb, with its hashes and ciphers in `Cryptography/`, `Bundles/` reads and opens `.app` bundles, and `Processes/` keeps the running ones. `SystemPaths` says
  where the system's files are, and `SystemVersion` which build this is. It depends on `Rhodium.Interface` and Cosmos' Lua
  package, which runs on ordinary .NET.
- `src/Rhodium.Desktop` is the desktop, drawn into memory. `Look/` has the colours, the accent rule, and the wallpaper, `Drawing/` the
  painter and the tiles it draws, `Views/` an interface's layout and state, with what each control does in `Controls/`, `Editing/` the text being typed, its
  undo, and the clipboard, `Windows/` the windows, shell screens, alerts, and Running Apps, `Shells/` the two ways the desktop can be arranged, the room the system's bar leaves, and which apps have the desktop and the panel, `Lock/` the lock screen, `Menus/` the menu bar, `Drawers/` what
  slides in at the side or opens under a status item, `Notifications/` what apps have said, `Keyboard/` who gets a key, `Apps/` what
  Lua can do with them, `Automation/` using a window by name, for airo and vdb, `Vdb/` what a connected computer reaches, and
  `Previews/` an interface drawn with nothing running, for Roundhouse.
  `DesktopSession` puts them together. It depends on `Rhodium.Common` and `Rhodium.Interface`, never the kernel, and
  `Rhodium.Common` never refers to it.
- `src/Rhodium.Interface` is the formats interfaces are written in: `Documents/`, which reads `.uix`, `Xml/`, which reads the
  part of XML they use, and `Strings/`, the `.cst` tables. It refers to nothing but .NET and CSTNet.
- `src/Rhodium.Airo.Kit` builds an app's project and runs its tests. `Projects/` turns a `.rproj` into an `.app`,
  `Simulation/` is the system on a disk of its own with nothing drawn, and `Testing/` the Lua the tests use. It may depend on
  everything but the kernel. `src/Rhodium.Airo` is `airo`, the command line over it, with System.CommandLine.
- `src/Rhodium.Roundhouse.Kit` is what Roundhouse knows and does, with no window. `Files/` is the open file, with its undo and saving,
  `Documents/` what each kind of file says, with Lua's, and `Interfaces/` an interface's, how it's drawn, and what it belongs to. `Projects/` is an app's files, what it is,
  making new ones, and what was open lately. `Testing/` runs its tests in both shells, and says what failed where. `Running/` is the computer's side of vdb, which pairs with Rhodium, runs the app there, and hears what it prints. `Designing/` is what can be changed and the text it makes, over `Xml/`, which
  edits a document without disturbing the rest, and `Strings/` the words its windows use. It may depend on everything but the kernel, whose font and picture readers it
  compiles itself, over Cosmos' package at the kernel's version. `src/Rhodium.Roundhouse` is its windows, with Avalonia: `Workbench` decides which there is, `Panes/` shows the kit's work, `TitleBars/` is the
  bar, `Menus/` the menus, `Look/` its colours and controls, and `Logging/` its log. Nothing refers to either.
- `tools/vdb` is `vdb`, the Swift command that sends apps to a running Rhodium, and lets an agent use them. `VdbKit` is the protocol,
  `VdbMcp` the Model Context Protocol server, and neither shares code with the C# side. `docs/vdb/conversations/` has what both sides' tests play back.
- `tools/roundhouse` makes Roundhouse's packages, with Velopack's `vpk`. It has the licences that go in them, so a new dependency of Roundhouse's is
  added there too.
- `rootfs/system/` is the system's own files, which every boot writes to `/mnt/system`: a Lua command in each file of
  `commands/`, the modules they share in `lib/`, the shared words in `strings/`, the pictures in
  `wallpaper/`, each with a copy at 128 by 96 in `small/`, `lock.uix`, which is the lock screen, and `init.lua`, which runs once before the prompt.
- `apps/<Name>.rproj/` is a built-in app: `App/` becomes its bundle's `Contents/`, and `Tests/` has its own tests, which
  `airo test` runs.
- `samples/<Name>.rproj/` is laid out the same, for an app that isn't built in. Sampler shows every control, so a change to one
  is looked at there, and Postcard has the whole screen. They're built in only when `RHODIUM_SAMPLES=1` is set.
- `tests/Rhodium.Common.Tests` covers `Rhodium.Common`, the XML and string tables, and `rootfs/system/`, and
  `tests/Rhodium.Desktop.Tests` the desktop and the documents. `tests/Rhodium.Airo.Tests` covers airo, with a sample project it
  writes itself, and runs the example in the guide to testing. `tests/Rhodium.Roundhouse.Tests` covers Roundhouse and its kit, with no display, and draws every
  interface there is.
- `src/Rhodium.slnx` lists every .NET project.
- `docs/` holds the documentation, and `docs/design/` the decisions made before something was built.
- `.agents/skills/` holds the guides to .NET, Cosmos, Swift, and Swift's documentation.

Each .NET project gets a folder of its own under `src/`, or `tests/` for tests, with namespaces that start with `Rhodium`.
List each one here in the change that adds it, with what it's for and what it may depend on.

### Bringing code over

- Bring what the code does, not every way it did it. Leave out support for old formats, workarounds nothing needs, and
  names that say Venture.
- Bring its tests with it, and run them. A part isn't over until it works here.
- Say in the commit message which VentureOS commit it came from, since its history stays there.
- VentureOS's code is in the public domain, so it can come across under Rhodium's licence. Its fonts, wallpapers, and
  other work from elsewhere keep their own.
- Don't copy `*.local` files. One of them can hold the keys a development build trusts.

## Build and test

```sh
dotnet test --project tests/Rhodium.Common.Tests   # all tests must pass
dotnet test --project tests/Rhodium.Desktop.Tests
dotnet test --project tests/Rhodium.Airo.Tests
dotnet test --project tests/Rhodium.Roundhouse.Tests
dotnet run --project src/Rhodium.Airo -- test apps/Calculator.rproj   # and the rest of apps/, each again with --shell taskbar
dotnet run --project src/Rhodium.Airo -- test samples/Sampler.rproj   # and samples/Postcard.rproj
(cd tools/vdb && swift test)                       # after a change to vdb on either side; needs Swift 6
cosmos check                                       # before building
cosmos build -a x64 -p src/Rhodium.Kernel          # and -a arm64; one at a time, as they share a folder
dotnet run --project src/Rhodium.Roundhouse -- <project or file>   # opens a window, so in a container for an agent
./run.sh                                           # builds and boots x64; --headless for serial only, --vdb to send it apps
```

- `RHODIUM_SAMPLES=1 ./run.sh` builds the samples in too: `desktop sampler`, or `desktop postcard`.
- `developer.local`, in the root, makes a build that trusts the computers in it. Never release one, and never commit the file.
- Lines the kernel writes to the serial port start with `[Rhodium]`, which tells them from Cosmos' own.
- GitInfo warns that it can't find a remote called `origin` until the repository has one.
- On a Mac, Cosmos 3.0.99's own ARM64 QEMU isn't signed, and macOS stops it as it starts. Homebrew's boots the image, with
  the options `cosmos run` prints.


- The build finishes with no new warnings, and every test passes. Passing tests don't prove the system works.
- Kernel code is checked by booting it in QEMU and reading the console or serial log. If you can't boot, say so.
- Both architectures keep building. Guard x64-only code, and note it.
- A new test fails without the change it covers.
- A test fails because something is broken, not because a label, a colour, or an app's layout was changed on purpose. The
  system's tests use samples of their own, and never open a built-in app. A built-in app has its own tests, beside it.
- Report the checks that ran, and anything important that couldn't be checked.

## C# and Cosmos

- Follow the `dotnet-guidelines` and `cosmos-gen3` skills in `.agents/skills`, and [.editorconfig](.editorconfig). Where
  they disagree with this file, this file wins.
- vdb is written in Swift, and follows `swift-guidelines` the same way.
- There's no JIT. Avoid reflection, `dynamic`, runtime code generation, and .NET APIs Cosmos doesn't implement. Prefer
  simple types, `Span<T>`, and explicit control flow.
- Cosmos' documentation follows its latest release. Check that an API exists in the pinned version before using it, and
  say so when you can't confirm it.
- Anything that doesn't need hardware, such as parsing, layout, and drawing, stays out of the kernel project and never
  refers to it, so it can be tested on an ordinary computer.
- Make an array of more than a few kilobytes with `LargeArray.Of`, and use it again rather than making another. Cosmos' `new` gives
  back `null` when it has no room in one piece, and writing to that stops the machine.
- Keep the kernel's entry point thin. A boot step or a subsystem is a type of its own.
- Prefer Lua for commands and apps, and C# for what has to control the kernel. A built-in command wins over a script of the
  same name.
- Give public and internal APIs `///` comments that say why, not what.

## Dependencies

Approved:

- Tony Bark's packages, such as CST.NET.
- Microsoft's packages, and xUnit and Stryker for tests.
- Cosmos, with its Lua package, and GitInfo for versions.
- For Roundhouse alone: Avalonia, with its headless package for tests, AvaloniaEdit with its TextMate add-on, NLog, and Velopack, which makes its packages.
- For vdb alone, which is written in Swift: swift-argument-parser, swift-log, swift-crypto, and GitVersion.

Anything else needs Tony Bark's approval. A package the kernel uses must work with Cosmos' compiler, and the kernel must
boot with it. A new dependency or a version bump is a change of its own, called out in the commit message.

## The desktop

- **Give each part of the session one owner.** Windows, menus, the keyboard, running apps, and notifications are separate
  parts. The session puts them together and decides none of their rules.
- **Orders go in and events come out.** Read input and update first, then draw. Drawing changes nothing.
- **One part decides who has the keyboard**, and everything else asks it. One key press does one thing.
- **Built-in apps are ordinary apps.** They use the API every app has. When one needs something the system won't let an
  app do, extend the API or give the job to the system, rather than checking for the app by name.
- **An app reports to one contract:** its interface, its menus, and what it does with events.
- **There's always a way out.** No app can cover the menu bar, hide the dock for good, or outlive being quit. Only the
  lock screen goes above them, and the system itself unlocks it.

## Interface

- [The guidelines](docs/hig/README.md) say how a window looks, behaves, and reads. These are the rules for building one.
- Write as much of a window as possible in `.uix`. Code owns what the format can't describe.
- Ask for roles, such as `secondaryText`, not colours. A new look has to reach every app without the app changing.
- Let a window fit what it says. Use stacks and wrapped text over fixed positions, so new words don't mean moving
  controls.
- **One thing leads.** A window has one heading, value, or button that's read first.
- **The accent marks state**: what's chosen, focused, or answers. Never rely on colour alone to say something.
- Text and controls stay readable on every accent, in light and dark. Tests hold them to it.
- A control can go in because a desktop is expected to have it, before an app asks. Finish what goes in: the spec, the
  reader, the drawing, and its tests change together, and Roundhouse with them.
- Every control works from the keyboard. Escape keeps things as they are, and Enter never deletes something or agrees to it
  unless the person chose that button.
- New text a person reads goes in the `.cst` tables, not in C#, Lua, or a `.uix` document. The command shell's messages
  stay in code, its Lua commands' included: the tables are on the disk, and the shell has to work without it. So do errors
  for developers and the kernel's log.

## The formats

The interface format, app bundles, and settings files are drafts until 1.0, so a breaking change is allowed. Update every
built-in app, tool, and document in the same change.

- Refuse a document that can't be read, and say what's wrong and where. Never show a guess.
- Give a new optional part a default that keeps older documents meaning what they did.
- Don't add a second way to say something that already has one.

## Golden Rules

### Design process

- **Iterate.** A first design or name is a draft. Rebuild clumsy parts as understanding improves.
- **Ask when a decision is open**, and explain the reasoning behind what you suggest. A request that starts a discussion
  ("discuss", "brainstorm", a question) gets an answer, not code.
- **Do one thing.** Give each program, function, type, command, or interface one clear purpose. Split separate jobs
  instead of growing an old one with unrelated options.
- **Make the pieces work together.** Prefer clear boundaries, simple inputs and outputs, and composition over monolithic
  machinery. Keep output free of extras, and don't require interaction when composition can work.
- **Start small and try it.** Build a prototype early, keep it portable and understandable, and rebuild the clumsy parts.
  Prefer reuse and plain formats over local efficiency or custom interfaces that trap the work.
- **Let real use shape it.** What an app or a person asks for comes first. A feature can also go in because a system like
  this is expected to have it. Try it in something real, and let that change it.
- **Keep it simple.** When approaches meet the same need, prefer the one with fewer parts, assumptions, and special cases.
  Don't mistake less code or a direct first version for simplicity: choose the shape that is easiest to understand,
  change, and get right. Keep complexity when a real requirement needs it, and don't add machinery for a feature
  nobody has decided on.
- **Say what you're unsure of**: assumptions, unchecked behaviour, and what needs testing.

### Separate concerns

When a design gets complicated, look for two jobs being done as one. Pull them apart into pieces that each decide one
thing, and build the whole by putting them together.

- **Give each decision one owner**, and have everything else ask it. Two places that both decide will disagree.
- **Split by what changes for different reasons.** What the system does, how it looks, what it's called, and how it's kept
  on disk each change on their own.
- **Keep what's for show apart from what counts.** A label, an icon, or a colour reads the system and never steers it.
- **Keep the rule apart from the means.** Whoever carries something out is told what to do, not which case it's in: a
  confirmation is handed what to do with the answer. The rule can then be tested with no screen.
- **Pass plain values across the line.** If one side has to know how the other works, the line is in the wrong place.
- **Add a piece before another case.** When a third kind joins a rule written for two, take the rule out first, and the
  new kind becomes one more value handed to it.
- **Split when there are two concerns, not to be tidy.** Something only ever changed, read, and tested with its neighbour
  belongs with it. A layer that only passes things along separates nothing.

### Never crash (outranks feature work)

Nothing runs underneath an operating system to catch it. An unhandled exception stops the machine and loses whatever was
open.

- **During boot**, a step is critical or optional. The system can't do its job without a critical one, so its failure stops
  the boot and says why. An optional one reports its failure, and the boot goes on. Say which a new step is.
- **After boot**, only the person using it may stop the system. A command that fails returns to the prompt, and an app that
  fails is closed without taking the desktop with it.
- Handle errors where they happen. Report a failure plainly, leave the file or the system as it was where possible, and
  keep running. Don't swallow one, substitute a silent default, or show success for a step that was skipped.
- Validate everything that crosses a boundary: what's typed, files, packets, documents, scripts, and what devices report.
  Check sizes before narrowing or slicing.
- Bound every loop and wait that depends on hardware, the network, or an app.
- Don't block the frame loop, and avoid allocating in it.
- A new kind of failure needs a focused test that triggers it.

### Reduce cognitive complexity

- Write code a reader can follow without holding too much in mind.
- Make the flow easy to follow: avoid deep nesting, hidden control flow, and compressed logic.
- Keep necessary complexity visible rather than hiding it behind indirection or shorter syntax.
- Refactor when the result is easier to understand in context, not merely shorter or different, and keep the behaviour.

### Voice

Trust the reader. Lead with the outcome or decision, explain only what matters, and stop. Use clear, direct language and
avoid padding.

- State what happened. Don't add a reason when the fact already says it.
- Give a remedy only when it isn't obvious and the reader needs it.
- Explain uncertainty and trade-offs when they affect a decision.
- Keep questions for decisions the reader must make.
- Don't make software or an agent talk about itself.
- Write in Canadian English: docs, comments, and everything a person reads. Names in code follow .NET, such as `Color`.

#### The system

How an agent writes text a person using Rhodium reads. Tony Bark and other developers write it however they like.

**The system** is the desktop, the command shell, Settings, alerts, and notifications. It reads like a well-made tool.

- Keep it tight: no padding, no remedies, and no advice.
- Never add advice, such as a tip, a tour, or a hint, on your own. Ask first, and say what someone would be stuck on without it.
- Say what the person can see happening, and add only the context they can't see. `Notes is already open` says why
  nothing new appeared, and stops there.
- Buttons, menu items, tabs, and window titles are in title case, as Apple and GNOME have it: `Start Over`, `Open File`.
  Labels, descriptions, and questions are in sentence case.
- Name a button for what it does, such as `Delete`, not `OK` or `Yes`.
- Say what a choice would lose, such as changes since the last save. That's context, not advice.
- Stay even, whatever the news. A crash is reported as plainly as a finished download, with no jokes, blame, or apologies.
- Name the app, the file, or what was typed, rather than describing it.

**An app** can have a voice of its own, and a game should. The built-in apps use the system's, and so does anything the
system says about an app. Treat an agent's lines in an app with a character of its own as placeholders, and leave the
character to its author.

### Credits

Document software in its own terms. Describe what it does and why it exists without repeatedly naming larger works that
inspired it.

- If another work is a meaningful inspiration, give it credit once, in a `Credits` section or the changelog.
- Credit directly derived code beside it, in a comment.
- Credit a comparison separately when it helps explain an edge case.

### Visual checks

Passing tests don't show that a screen works. Look at a graphical change in QEMU, or for Roundhouse, in the app.

If DistroBox, Docker, or Apple Container are available, run anything that opens a window within a container, on a display
number that's free, and never on the owner's desktop.

```sh
Xvfb :99 -screen 0 1280x1024x24 -nolisten tcp &
export DISPLAY=:99
```

If none of these are available, stop and say so.

## Versions and releases

`GitInfo.txt` holds the base version, and the last number counts the commits since it changed.

- **Before 1.0,** releases are `0.1`, `0.2`, and so on, with no feature bands. An agent can bump the minor version, such as
  `0.1` to `0.2`, in the first commit of a release the roadmap has planned.
- **From 1.0,** the last number uses feature bands, `1xx`, `2xx`, and so on. An agent can bump the minor version, such as `1.0`
  to `1.1`, when a phase requires it.
- **The major version** is Tony Bark's to bump.
- Say so in the commit message when the version changes.

For every release:

- Split a release into phases, usually three to five, each of which leaves the project working. Work that fits in one or
  two commits needs no phase.
- Name the release and phase at the end of a commit's subject, such as `(0.1, phase 1)`.
- A release ends working: its tests pass, and it has been booted. What didn't make it moves to another release, and the
  roadmap says which.
- Tony Bark decides what a release holds, what it's called, and when it ships.

## Keeping docs current

Describe only what works today. Plans belong in the roadmap and the designs.

- [docs/ROADMAP.md](docs/ROADMAP.md): tick what landed. Leave scope to Tony Bark.
- [docs/architecture.md](docs/architecture.md): a boot step, a boundary, where something is kept, or how parts depend on each
  other.
- [docs/known-issues.md](docs/known-issues.md): a problem that outlasts the work that found it, and one that's settled. It says how to write one.
- `docs/design/`: a design's status when it's built or changed.
- [README.md](README.md) when what a visitor would see or do changes.
- [docs/airo/](docs/airo/README.md): what airo's commands do, and what an app's tests can call.
- [docs/roundhouse/](docs/roundhouse/README.md): what someone new to Roundhouse does and sees. A test follows its first app, and draws its picture as it does the
  guidelines'.
- [docs/vdb/](docs/vdb/README.md): vdb's commands, and its protocol, along with both sides and the recorded conversations.
- This file when the layout or the rules change.

- [docs/hig/](docs/hig/README.md): the look, a control, or a rule about either. Tests hold its sizes and colours to the code. After a change to the look, draw
  its pictures again with `RHODIUM_RECORD=$PWD dotnet test --project tests/Rhodium.Roundhouse.Tests`, and look at them.
- [docs/interface/README.md](docs/interface/README.md): the format, and what Lua can do with a window, along with the reader and
  the drawing.

A changelog and a review checklist join this list with what they describe.

State breaking changes, new dependencies, and anything you couldn't check in the commit message. If you notice a risk
outside your task, report it rather than fixing it quietly, and suggest it for the known issues.

## Personal configuration

Keep personal preferences and machine-specific guidance in git-ignored `*.local` files or folders, such as
`AGENTS.local.md` or `stash.local/`, rather than here. Check for relevant local guidance before environment-specific
work.
