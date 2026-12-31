# Button

Something to do, now.

![Standard, alternate, default, checked, turned off, and with the keyboard](../pictures/buttons.png)

## When to use it

Use one for an action. For something that's on or off, use a [checkbox](checkbox.md). To choose one of two or three, join buttons in a row.

## Best practices

- **Name it for what it does,** in title case. It should make sense by itself.
- **Use one default button.** It's the one Enter presses, and it goes last in its row.
- **Don't make a button that loses something the default.**
- **Use the alternate face for a group set apart,** such as Calculator's operators, not to make one button quieter.
- **Make buttons in a row the same width** when they're answers to the same question.

| Follow | Avoid |
| --- | --- |
| `Export` | `OK` |
| One in the accent | Two in the accent |

## States and keyboard

- **Default** is on the accent while its window is in front, and standard behind.
- **Checked** is graphite.
- **Turned off** is flat, with quiet text.
- **Space or Enter** presses the one with the keyboard. It's pressed when the mouse comes up on it, so moving away first changes nothing.

## Sizes and colours

| Part | Pixels |
| --- | --- |
| Button | 27 |
| Control corners | 4 |

Its [faces](../foundations/colour.md#faces) are standard, alternate, checked, disabled, and the accent.
