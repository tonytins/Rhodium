# Alert

A question or a fact that has to be dealt with before going on.

![An alert that asks before deleting a folder](../pictures/alert.png)

## When to use it

Use one when the app can't go on without an answer. For news use a [notification](notification.md), and for a problem with a field, words beside it. An alert
stops everything else in its app, so each one that wasn't needed makes the next easier to ignore. [Asking](../patterns/asking.md) says when a question is
worth it.

## Best practices

- **Put the question in the title,** and what it would lose in the text.
- **Name each button for what it does.** `OK` is only for an alert with nothing to choose.
- **Use two buttons.** Three is the most, and a longer choice needs a window.
- **Put the default last,** and make it the one that keeps things when another would lose something.

| Follow | Avoid |
| --- | --- |
| `Delete` `Cancel` | `Yes` `No` |
| **Delete Photos?** | **Are you sure?** |

## States and keyboard

- **Its app's other windows wait** until it's answered. Other apps don't.
- **Enter** presses the last button. **Escape,** or closing it, presses the one that leaves things as they are.
- **With a field,** the field has the keyboard, with everything in it selected.

## Sizes and colours

| Part | Pixels |
| --- | --- |
| Alert | 340 |
| Room around an alert | 16 |
| Narrowest button in an alert | 76 |

The title is the `title` size, and the text is `body`. It has a close button and no minimize.
