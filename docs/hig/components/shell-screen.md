# Shell screen

One interface that has the whole screen, with no frame.

![A game's first screen, with Continue, New Game, and Quit](../pictures/shell-screen.png)

## When to use it

Use one for something that wants all of someone's attention, such as a game or a slide show. An app that takes the screen because it has a lot in it should be
a [window](window.md), so people can use something else beside it.

## Best practices

- **Lay it out from its edges,** or from the middle. Screens differ, and its room changes when the dock comes or goes.
- **Give it a way out of its own,** such as Quit on a game's first screen. The system's are always there too.
- **Choose its background,** and use `theme="dark"` with a dark one, so its controls go with it.
- **This is where an app can look like itself.** The controls still behave as they do everywhere.

## States and keyboard

- **The menu bar and the dock stay above it.** Nothing can cover them.
- **Alt+Tab** goes between it and the windows. Ctrl+M minimizes it, and Ctrl+W closes it.

## Sizes and colours

It's as big as the screen, and its controls go in the room between the system's bar and the dock. It has the window's body behind it unless it says otherwise.
