# Rhodium roadmap

> **Last updated:** 2026-12-29 · **Stage:** 0.1 and 0.2 are built, not released

What's done, what's next, and what's open. The reasons are in [the design](design/2026-12-27-rhodium-design.md).

## Releases

Releases ship when they work, not on a date. Until 1.0, only the latest is supported. Each has a plain name here and a
code name after a nebula. 0.1 is Orion, 0.2 is Carina, and 0.3 is Lyra.

| Release | What it's for | Stage |
| --- | --- | --- |
| 0.1, Groundwork | Boots to the command shell, with Lua, bundles, and processes | Built, not released |
| 0.2, Desktop | `<Interface>`, stacks, and the look, with Files, Dock, Terminal, and Calculator, and airo to test them | Built, not released |
| 0.3, Tools and settings | vdb, to send apps to a running system and let an agent use them, the rest of the controls, Settings, and Notes | Next |
| 0.4, Shell screens | Apps that take the whole screen, the lock screen, and a desktop app that can be replaced | Later |
| 0.5, Disk and apps | A disk that outlasts a restart, TextEdit, System Monitor, and the tutorials | Later |
| 0.6, Roundhouse | Designing interfaces and working on apps, and a full check of the look | Later |

## Next: 0.3, Tools and settings

Each phase leaves the project building, with its tests passing. [The plan](design/2026-12-29-tools-and-settings-design.md) says what
each one holds.

- [ ] Phase 1: Sending apps. Pairing, an encrypted connection, and vdb's `install` and `launch`.
- [ ] Phase 2: Agents. vdb's MCP server, which reads windows, uses their controls, and takes pictures.
- [ ] Phase 3: Choices. Checkboxes, popups, forms, and swatches, with Settings.
- [ ] Phase 4: Longer windows. Scrolling pages and tabs, with Notes.
- [ ] Phase 5: Finish. Contrast, long runs, and the documentation.

0.3 is done when an agent can send an app to a running Rhodium, use it, and see the result, and someone can change the look in
Settings and write a note.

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
- [ ] **Roundhouse's simulator.** VentureOS's was a copy of the desktop. It may do without one, and run apps on a real Rhodium
  through vdb.

## Risks

- **vdb's cryptography is written by hand,** from published standards. Nobody else has reviewed it.
- **The network is slow on x64.** A test managed about 80 KB a second and held up the desktop. The cause isn't known yet.
- **No designer until 0.6.** Interfaces are written by hand until Roundhouse arrives.
- **Nothing outlasts a restart** until 0.5, settings and notes included.
- **Cosmos is young.** Its APIs move between releases, and its documentation follows only the latest.
- **Real hardware is untried.** Everything so far has run in QEMU.
- **One person's evenings.** Nobody else reviews or tests it.
