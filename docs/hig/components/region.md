# Region

A part of a window that an app draws in.

![A chart](../pictures/regions.png)

## When to use it

Use one for a chart, a board, or a drawing, which no control can show. Don't draw a control in one. It wouldn't have the keyboard, the look, or what people
expect of it.

## Best practices

- **Use the system's roles for colours and sizes,** so it follows the theme.
- **Draw it again when it's resized.** It's told its new size.
- **Say what matters in words too.** A chart with no numbers can't be read by everyone.
- **Give everything the mouse can do in it** a button or a menu item as well.

## States and keyboard

It hears the mouse and not the keyboard. Whatever states it has are the app's to draw.

## Sizes and colours

It's on the pane colour with an edge, or with neither. An app chooses its height.
