# Notification

A card that says something happened, and goes.

![A notification under the bell](../pictures/notification.png)

## When to use it

Use one for something worth knowing that needs no answer, such as a finished copy. If it has to be seen, use an [alert](alert.md). If it's about the window
someone is looking at, say it in the window.

## Best practices

- **Say what finished or changed,** by name, in a line. Three lines show at most.
- **Send one for what someone asked for or is waiting on.** News they didn't ask for teaches them to ignore the rest.
- **Send one for the whole job,** not one for each file.

| Follow | Avoid |
| --- | --- |
| `Copied 30 pictures to Harbour.` | `Success! Your files are ready!` |
| One, when the copy is finished | One for every ten pictures |

## States and keyboard

- **It shows for 5 seconds,** and clicks go through it to what's behind.
- **It's kept in the history,** which the bell opens. The bell is filled in while there's something new.
- **While the history is open,** what arrives goes straight in.

## Sizes and colours

| Part | Pixels |
| --- | --- |
| Notification | 280 |
| Notification history | 300 |

It's a card, which is solid, so it can be read over anything. It shows the app's icon and name, and the time in `caption`.
