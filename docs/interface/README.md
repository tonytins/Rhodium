# Rhodium's interface format

An interface is an XML file ending in `.uix`: one window's size, styles, and controls. The system lays it out and draws it,
and the app's code says what it does. The document never says what's behind a button, and the code never says where one is.

This is the spec, and it covers what Rhodium reads today. It's a draft until 1.0, so it can change with no way to open older
documents. The text is in the public domain under [CC0](https://creativecommons.org/publicdomain/zero/1.0/), so anyone can
write a reader for it.

```xml
<?xml version="1.0" encoding="UTF-8"?>
<!-- Counts sheep. -->
<Interface version="1">
  <Window width="200" height="82"/>

  <VStack x="14" y="12" width="172">
    <Text name="count" text="No sheep yet" style="heading"/>
    <HStack>
      <Button name="reset" text="Start Over"/>
      <Button name="add" text="Add" default="true"/>
    </HStack>
  </VStack>
</Interface>
```

## The document

- It's UTF-8, and well-formed XML with no `DOCTYPE`. The five standard entities, such as `&lt;`, work.
- The root is `<Interface>`. Its `version` is `1`, and stays there while the format is a draft. A newer version is refused.
- It holds exactly one `<Window>`, any number of `<Style>`s, and what goes in the window, in any order.
- Only a stack holds other elements. Text goes in attributes, never between tags.
- Elements are drawn in the order they're written, with later ones on top.
- Names are unique, apart from styles', which have a set of their own.
- Sizes and positions are whole pixels, up to 16384.

**What a reader does with something it doesn't know:**

- **An element** refuses the document, since leaving out a control could leave someone stuck.
- **An attribute** is skipped, and reported to whoever wrote the document.
- **A value** it can't use, such as a colour it can't read, refuses the document.

A refusal gives the line and the reason. A reader never shows part of a document, or a guess.

## `<Window>`

| Attribute | Required | Value |
| --- | --- | --- |
| `width`, `height` | Yes | The size of what's inside it, without the title bar. At least 1 |

The title comes from the code that opens it, or is the app's name.

## Where things go

An element directly in `<Interface>` has a place of its own, from the top left of the window's content:

| Attribute | Required | Value |
| --- | --- | --- |
| `x`, `y` | Yes | Its top left corner. It can be negative |
| `width` | Yes | How wide it is |
| `height` | No | How tall it is. Left out, it's as tall as it needs. A stack can't have one |

In a stack, `x` and `y` refuse the document, since the stack places it, and `width` is optional.

### `<VStack>` and `<HStack>`

A `<VStack>` places what it holds down the page, and an `<HStack>` places it across. Either can hold any element but
`<Window>` and `<Style>`, other stacks included.

| Attribute | Value |
| --- | --- |
| `spacing` | The room between things. `8` unless it's given |
| `align` | `<HStack>` only. Where things shorter than the tallest go: `top`, the default, `center`, or `bottom` |

- **Widths come from the outside in.** In a `<VStack>`, something without a `width` is as wide as the stack. In an
  `<HStack>`, those without one share what's left equally, and pixels that don't divide go to the first ones.
- **Heights come from the inside out.** A stack is as tall as what it holds.
- **An empty stack is a gap** that takes up its share of a row.

When code changes text so that it takes more lines, whatever is below it in the stack moves down. The window doesn't grow.

## `<Text>` and `<FormattedText>`

Words. A `<FormattedText>` also has a background and an edge, for a value that's shown rather than typed. Its text has room
at the sides, and sits halfway down.

| Attribute | Value |
| --- | --- |
| `name` | What code calls it. Only needed if code changes it |
| `text` | What it says. `&#10;` starts a new line |
| `style` | The name of a [style](#style) |
| `alignment` | `left`, the default, `center`, or `right` |
| `overflow` | What happens to a line that's too long: `wrap` carries on below, and `shorten` ends it with an ellipsis. Left out, it runs past the edge, and is cut off only by the window |

Text wraps between words. A word wider than the whole line is broken.

## `<Button>`

| Attribute | Value |
| --- | --- |
| `name` | Required. What code hears when it's pressed |
| `text` | Its label, shortened if it doesn't fit |
| `style` | The name of a [style](#style) |
| `tone` | `alternate` sets it apart from the rest. `standard` is the default |
| `default` | `true` on the button that answers. It takes the accent, and Enter presses it. A document can have one |
| `keys` | The keys that press it, with spaces between: characters, or `Escape`, `Backspace`, or `Delete`. Capitals don't matter. Two buttons can't share one |

A button is 27 pixels tall unless it says otherwise. Code can turn it off, or check it, so it looks like it's on.

It's pressed by letting go of the mouse on it. Letting go anywhere else changes nothing.

**From the keyboard,** Tab and Shift+Tab move between the buttons, and Space or Enter presses the one they're on. Otherwise,
Enter presses the default. Typing one of the `keys`, or clicking, takes the keyboard off the button Tab was on, so Enter
answers again. Keys held with Ctrl or Alt never reach a button.

## `<Style>`

How the elements that name it look. A style can come after what uses it.

| Attribute | Value |
| --- | --- |
| `name` | Required |
| `textColor`, `backgroundColor`, `borderColor` | A role, or an exact colour |
| `darkTextColor`, `darkBackgroundColor`, `darkBorderColor` | The same, used in their place in dark |
| `fontSize` | A role, or a number of pixels from 1 to 200 |

A `<Text>` uses only a style's text. Whatever a style leaves out is the system's to choose.

**Colours by role** follow the theme and the accent, so a document that uses them works in light and dark: `text`,
`secondaryText`, `disabledText`, `highlightedText`, `accent`, `panel`, `inputBackground`, `border`, `selection`, `good`, and
`warning`. `highlightedText` is the one that reads on `accent`.

**An exact colour** is `#RRGGBB`, or `#RRGGBBAA` with how opaque it is, and stays exact. Give its `dark…` twin too, or it's the
same in both.

**Sizes by role** are `caption`, 11, `body`, 13, `title`, 17, and `largeTitle`, 22.

**Ready-made styles** need no `<Style>`:

| Style | For |
| --- | --- |
| `heading` | What a window or a part of it is about |
| `value` | A number or a word that matters |
| `dim` | What explains or qualifies something else |
| `primary` | On the accent, as the default button is |
| `good`, `warning` | How something is going. Say so in words too |
| `readout` | A display, such as a calculator's |

A document's own style with one of these names changes what it sets and keeps the rest.

## From Lua

An app's documents go in `Contents/Resources`.

```lua
local window = foundation.ui.open("main.uix", { title = "Sheep" })
local count = 0

window:on("add", function(event)
  count = count + 1
  window:setText("count", count .. " sheep")
end)
```

| Function | What it does |
| --- | --- |
| `foundation.ui.open(path, options)` | Opens a window. `options.title` is its title |
| `window:on(name, function)` | Calls the function when the button is pressed, with a table whose `name` is the button's. A button has one, so a second replaces the first |
| `window:text(name)` | What an element says |
| `window:setText(name, text)` | Changes it |
| `window:setChecked(name, on)` | Checks a button, or doesn't |
| `window:setDisabled(name, off)` | Turns a button off with `true` |
| `window:close()` | Closes it. Doing it twice is harmless |

- A name that isn't in the document, or a document that's refused, is an error where it's used.
- A function has 5 seconds to finish, since the desktop waits for it. One that fails is reported, and three failures within
  a minute close the app.
- When an app's last window closes, the app ends.

## Credits

It started from [Hudini](https://github.com/tonytins/Hudini)'s UIScript Extended, at commit `a16839a`, and they've been
separate since. The root, the `readout` style, and `keys` are Rhodium's.
