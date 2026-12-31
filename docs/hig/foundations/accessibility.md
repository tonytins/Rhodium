# Accessibility

What helps someone who can't see, hear, or move easily helps everyone some of the time. These are part of a design from the start, since they're hard to add
at the end.

## Seeing

- **Keep to the system's colours by role,** which reach [the contrast](colour.md#contrast) text needs on every accent. If a colour has to be exact, check it,
  and give its `dark` twin.
- **Say it without colour.** Look at a window in greyscale. If something has gone missing, it needs a word or a mark.
- **Don't write smaller than `caption`.**

## Reaching

- **Make everything work [from the keyboard](../patterns/keyboard.md).** A region hears only the mouse, so give what it does a button or a menu as well.
- **Let a click count over a whole row,** its label included.
- **Don't ask for speed or a steady hand.** A double click always has another way, such as Enter, and what can be dragged can be moved with the arrows.

## Understanding

- **Keep things where they are.** What can't be used is [turned off in place](../patterns/problems.md#what-cant-be-used), and doesn't disappear.
- **Leave messages up until they've been read.** A [notification](../components/notification.md) goes, but stays in the history. If it has to be seen, use an
  [alert](../components/alert.md).
- **Turn off what distracts.** Pinstripes, transparency, and motion each have a checkbox in Settings.

## What there isn't yet

Rhodium has no screen reader, and text can't be made larger across the system.
