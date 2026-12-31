# Text field

A line to type in.

![One with the keyboard, one with a placeholder, and one turned off](../pictures/text-fields.png)

## When to use it

Use one for a name, a number, or a few words. For more than a line, use a [text area](text-area.md). If there are only a few right answers, offer them in a
[popup](popup.md).

## Best practices

- **Name it beside it,** in a [form](../foundations/layout.md#forms). A placeholder goes once someone types, so it can't be the only name.
- **Use a placeholder for what will be used if it's left empty,** such as `Same as the name`, or for what to type, such as `Another colour`.
- **Make it as wide as what goes in it.**
- **Take what's clearly right in another form.** Refuse the rest [beside it](../patterns/problems.md), and keep what was typed.

## States and keyboard

- **With the keyboard,** it has a ring, even after a click.
- **Tab into it** selects everything, so typing replaces it.
- **Enter** presses the default button. **Escape** puts back what it said.
- **Turned off,** it's flat with quiet text. One that can be read but not changed can still be copied from.

## Sizes and colours

| Part | Pixels |
| --- | --- |
| Text field | 27 |
| Room at the sides of a field | 8 |

It's sunk in, with the field colours. Its placeholder is quiet text.
