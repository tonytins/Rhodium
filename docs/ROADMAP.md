# Rhodium roadmap

> **Last updated:** 2026-12-29 · **Stage:** 0.1 and 0.2 are built, not released

What's done, what's next, and what's open. The reasons are in [the design](design/2026-12-27-rhodium-design.md).

## Releases

Releases ship when they work, not on a date. Until 1.0, only the latest is supported. Each has a plain name here and a
code name after a nebula. 0.1 is Orion, and 0.2 is Carina.

| Release | What it's for | Stage |
| --- | --- | --- |
| 0.1, Groundwork | Boots to the command shell, with Lua, bundles, and processes | Built, not released |
| 0.2, Desktop | `<Interface>`, stacks, and the look, with Files, Dock, Terminal, and Calculator, and airo to test them | Built, not released |
| 0.3, Tools | Roundhouse, to design interfaces and work on apps, and vdb, to send them to a running system | Later |
| 0.4, Controls | Checkboxes, popups, tabs, forms, scrolling pages, and the rest of the keyboard | Later |
| 0.5, Shell screens | Apps that take the whole screen, the lock screen, and a desktop app that can be replaced | Later |
| 0.6, Apps and finish | The remaining apps, the tutorials, and a full check of the look | Later |

0.2 is the largest release. [Its plan](design/2026-12-29-desktop-design.md) says what each phase holds.

## Now: 0.2, Desktop

Each phase leaves the project building, with its tests passing.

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

- [ ] **vdb's name.** It was VentureOS's debug tool, and the letters no longer stand for anything here.

## Risks

- **0.2 is large.** The format, the drawing, and the session arrive together.
- **No designer in 0.2.** Its interfaces are written by hand until Roundhouse arrives in 0.3.
- **Cosmos is young.** Its APIs move between releases, and its documentation follows only the latest.
- **Real hardware is untried.** Everything so far has run in QEMU.
- **One person's evenings.** Nobody else reviews or tests it.
