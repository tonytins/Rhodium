# Rhodium's interface format

An interface is an XML file ending in `.uix`: one window's size, menus, styles, and controls. The system lays it out and draws it,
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
- It holds exactly one `<Window>`, any number of `<Style>`s and `<String>`s, up to 8 `<Menu>`s, and what goes in the window,
  in any order.
- Only a stack or a menu holds other elements. Text goes in attributes, never between tags.
- Elements are drawn in the order they're written, with later ones on top.
- Names are unique, menu items' included. Styles and strings each have a set of their own.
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
| `resizable` | No | `true` lets it be resized, from its bottom right corner. That corner, 16 pixels each way, belongs to the window |
| `minWidth`, `minHeight` | No | The smallest it can be made. Left out, it can only grow |

The title comes from the code that opens it, or is the app's name.

## Where things go

An element directly in `<Interface>` has a place of its own, measured from the edges of the window's content:

| Attribute | Value |
| --- | --- |
| `x`, `right` | How far it is from the left edge, and from the right |
| `y`, `bottom` | How far it is from the top edge, and from the bottom |
| `width` | How wide it is |
| `height` | How tall it is. Left out, it's as tall as it needs. A stack can't have one |

- **Across, it needs two** of `x`, `right`, and `width`. With `x` and `right`, it stretches as the window is resized. With
  `right` and `width`, it keeps to the right edge.
- **Down, it needs `y` or `bottom`.** With both, it stretches, so it can't have a `height`, and it can't be a stack.
- A distance can be negative.

In a stack, all four distances refuse the document, since the stack places it, and `width` is optional.

### `<VStack>` and `<HStack>`

A `<VStack>` places what it holds down the page, and an `<HStack>` places it across. Either can hold any element but
`<Window>`, `<Menu>`, `<Style>`, and `<String>`, other stacks included.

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
| `string` | The name of a [string](#string), in place of `text` |
| `style` | The name of a [style](#style) |
| `alignment` | `left`, the default, `center`, or `right` |
| `overflow` | What happens to a line that's too long: `wrap` carries on below, and `shorten` ends it with an ellipsis. Left out, it runs past the edge, and is cut off only by the window |

Text wraps between words. A word wider than the whole line is broken.

## `<Button>`

| Attribute | Value |
| --- | --- |
| `name` | Required. What code hears when it's pressed |
| `text`, or `string` | Its label, shortened if it doesn't fit |
| `style` | The name of a [style](#style) |
| `tone` | `alternate` sets it apart from the rest. `standard` is the default |
| `default` | `true` on the button that answers. It takes the accent, and Enter presses it. A document can have one |
| `keys` | The keys that press it, with spaces between: characters, or `Escape`, `Backspace`, or `Delete`. Capitals don't matter. Two buttons can't share one |

A button is 27 pixels tall unless it says otherwise. Code can turn it off, or check it, so it looks like it's on.

It's pressed by letting go of the mouse on it. Letting go anywhere else changes nothing.

**From the keyboard,** Tab and Shift+Tab move between the buttons, and Space or Enter presses the one they're on. Otherwise,
Enter presses the default. Typing one of the `keys`, or clicking, takes the keyboard off the button Tab was on, so Enter
answers again. Keys held with Ctrl or Alt never reach a button.

## `<Menu>`

A menu in the menu bar, which shows the menus of the window in front.

```xml
<Menu role="file">
  <MenuItem name="new" title="New Window" shortcut="Ctrl+N"/>
</Menu>
<Menu title="Shapes">
  <MenuItem name="circle" title="Circle"/>
  <MenuSeparator/>
  <Menu title="With Corners">
    <MenuItem name="square" title="Square"/>
  </Menu>
</Menu>
```

| Attribute | On | Value |
| --- | --- | --- |
| `role` | `<Menu>`, in the bar only | `file`, `edit`, `view`, or `help`. It adds to that standard menu, and there can be one of each |
| `title`, or `string` | Both | Required, unless a menu has a `role`, which gives it one |
| `name` | Both | Required on a `<MenuItem>`: what code hears when it's chosen. On a submenu, it lets code turn it off |
| `shortcut` | `<MenuItem>` | Keys that choose it, such as `Ctrl+N` or `Ctrl+Shift+4`: Ctrl, Alt, or both, with Shift or not, then a letter or a digit. Two items can't share one, and `Ctrl+W`, `Ctrl+Q`, and `Ctrl+Shift+Q` are the system's |

- A menu holds from 1 to 30 items, separators, and submenus. A `<MenuSeparator>` has no attributes.
- **The order in the bar** is the system's menu, the app's, File, Edit, View, the app's others as they're written, then Help.
- **The system adds** the app's own menu, with About and Quit, and Close Window at the end of File.

**From the keyboard,** F10 opens the menu bar. The arrows move, Enter or Space chooses, a letter goes to the next item that
starts with it, and Escape closes one menu at a time.

## `<String>`

Words kept in a table, a `.cst` file, apart from the document. Name one with `string="…"` in place of `text` or `title`. An
element can't have both.

```xml
<String name="save" table="100" key="save"/>
```

| Attribute | Value |
| --- | --- |
| `name` | Required. What the document calls it |
| `table` | Required. The table's number, which starts its file's name: `_1_main.cst` is table 1. An app's own, in `Contents/Resources`, are below 100, and the system's are 100 and up |
| `key` | Required. Which of the table's words it is |

Words that aren't there show as the table and key, such as `1:greeting`, and are reported. They don't refuse the document.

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
| `window:on(name, function)` | Calls the function when the button is pressed or the menu item is chosen, with a table whose `name` is its name. Each has one, so a second replaces the first |
| `window:text(name)` | What an element says |
| `window:setText(name, text)` | Changes it |
| `window:setChecked(name, on)` | Checks a button or a menu item, or doesn't |
| `window:setDisabled(name, off)` | Turns a button, a menu item, or a submenu off with `true` |
| `window:close()` | Closes it. Doing it twice is harmless |

An alert asks or tells something, and the app's windows wait until it's answered. Other apps don't.

```lua
foundation.ui.alert({
  title = "Delete Notes?",
  text = "It can't be undone.",
  buttons = { "Delete", "Cancel" },
  cancel = 2,
}, function(button)
  if button == 1 then delete() end
end)
```

- `title` is required. `buttons` holds up to 3, and is OK alone when it's left out.
- **Enter presses the last button.** When another would lose something, make the last the one that keeps it.
- **`cancel`** is the number of the button that Escape, and closing the alert, press. It's required with more than one button.
- The function is optional, and gets the number of the button. It isn't called if the app quits first.
- The script carries on while the alert is open.
- An app can have 100 windows open, alerts included.

- A name that isn't in the document, or a document that's refused, is an error where it's used.
- A function has 5 seconds to finish, since the desktop waits for it. One that fails is reported, and three failures within
  a minute close the app.
- When an app's last window closes, the app ends.

## Credits

It started from [Hudini](https://github.com/tonytins/Hudini)'s UIScript Extended, at commit `a16839a`, and they've been
separate since. The root, the `readout` style, `keys`, and `right` and `bottom` are
Rhodium's.
