# Popup

One choice of several, that shows only what's chosen until it's opened.

![One closed, and one open below it](../pictures/popups.png)

## When to use it

Use one for up to a dozen or so choices where a [list](list.md) would take too much room. For two or three, joined buttons show them all. For a colour, use
[swatches](swatches.md). For on or off, use a [checkbox](checkbox.md).

## Best practices

- **Start with the usual choice.** One is always chosen.
- **Order choices as people think of them:** by size, by date, or by name.
- **Don't use one for commands.** Nothing should happen but the choice.
- **Make it as wide as its longest choice.**

## States and keyboard

- **Open,** the chosen one is over the button, with a check mark.
- **Space, Up, or Down** opens it. The arrows and letters move, Enter or Space chooses, and Escape changes nothing.
- **It shows up to 16** at a time, then scrolls.
- **With the mouse,** it can be clicked twice, or held, dragged, and let go.

## Sizes and colours

| Part | Pixels |
| --- | --- |
| Popup | 27 |
| Row in a menu | 22 |

Closed, it's a standard button with arrows at its right. Open, it's a [menu](menu.md).
