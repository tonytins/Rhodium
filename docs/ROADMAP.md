# Rhodium roadmap

> **Last updated:** 2026-12-27 · **Stage:** planning 0.1

What's done, what's next, and what's open. The reasons are in [the design](design/2026-12-27-rhodium-design.md).

## Releases

Releases ship when they work, not on a date. Until 1.0, only the latest is supported.

| Release | What it's for | Stage |
| --- | --- | --- |
| 0.1, Foundation | Boots to the command shell, with Lua, bundles, and processes | Being planned |
| 0.2, Desktop | `<Interface>`, stacks, and the look, with Files, Dock, Terminal, and Calculator. Roundhouse, airo, and vdb arrive on the new format | Next |
| 0.3, Controls | Checkboxes, popups, tabs, forms, scrolling pages, and the rest of the keyboard, each with an app that uses it | Later |
| 0.4, Shell screens | Apps that take the whole screen, the lock screen, and a desktop app that can be replaced | Later |
| 0.5, Apps and finish | The remaining apps, the tutorials, and a full check of the look | Later |

There's no desktop until 0.2, which is also the largest release. It gets a plan of its own before it starts.

## Next: 0.1, Foundation

Proposed phases, not yet started. Each leaves the project building, with its tests passing.

- [ ] Phase 1: Scaffolding. The solution, its projects and tests, versioning, and a kernel that boots and says its name.
- [ ] Phase 2: The kernel-free core. The command shell, Lua, bundles, processes, string tables, and the XML reader, with
  their tests.
- [ ] Phase 3: The kernel. Boot steps, storage, and the system's files, ending at a prompt that runs commands.
- [ ] Phase 4: Networking and finish. The network commands, an ARM64 build, and the architecture written down.

0.1 is done when a boot in QEMU reaches the prompt, a Lua command runs from it, and a failing command returns to it.

## Open

- [ ] **Release names.** They keep the train theme. 0.1's is Tony Bark's to pick.
- [ ] **What to call the Lua table.** `system` is proposed in place of `venture`, but a permission scope already has that
  name.
- [ ] **vdb's name.** It was VentureOS's debug tool, and the letters no longer stand for anything here.

## Risks

- **0.2 is large.** The format, the drawing, and three tools change together.
- **Cosmos is young.** Its APIs move between releases, and its documentation follows only the latest.
- **Real hardware is untried.** Everything so far has run in QEMU.
- **One person's evenings.** Nobody else reviews or tests it.
