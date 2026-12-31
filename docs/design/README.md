# Designs

Each design records what was decided before something was built, and why. Once it's built, the documentation says how it
works, and wins where the two differ.

| Design | For | Status |
| --- | --- | --- |
| [Rhodium](2026-12-27-rhodium-design.md) | The system as a whole: what comes from VentureOS, the interface format, the look, and the desktop | Agreed; the parts for 0.1 to 0.3 are built |
| [The 0.2 desktop](2026-12-29-desktop-design.md) | The order 0.2 is built in, which project holds what, and how each phase is checked | Built |
| [The 0.3 tools and settings](2026-12-29-tools-and-settings-design.md) | vdb and how it's encrypted, the rest of the controls, Settings, and Notes | Built |
| [The 0.4 shell screens](2026-12-30-shells-design.md) | Two shells, a desktop any app can have, what happens when part of it stops, and the lock screen | Built |
| [The 0.4 drawing](2026-12-30-drawing-design.md) | Drawing only what changed, and quicker shadows | Built |
| [The 0.5 Roundhouse](2026-12-31-roundhouse-design.md) | Designing interfaces and working on apps, the guidelines, and two connections to vdb | Agreed; phases 1 and 2 are built |

## Writing one

- Name it `YYYY-MM-DD-<topic>-design.md`, by the day it was written, and add it to the table.
- Start with its status: proposed, agreed, or built, and for which release.
- Cover why, the goals and non-goals, what was considered and chosen, how it works, the risks, and what's still open.
- Keep it to decisions. How the code works belongs in the code and the architecture.
- When it's built, update its status and point to where it's documented.
