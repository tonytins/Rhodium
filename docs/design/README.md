# Designs

Each design records what was decided before something was built, and why. Once it's built, the documentation says how it
works, and wins where the two differ.

| Design | For | Status |
| --- | --- | --- |
| [Rhodium](2026-12-27-rhodium-design.md) | The system as a whole: what comes from VentureOS, the interface format, the look, and the desktop | Agreed; 0.1's part is built |
| [The 0.2 desktop](2026-12-29-desktop-design.md) | The order 0.2 is built in, which project holds what, and how each phase is checked | Agreed; phases 1 to 5 of 7 are built |

## Writing one

- Name it `YYYY-MM-DD-<topic>-design.md`, by the day it was written, and add it to the table.
- Start with its status: proposed, agreed, or built, and for which release.
- Cover why, the goals and non-goals, what was considered and chosen, how it works, the risks, and what's still open.
- Keep it to decisions. How the code works belongs in the code and the architecture.
- When it's built, update its status and point to where it's documented.
