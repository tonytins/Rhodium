# Rhodium Human Interface Guidelines

How Rhodium looks, behaves, and speaks, and how to design something that belongs on it. They're for anyone who draws a window, writes an app, or works on the
system.

![A window in front of another, in light and dark](pictures/window.png)

With Rhodium, you can have your nostalgia cake, and eat it too. It has the bevels, pinstripes, and round buttons of an older desktop, and dark mode, any accent,
and text that's easy to read. The old details work because what's around them is quiet.

## Principles

When two disagree, the earlier one wins.

1. **Leave a way out.** Every window, screen, and mistake has one, and it works from the keyboard.
2. **Keep everything readable,** on every accent, in light and dark. Never say something by colour alone.
3. **Give a window one task.** News belongs in notifications, choices about the system in Settings, and help in the Help menu.
4. **Let one thing lead.** A heading, a value, a button, or the work itself is seen first.
5. **Use the accent for state.** It marks what's chosen, on, or focused, and the button that answers.
6. **Give room to content.** Windows are compact, and fit what they say.
7. **Keep each old detail in its one place.** Pinstripes, bevels, and glass each [explain something](foundations/colour.md#details).

Ask two questions of anything about to go in a window. Does its task need it? If not, it goes somewhere else, or nowhere. Does this detail explain something
here? If not, it's decoration.

## Foundations

| Page | Covers |
| --- | --- |
| [Colour](foundations/colour.md) | Surfaces, text, the accent, contrast, and what each detail means |
| [Type](foundations/type.md) | Fonts, and the four sizes |
| [Layout](foundations/layout.md) | Arranging a window, spacing, forms, and corners |
| [Icons](foundations/icons.md) | Icons and symbols, and when a word is better |
| [Motion](foundations/motion.md) | What moves, and what doesn't |
| [Writing](foundations/writing.md) | Labels, buttons, messages, and the names of things |
| [Accessibility](foundations/accessibility.md) | Reading, reaching, and working without a mouse |

## Patterns

| Page | Covers |
| --- | --- |
| [Choosing a kind of window](patterns/choosing-a-window.md) | Windows, alerts, notifications, drawers, status items, and shell screens |
| [Showing a lot](patterns/showing-a-lot.md) | Windows with several lists, panes, and tools |
| [Asking](patterns/asking.md) | When to ask, and how to put a question |
| [Undoing and saving](patterns/undoing-and-saving.md) | Keeping what someone made |
| [When something is wrong](patterns/problems.md) | Mistakes, failures, and what can't be used |
| [The keyboard](patterns/keyboard.md) | Focus, Enter, Escape, and shortcuts |

## Components

| Windows and parts of them | Controls | Showing things |
| --- | --- | --- |
| [Window](components/window.md) | [Button](components/button.md) | [List](components/list.md) |
| [Alert](components/alert.md) | [Checkbox](components/checkbox.md) | [Grid](components/grid.md) |
| [Notification](components/notification.md) | [Popup](components/popup.md) | [Readout](components/readout.md) |
| [Drawer](components/drawer.md) | [Swatches](components/swatches.md) | [Progress bar](components/progress-bar.md) |
| [Status item](components/status-item.md) | [Slider](components/slider.md) | [Region](components/region.md) |
| [Shell screen](components/shell-screen.md) | [Text field](components/text-field.md) | [Scroll bar](components/scroll-bar.md) |
| [Menu](components/menu.md) | [Text area](components/text-area.md) | |
| [Toolbar](components/toolbar.md) | | |
| [Sidebar](components/sidebar.md) | | |
| [Tabs](components/tabs.md) | | |
| [Box](components/box.md) | | |

## Roundhouse

Roundhouse wears Rhodium's look on macOS, Linux, and Windows. [Its own rules](roundhouse.md) are for it alone.

## Before a window is done

- Say what it's for in one sentence, and take out what isn't in that sentence.
- Look at it in light, in dark, with the yellow accent, behind another window, and in both [shells](patterns/choosing-a-window.md#both-shells).
- Use it without the mouse.
- Try it empty, with far too much in it, and with the longest name.
- Do its common task ten times in a row.

## Using and changing these

[The interface format](../interface/README.md) says how to write what's described here. Every picture was drawn by Rhodium's own code, from the document of
the same name in [`pictures/`](pictures/). Where a picture has two halves, they're light and dark.

A rule, the code, and the tests change together. Tests hold the colours and sizes here to the code. To draw the pictures again after changing the look:

```sh
RHODIUM_RECORD=$PWD dotnet test --project tests/Rhodium.Roundhouse.Tests
```

The text and pictures of these guidelines are in the public domain under [CC0](https://creativecommons.org/publicdomain/zero/1.0/), but for the wallpaper that
shows behind some of them.
