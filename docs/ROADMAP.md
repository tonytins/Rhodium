# Rhodium roadmap

> **Last updated:** 2026-12-31 · **Stage:** 0.1 to 0.4 are built, not released, and 0.5 is under way

What's done, what's next, and what's open. The reasons are in [the design](design/2026-12-27-rhodium-design.md).

## Releases

Releases ship when they work, not on a date. Until 1.0, only the latest is supported. Each has a plain name here and a
code name after a nebula. 0.1 is Orion, 0.2 is Carina, 0.3 is Lyra, and
0.4 is Vela.

| Release | What it's for | Stage |
| --- | --- | --- |
| 0.1, Groundwork | Boots to the command shell, with Lua, bundles, and processes | Built, not released |
| 0.2, Desktop | `<Interface>`, stacks, and the look, with Files, Dock, Terminal, and Calculator, and airo to test them | Built, not released |
| 0.3, Tools and settings | vdb, to send apps to a running system and let an agent use them, the rest of the controls, Settings, and Notes | Built, not released |
| 0.4, Shell screens | A choice of two shells, a desktop with icons that any app can have, apps that take the whole screen, the lock screen, and quicker drawing | Built, not released |
| 0.5, Roundhouse | Designing interfaces and working on apps, and a full check of the look | Under way |
| 0.6, Apps | TextEdit, System Monitor, and the tutorials | Later |
| 0.7, Disk | A disk that outlasts a restart | Later |

## Under way: 0.5, Roundhouse

[Its plan](design/2026-12-31-roundhouse-design.md) says what each phase holds.

- [x] Phase 1: The guidelines and mockups. How Rhodium looks and behaves, drafted, with every window tried.
- [x] Phase 2: The canvas. Opening an interface, seeing it as Rhodium draws it, and changing its text.
- [x] Phase 3: The designer. Adding, placing, and changing what's in an interface by hand.
- [ ] Phase 4: Projects. Making an app, testing it, and running it on Rhodium.
- [ ] Phase 5: The finish. The Human Interface Guidelines, the look checked against them, and packages.

## Built: 0.4, Shell screens

[The plan for the shells](design/2026-12-30-shells-design.md) says what the first four phases held, and [the one for drawing](design/2026-12-30-drawing-design.md)
what the last two did.

- [x] Phase 1: Shell screens. `<Shell>`, for an app that takes the whole screen, with a sample.
- [x] Phase 2: The desktop, and the way out. Files' icons, another app for the desktop, and Running Apps.
- [x] Phase 3: Taskbar. The second shell, with menus in windows, and choosing one in Settings.
- [x] Phase 4: The lock screen, and the finish. `lock`, contrast in both shells, and an hour of switching and crashing.
- [x] Phase 5: Tiles. Drawing only the parts of the screen that changed.
- [x] Phase 6: Shadows. Working out how one fades once rather than in every frame, and skipping what its own window covers.

## Built: 0.3, Tools and settings

[Its plan](design/2026-12-29-tools-and-settings-design.md) says what each phase held.

- [x] Phase 1: Sending apps. Pairing, an encrypted connection, and vdb's `install` and `launch`.
- [x] Phase 2: Agents. vdb's MCP server, which reads windows, uses their controls, and takes pictures.
- [x] Phase 3: Choices. Checkboxes, popups, forms, and swatches, with Settings.
- [x] Phase 4: Longer windows. Scrolling pages and tabs, with Notes.
- [x] Phase 5: Finish. Contrast, long runs, and the documentation.

## Built: 0.2, Desktop

[Its plan](design/2026-12-29-desktop-design.md) says what each phase held.

- [x] Phase 1: One window. The interface format's first elements, the look, and Calculator, opened by `desktop`.
- [x] Phase 2: The session. Many windows, the keyboard, menus, and apps that come and go.
- [x] Phase 3: airo. Building and testing apps on an ordinary computer.
- [x] Phase 4: The controls. Fields, lists, icons, toolbars, sidebars, sliders, and what apps draw themselves.
- [x] Phase 5: Files. Browsing folders, opening apps, and renaming, deleting, and making things.
- [x] Phase 6: Terminal. The command shell in a window.
- [x] Phase 7: Dock, notifications, wallpaper, and the finish.

## Built: 0.1, Groundwork

- [x] Phase 1: Scaffolding. The solution, its projects and tests, versioning, and a kernel that boots and says its name.
- [x] Phase 2: The kernel-free core. The command shell, Lua, bundles, processes, string tables, and the XML reader, with
  their tests.
- [x] Phase 3: The kernel. Boot steps, storage, and the system's files, ending at a prompt that runs commands.
- [x] Phase 4: Networking and finish. The network commands, an ARM64 build, and the architecture written down. It ends
  by handing the work over to sessions in this repository.

0.1 is done when a boot in QEMU reaches the prompt, a Lua command runs from it, and a failing command returns to it.

## Open

- [ ] **vdb's name.** It was VentureOS's debug tool, and the letters no longer stand for anything here. It stays vdb for now.

## Risks

These are the plan's. What's wrong with the system itself is in [the known issues](known-issues.md).

- **No projects until 0.5 is done.** Roundhouse designs an interface that's there already. Making an app, and testing and running it, is still airo's and vdb's.
- **Nothing outlasts a restart** until 0.7, settings and notes included.
- **Cosmos is young.** Its APIs move between releases, and its documentation follows only the latest.
- **One person's evenings.** Nobody else reviews or tests it.
