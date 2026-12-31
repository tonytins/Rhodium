# Rhodium's interface format

An interface is an XML file ending in `.uix`: one window's size, menus, styles, and controls, or those of a drawer or the whole screen. The system lays it out and draws it,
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
- It's for one thing: a `<Window>`, or a [`<Panel>`](#panel-and-shelf), a [`<Drawer>`](#drawer), a
  [`<Shell>`](#shell), or a [`<StatusItem>`](#statusitem) in its place. With a window goes up to one `<Toolbar>` and one `<Sidebar>`, any number of `<Style>`s, `<String>`s, and `<Pane>`s, up to 8 `<Menu>`s, and what goes in it, in any order.
- Only stacks, forms, scrolls, tabs, toolbars, sidebars, panes, lists, grids, popups, swatches, and menus hold other elements. Text goes in attributes, never between
  tags.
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
| `width`, `height` | Yes | The size of what's inside it, without the title bar or a sidebar. At least 1 |
| `resizable` | No | `true` lets it be resized, from its bottom right corner. That corner, 16 pixels each way, belongs to the window |
| `minWidth`, `minHeight` | No | The smallest it can be made. Left out, it can only grow |

The title comes from the code that opens it, or is the app's name.

## `<Panel>` and `<Shelf>`

A panel is a strip along the bottom of the screen that stays over every window. It's for one app that needs the `system` scope,
and there's one at a time. It's Dock's, or Taskbar's when the desktop is [arranged](#the-two-shells) that way.

```xml
<Interface version="1">
  <Panel/>
  <Shelf name="shelf"/>
</Interface>
```

- **It holds exactly one `<Shelf>`,** which needs a `name` and has nothing else. Styles and strings can be there too.
- **A shelf is a row of icons** that each open something. Code says [what's on it](#from-lua), and it's as wide as they are. Past the
  width of the screen the icons shrink, from 42 pixels to 20, and then the last ones are left out.
- **What's on it is named** when the mouse or the keyboard is on it.
- New windows open above it, and it's never the window in front.
- **In Taskbar, it's in the system's bar,** and the shelf is a row of buttons with names on them. They're up to 158 pixels wide, and get narrower as there
  are more. Past 76, the row scrolls, with an arrow at each end. The one in front is dark and bold, and one that's minimized has a dashed edge.

An app that's only a panel says `panel="true"` on the `<Info>` in its `Info.xml`, and is left out of lists of apps to open.

**From the keyboard,** Ctrl+Alt+Tab goes to it and back. The arrows, Home, End, and a letter move, Enter or Space opens, and
Escape goes back.

## `<Drawer>`

A tall panel that slides in from the side of the screen, over the windows. It's for something to look at or change and put away.

```xml
<Interface version="1">
  <Drawer width="260" edge="left"/>
  <Text x="14" y="14" right="14" text="Shapes" style="heading"/>
</Interface>
```

| Attribute | Required | Value |
| --- | --- | --- |
| `width` | Yes | Stays as it is |
| `edge` | No | `right`, the default, or `left` |
| `height` | No | The height it was drawn at. It's always as tall as the room the system's bar leaves |

- **It can't have** a toolbar, a sidebar, panes, menus, a `default` button, or a button with the Escape key.
- **It only opens in answer to something someone did,** such as pressing a button. Opening one at any other time is an error.
- **One is open at a time,** in every app together, status items' controls included. Another takes its place.
- **It closes** with Escape, Ctrl+W, or a click outside, which still does what it would have. Its app is told, and can't refuse.
- **It has the keyboard while it's open,** and Tab stays inside it. If it has a field, the usual editing keys work there, and only
  its app's menu is in the menu bar when another app's window is in front. In Taskbar, that menu has nowhere to be, and its shortcuts still work.

## `<Shell>`

One interface that has the whole screen, with no frame, title bar, or shadow. It's for something that wants all of someone's attention, such
as a game or a slide show.

```xml
<Interface version="1">
  <Shell style="night"/>
  <Style name="night" theme="dark" backgroundColor="#14171E"/>
  <Region name="board" x="0" y="0" right="0" bottom="0" frame="false"/>
</Interface>
```

| Attribute | Value |
| --- | --- |
| `style` | Its `backgroundColor` is what's behind the controls. Left out, that's what a window has. With `theme="dark"`, its controls are dark too |

- **It covers the screen,** the part under the menu bar and the dock included. Its controls go in the room between those two, which is what `x`, `y`,
  `right`, and `bottom` are measured from.
- **It has no `width` or `height`,** so lay it out from its edges. A region [hears `resized`](#events) once it's on a screen, and again whenever
  the room changes, such as when the dock comes or goes. Until the first of those, its size is 0.
- **It takes its turn in front, as a window does.** Alt+Tab goes between it and the windows, and one that opens after it is over it. Ctrl+M minimizes it, and
  Ctrl+W closes it. It can't be moved.
- **The system's bar and the dock stay above it,** with its menus in the bar while it's in front. In Taskbar they're in a row along the top of the screen, and
  its room starts under them. So there's always a way out.
- **It can't have** a toolbar or a sidebar, which are parts of a window's frame.

An app's shell screen counts as one of its windows: the app ends when the last of them closes.

### The desktop

An app can also have the desktop, which is a shell screen behind every window. It says so with `desktop="true"` on the `<Info>` in its
`Info.xml`, and someone chooses it in Settings. The system then opens the app, unless it's open, and asks it for its part called `desktop`:

```lua
foundation.ui.onShow(function(part)
  if part == "desktop" then foundation.ui.open("desktop.uix") end
end)

-- Opened for its desktop, it needn't open a window too.
if foundation.ui.part ~= "desktop" then foundation.ui.open("main.uix") end
```

- **The `<Shell>` it opens in answer** is the desktop. There's one, so a second is an error, and one opened at any other time has the whole screen
  as usual.
- **The wallpaper shows behind it** unless its `style` has a `backgroundColor`. A [`<Grid>`](#list-and-grid) with `frame="false"` puts its names on
  dark plates there, so they can be read over any picture. Other text needs a colour, or something behind it.
- **Its menus** are in the menu bar while no window is in front. In Taskbar they don't show, though their shortcuts work, so give people another way to
  what's in them. Alt+Tab reaches it after the last window. It can't be minimized or closed by whoever is using it.
- **The app is kept running.** If it crashes, closes its desktop, or never opens one, it's started again. After three times in a minute, Files has the
  desktop instead.

## The two shells

Someone can have the desktop arranged as **Dock** or as **Taskbar**. An app isn't told which, and needn't care: it gives its menus and its content, and the
system puts them where they go.

| | Dock | Taskbar |
| --- | --- | --- |
| Menus | In the bar at the top of the screen | In each window, under its title. Those that don't fit are in a `»` menu at the end |
| Close and minimize | At the left, sharing a row with the toolbar | At the right, in a row with the title |
| The app's own menu | Beside the system's, with About and Quit | About is in Help, and Quit is at the end of File |

A window's content is the same size in both, so its frame is up to 49 pixels taller in Taskbar. A window that's taller than the screen has room for is made
shorter if it's `resizable`, down to its `minHeight`. One that isn't can end up with its bottom out of reach, so keep it under 600.

## `<StatusItem>`

A picture, a word, or both, at the right of the menu bar. An app has one at most.

```xml
<Interface version="1">
  <StatusItem name="lamp" title="Lamp" image="lamp.png" width="268" height="60"/>
  <Slider name="level" x="12" y="12" right="12"/>
</Interface>
```

| Attribute | Value |
| --- | --- |
| `title`, or `string` | What it says |
| `image` | A PNG in `Contents/Resources`. It needs this or a title |
| `name` | What `window:on` calls it. Required when it opens nothing |
| `width`, `height` | The size of what it opens. Required with controls, and refused without them |

What a click does depends on what else is in the document:

- **Controls** open under it, and close as a drawer does. There can't be a toolbar, a sidebar, panes, a `default` button, or one
  with the Escape key.
- **A `<Menu>`** drops down, and several become submenus. They can't have a `role`, or items with a `shortcut`. The system adds a
  line that quits the app.
- **Nothing** makes it a button, and its app hears `pressed`.

F10 and then Left reaches it from the keyboard. When there isn't room for every item, some are left out until there is.
An app with only a status item stays open. One that has had a window ends when its last window closes, and the item goes with it.

## Where things go

An element directly in `<Interface>` or a `<Pane>` has a place of its own, measured from the edges of the window's content. In a
[`<Tab>`](#tabs), it's measured from the room inside the box:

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

A `<VStack>` places what it holds down the page, and an `<HStack>` places it across. Either can hold text, any control, and
other stacks.

| Attribute | Value |
| --- | --- |
| `spacing` | The room between things. `8` unless it's given |
| `align` | `<HStack>` only. Where things shorter than the tallest go: `top`, the default, `center`, or `bottom` |
| `joined` | `<HStack>` only. `true` makes its buttons touch, as one control with parts. It then holds only buttons, and can't have `spacing` |

- **Widths come from the outside in.** In a `<VStack>`, something without a `width` is as wide as the stack. In an
  `<HStack>`, those without one share what's left equally, and pixels that don't divide go to the first ones.
- **Heights come from the inside out.** A stack is as tall as what it holds.
- **An empty stack is a gap** that takes up its share of a row.

When code changes text so that it takes more lines, whatever is below it in the stack moves down. The window doesn't grow.

### `<Form>`

Rows of a name and its controls. The names share a column as wide as the longest, and keep to its right.

```xml
<Form x="16" y="16" right="16">
  <Row text="Theme"><Popup name="theme" width="140"/></Row>
  <Row text="Windows">
    <Checkbox name="pinstripes" text="Pinstripes"/>
    <Checkbox name="motion" text="Motion"/>
  </Row>
  <Row><Button name="restore" text="Restore Defaults" width="140"/></Row>
</Form>
```

- **`<Form>`** holds only `<Row>`s, and takes a place like a stack's: no `height`, nor both `y` and `bottom`. `spacing` is the room between
  rows, 10 unless it's given.
- **`<Row>`** can have `text`, or `string`, its name, and holds what goes beside it. Several things go one under another, 4 apart. A row
  without a name still keeps to the controls' column. It has no place or size of its own.
- **The name is level with the first control.** It isn't part of it, so clicking a name does nothing.
- It only lays things out. The button that Enter presses has `default="true"`, and the one for Escape has `keys="Escape"`.

### `<Box>`

A `<VStack>` with a background, an edge, and 12 pixels of room inside, for controls that belong together. Its attributes are
the same.

### `<Scroll>`

A column that can be longer than its room. What doesn't fit is scrolled to.

```xml
<Scroll x="0" right="0" y="0" bottom="36" padding="16">
  <Text string="about" overflow="wrap"/>
  <Form>…</Form>
</Scroll>
```

| Attribute | Value |
| --- | --- |
| `spacing` | The room between things. `8` unless it's given |
| `padding` | The room around them, which scrolls with them. `12` unless it's given. With `0`, the edge cuts off the ring around what has the keyboard |

- **It needs a `height`,** or a `y` and `bottom`. What's in it is placed as in a `<VStack>`, beside the bar when there is one.
- **Whatever Tab reaches comes into view,** and so does what's typed in or chosen from the keyboard.
- **Page Up and Page Down turn it** when what has the keyboard has no use for them, and so does the wheel. A list or an area on it that
  scrolls keeps the wheel for itself.
- **With nothing on it that Tab can reach,** Tab stops at the page. The arrows, Home, and End move it too.
- It can't be in another `<Scroll>`. A list, a grid, or an area that fills its window scrolls by itself, and doesn't need one.

### `<Tabs>`

A box that shows one of its `<Tab>`s at a time, with a joined row of buttons on its top edge to choose which. It divides up a part of a
window. To change the whole window, use [panes](#pane).

```xml
<Tabs name="kinds" x="16" right="16" y="14" height="180">
  <Tab name="sound" text="Sound"><Slider name="level" x="0" right="0" y="0"/></Tab>
  <Tab name="display" text="Display">…</Tab>
</Tabs>
```

| Attribute | On | Value |
| --- | --- | --- |
| `name` | `<Tabs>` | Required |
| `name` | `<Tab>` | How code knows it, as with an [item](#list-and-grid). It only has to be its own among the others |
| `text`, or `string` | `<Tab>` | Required. What its button says, shortened if they don't all fit |

- **`<Tabs>` needs a `height`,** or a `y` and `bottom`, and stays that size whichever tab shows. The buttons are 25 pixels tall and part
  of it.
- **What's in a `<Tab>` has a place of its own,** measured from the room inside the box, which starts 12 pixels in from its edges and
  below the buttons. A `<Tab>` has no place or size itself, and can be empty.
- **One is always chosen,** the first to begin with. What's in the others can't be used, by its keys either, and is kept for next time.
- It can go in a pane, a stack, or a `<Scroll>`, and there can be more than one. There are no tabs in a tab, and nothing in one can choose panes.

**From the keyboard,** Tab goes to the row, the arrows, Home, and End choose, and so does a letter.

### `<Toolbar>`

A row in the title bar, which gets taller to hold it, from 26 pixels to 38. The window places it, so it only has `name` and
`spacing`.

```xml
<Toolbar>
  <HStack joined="true"><Button name="back" symbol="back"/><Button name="forward" symbol="forward"/></HStack>
  <TextField name="path"/>
</Toolbar>
```

- It holds `<Button>`s, `<Text>`, joined `<HStack>`s, and up to one `<TextField>`.
- Each thing is as wide as it needs. A field without a `width` takes what's left, and the title makes way for it. With no
  field, things keep to the right, and the title is beside them.
- **Its field only counts once Enter is pressed.** Escape, or clicking in the window below, puts back what it said.
- The rest of the title bar still moves the window.

### `<Sidebar>`

A column down the window's left, from top to bottom, for places to go. It needs a `width`, which is added to the window's own,
so nothing in the content moves. It can also have `name` and `spacing`, and holds whatever a `<VStack>` can.

A `<List>` in one has no frame, and takes the sidebar's colour. When it's the last thing there and has no `height`, it stops at the
bottom of the window, and scrolls.

### `<Pane>`

A page of the window's content that shares its place with others, one at a time. A pane shows while its `<Item>` is chosen in a
[list or a grid](#list-and-grid), or its [`<Button>`](#button) is in a joined row.

```xml
<Sidebar width="120">
  <List name="pages">
    <Item text="Sound" pane="sound"/>
    <Item text="Display" pane="display"/>
  </List>
</Sidebar>
<Pane name="sound">…</Pane>
<Pane name="display">…</Pane>
```

- It needs a `name`. What it holds has places of its own, as things directly in `<Interface>` do.
- Every pane needs an item or a button that shows it, and neither can name a pane that isn't there.
- **One thing in a document chooses panes:** a list, a grid, or a joined row. Everything in it shows a pane, or nothing does, and
  it can't be in a pane itself. The first is chosen when the window opens, and one always is.
- Nothing in a hidden pane can be used, by its keys either. What it holds is kept for next time.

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
| `symbol` | `back`, `forward`, `up`, `icons`, or `list`: a picture in place of its label. A toolbar is what it's for |
| `pane` | In a joined row only. The [pane](#pane) that shows once it's pressed. It's checked while its pane shows |
| `keys` | The keys that press it, with spaces between: characters, or `Escape`, `Backspace`, or `Delete`. Capitals don't matter. Two buttons can't share one |

A button is 27 pixels tall unless it says otherwise. Code can turn it off, or check it, so it looks like it's on.

It's pressed by letting go of the mouse on it. Letting go anywhere else changes nothing.

**From the keyboard,** Space or Enter presses the button that Tab is on. Otherwise, Enter presses the default. Typing one of
the `keys`, or clicking another button, takes the keyboard off it, so Enter answers again. Keys held with Ctrl or Alt never
reach a button.

## `<Checkbox>`

A setting that's on or off, with what it's for beside it.

| Attribute | Value |
| --- | --- |
| `name` | Required |
| `text`, or `string` | Required. Its label, shortened if it doesn't fit. Clicking it counts |
| `checked` | `true` starts it on |

It's 18 pixels tall. Letting go of the mouse on it changes it, and so does Space. Enter is still the default button's.

For something that happens once, use a [`<Button>`](#button). Say what's true when it's on, such as `Pinstripes`, so nobody has to work
out what off means.

## `<TextField>` and `<TextArea>`

Somewhere to type: a line, or as many as it takes. An area wraps, and scrolls once it's full.

| Attribute | On | Value |
| --- | --- | --- |
| `name` | Both | Required |
| `text`, or `string` | Both | What it says at first. A field's is one line |
| `placeholder`, or `placeholderString` | Both | A hint that shows while it's empty |
| `maximumLength` | Both | The most that can be typed, up to 1048576. `256` in a field and `65536` in an area. Code can go past it |
| `readOnly` | Both | `true` lets it be selected and copied, not changed |
| `style` | Both | The name of a [style](#style) |
| `secure` | `<TextField>` | `true` shows dots, and won't copy |
| `follows` | `<TextArea>` | `true` stays at the end as code adds to it, unless someone has scrolled up |
| `frame` | `<TextArea>` | `false` leaves out the edge, for one that fills its window |
| `output` | `<TextArea>` | `true` shows what code prints, with what's typed [after it](#output) |
| `maximumLines` | `<TextArea>` | With `output`, the most lines of it to keep, up to 16384. The oldest go first. `2000` unless it's given |

A field is 27 pixels tall. An area is five lines tall unless it says otherwise.

**In a window with either,** the Edit menu gets Undo, Redo, Cut, Copy, Paste, and Select All, and a `<MenuItem>` can't use
their shortcuts: `Ctrl+Z`, `Ctrl+Shift+Z`, `Ctrl+X`, `Ctrl+C`, `Ctrl+V`, and `Ctrl+A`. Every app shares the clipboard.

| Key | Does |
| --- | --- |
| Arrows, Home, End, Page Up, Page Down | Move. With Shift, they select. With Ctrl, Left and Right go by words, and Home and End to the start and the end |
| Enter | A line break in an area. In a field, it presses the default button, or, if there isn't one, submits |
| Escape | Puts back what a field said when the keyboard came to it. If nothing had changed, it goes to the buttons |
| Tab | Goes to the next control, from an area too |

Tab into a field selects all of it, and a double click selects a word.

### Output

An area with `output="true"` shows what an app prints, followed by what's typed, as a terminal does. The two wrap, scroll, and
are selected together, but only what's typed can be changed. A block marks where typing goes, and it's an outline when the
window isn't in front.

- **Code adds to the output** with `window:append`, in colours by role, and removes it with `window:clear`. `window:text` and
  events have only what's typed.
- **It stays at the end** as output arrives, unless someone has scrolled up. Typing goes back to the end.

Some keys are different in one, unless it's `readOnly`:

| Key | Does |
| --- | --- |
| Enter | Submits |
| Up, Down, Tab, Escape | The app hears of it, as a `key` event. Shift+Tab still goes to the control before |
| Ctrl+C | Copies when something is selected. Otherwise, the app hears of it |
| Ctrl+V | Pastes one line. The app is given several, as a `pasted` event, and nothing is typed |
| Page Up, Page Down, Ctrl+Home, Ctrl+End | Scroll, and leave the caret alone |

## `<List>` and `<Grid>`

Things to choose one of: rows, or icons.

```xml
<List name="files" x="0" right="0" y="0" bottom="0">
  <Item name="notes" text="Notes" detail="4 KB" icon="notes.png"/>
</List>
```

| Attribute | On | Value |
| --- | --- | --- |
| `name` | Both | Required on a list or a grid. An item's is how code knows it, and only has to be its own among the others |
| `frame` | `<List>`, `<Grid>` | `false` leaves out the edge |
| `flow` | `<Grid>` | `down` fills a column before it starts the next. `across`, the default, fills rows |
| `icons` | `<Grid>` | `large` shows pictures, up to 128 by 96. `small`, the default, shows icons at 48 |
| `text`, or `string` | `<Item>` | Required. What it's called |
| `detail` | `<Item>` | What a list shows at the end of its row |
| `icon` | `<Item>` | A PNG in `Contents/Resources`, shown at 48 pixels in a grid and 16 in a list. Without one, a grid shows the first letter |
| `color` | `<Item>` | A [style](#style)'s colour. A large grid shows it in place of an icon |
| `pane` | `<Item>` | The [pane](#pane) that shows while it's chosen |

- Without a `height`, or a `y` and `bottom`, each is as tall as its items. Otherwise it scrolls.
- **A grid with `flow="down"` never scrolls,** and needs one of those. What doesn't fit isn't shown, so ask `window:fits` how many do, and
  [hear `resized`](#events) when that changes.
- In a list where anything has an icon, every name leaves room for one.
- Code can't replace the items of one that chooses [panes](#pane).

**From the keyboard,** the arrows, Page Up, Page Down, Home, and End choose, a letter goes to the next item that starts with it,
and Enter opens what's chosen. So does a double click. Clicking where there's no item chooses nothing.

What's chosen takes the accent while its list or grid has the keyboard, and is neutral otherwise.

## `<Popup>` and `<Swatches>`

One choice of several, where a list would take too much room. A popup is a button that says what's chosen, and opens the rest as a menu.
Swatches are a row of colours.

```xml
<Popup name="size" width="140">
  <Item name="small" text="Small"/>
  <Item name="large" text="Large"/>
</Popup>
<Swatches name="ink">
  <Item name="blue" text="Blue" color="#1D63D1"/>
  <Item name="good" text="Green" color="good"/>
</Swatches>
```

- Both need a `name`, and hold [`<Item>`](#list-and-grid)s. An item here can't show a pane.
- **A popup always has one chosen,** the first to begin with. It's 27 pixels tall. Its menu opens with what's chosen over the button, and shows
  up to 16 at a time, then scrolls. It can reach past the window.
- **A swatch needs a `color`** as well as its `text`, which is its name for airo, vdb, and a letter typed. None is chosen until something
  chooses one, and the one that is has a check mark and a ring. A row that's too long carries on below.

**From the keyboard,** Space, Up, or Down opens a popup. In its menu, the arrows, Home, and End move, a letter goes to the next line that
starts with it, Enter or Space chooses, and Escape or Tab closes it with nothing changed. The arrows choose a swatch straight away, and so does
a letter.

With the mouse, a popup can be clicked open and clicked again, or held down, dragged, and let go.

## `<Slider>` and `<ProgressBar>`

A value between two others. Only a slider can be moved.

| Attribute | Value |
| --- | --- |
| `name` | Required on a slider |
| `min`, `max` | `0` and `1` unless they're given. A fraction is fine |
| `value` | Where it starts. `min` unless it's given |
| `step` | `<Slider>` only. It stops only at each of these from `min` |

A slider is 18 pixels tall, and a progress bar 10. The arrows move a slider by its `step`, or a tenth of the way, and Home and
End go to its ends.

## `<Region>`

A part of the window that code draws in, such as a chart or a board.

| Attribute | Value |
| --- | --- |
| `name` | Required |
| `frame` | `false` leaves out the edge |

It needs a `height`, or a `y` and `bottom`. It hears the mouse but not the keyboard, so give whatever it does another way to be
done, such as a button or a menu.

## `<Menu>`

A menu in the menu bar, which shows the menus of the window in front. In [Taskbar](#the-two-shells), each window has its own.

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
| `shortcut` | `<MenuItem>` | Keys that choose it, such as `Ctrl+N` or `Ctrl+Shift+4`: Ctrl, Alt, or both, with Shift or not, then a letter or a digit. Two items can't share one, and `Ctrl+W`, `Ctrl+M`, `Ctrl+Q`, `Ctrl+Shift+Q`, and `Ctrl+Alt+L` are the system's |

- A menu holds from 1 to 30 items, separators, and submenus. A `<MenuSeparator>` has no attributes.
- **The order in the bar** is the system's menu, the app's, File, Edit, View, the app's others as they're written, Window,
  then Help.
- **The system adds** the app's own menu, with About and Quit, Close Window at the end of File, what
  [fields and areas](#textfield-and-textarea) need at the start of Edit, and Window, which minimizes this one and brings back others. In Taskbar, Minimize is in File, and there's no Window menu.

**From the keyboard,** F10 opens the first menu: the system's, or in Taskbar the window's own, with the system's to the left of it. The arrows move, Enter or Space chooses, a letter goes to the next item that
starts with it, and Escape closes one menu at a time.

## The keyboard

Tab and Shift+Tab go from one control to the next, in the order they're written, passing what's turned off, or in a hidden pane or tab.
A key goes to the control they're on first. If it has no use for it, the key goes to the buttons.

A ring shows where the keyboard is once it's been used. After a click, only fields and areas show it.

## `<String>`

Words kept in a table, a `.cst` file, apart from the document. Name one with `string="…"` in place of `text` or `title`, or
`placeholderString="…"` in place of `placeholder`. An element can't have both.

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
| `font` | `monospace` makes every letter as wide as the next. A field, an area, and text use it |
| `theme` | `dark` gives what uses it the dark theme's colours, whatever the desktop's theme is |

A `<Text>` uses only a style's text. Whatever a style leaves out is the system's to choose.

**Colours by role** follow the theme and the accent, so a document that uses them works in light and dark: `text`,
`secondaryText`, `disabledText`, `highlightedText`, `accent`, `panel`, `inputBackground`, `border`, `selection`, `good`,
`warning`, and `folder`, for the names of folders. `highlightedText` is the one that reads on `accent`.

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
| `foundation.ui.open(path, options)` | Opens a window, or whatever the document is for. `options.title` is its title |
| `foundation.ui.onShow(function)` | Calls the function when another app opens this one at a part of it, with the part's name, such as `clock`. It's called once the app has started, too. The part is `nil` when the app was opened again and had no window to bring forward, only [the desktop](#the-desktop) |
| `foundation.ui.part` | The part the app was opened to show, or `nil` |
| `foundation.notify(text)` | Shows a [notification](#notifications) |
| `window:on(name, function)` | Calls the function with an [event](#events) when something is done with a control or a menu item. Each has one, so a second replaces the first |
| `window:focus(name)` | Gives a control the keyboard, if it's shown and isn't turned off. The ring stays out of sight until the keyboard is used |
| `window:text(name)` | What text, a button, a field, or an area says |
| `window:setText(name, text)` | Changes it. It can't be undone from the keyboard |
| `window:append(name, text, role)` | Adds to an area's [output](#output). The role is optional. In place of text, it takes a table of parts, each with `text`, and `role` if it has one. A line ends where the text has a line break |
| `window:clear(name)` | Removes an area's output, and leaves what's typed |
| `window:checked(name)` | Whether a checkbox, a button, or a menu item is checked |
| `window:setChecked(name, on)` | Checks a checkbox, a button, or a menu item, or doesn't. Checking a button that's for a pane shows it, and that one can't be unchecked |
| `window:setDisabled(name, off)` | Turns a control, a menu item, or a submenu off with `true` |
| `window:items(name)` | What a list, a grid, a popup, swatches, or tabs hold, as `setItems` takes it |
| `window:setItems(name, items)` | Replaces it, with up to 10,000. Each is text, or a table with `text`, and `name`, `detail`, `icon`, or `color` if it has them. A swatch has to have a `color`. With the `files` scope, an icon can be a full path. Nothing is chosen afterwards, except in a popup, where the first is. Tabs can't be replaced. On a shelf there's no `detail`, `open` puts a mark under one, `window` shows it as a small window, and a line goes between one `group` and the next |
| `window:chosen(name)` | The chosen item's place, counting from 1, and its name. Nothing when none is |
| `window:setChosen(name, item)` | Chooses one, by its place or its name, and scrolls to it. Without one, nothing is chosen. A popup and tabs always need one |
| `window:value(name)`, `window:setValue(name, value)` | What a slider or a progress bar is at. It goes as near as it can |
| `window:size(name)` | A region's width and height |
| `window:fits(name)` | How many items a grid with `flow="down"` has room for |
| `window:draw(name, shapes)` | Replaces what's [drawn](#drawing) in a region |
| `window:setTitle(text)` | Changes its title, or what a status item says |
| `window:isInFront()` | Whether it's the window in front |
| `window:onClose(function)` | Calls the function when someone closes the window, which stays open if it returns `false`. Quitting the app and `window:close()` don't ask. A drawer closes whatever it returns |
| `window:close()` | Closes it. Doing it twice is harmless |

### Events

An event is a table with `name`, the control's, and `kind`:

| `kind` | From | When | Also has |
| --- | --- | --- | --- |
| `pressed` | Buttons, menu items, status items that open nothing | It's pressed or chosen | |
| `changed` | Fields, areas | Something was typed, pasted, or undone | `text` |
| `changed` | Checkboxes | It was turned on or off | `checked` |
| `submitted` | Fields, areas with output | Enter was pressed in it | `text` |
| `key` | Areas with output | A key that's the app's was pressed | `key`, such as `Up` or `Ctrl+C`, and `text` |
| `pasted` | Areas with output | Several lines were pasted | `text`, which is what was pasted |
| `changed` | Sliders | It moved, at each step on the way | `value` |
| `settled` | Sliders | It was let go, somewhere new | `value` |
| `chosen` | Lists, grids, popups, swatches, tabs | Another item is chosen, or none | `index` and `item`, its name. Neither, when it's none |
| `opened` | Lists, grids, shelves | An item was double-clicked, or had Enter pressed on it. On a shelf, one click does it | `index`, `item` |
| `pressed`, `moved`, `released` | Regions | The mouse went down in it, moved while it was down, and came up | `x`, `y`, which can be outside it |
| `resized` | Regions | The window, or the screen, gave it another size | `width`, `height` |
| `resized` | Grids with `flow="down"` | How many items fit has changed | |

**Only what a person does is an event.** What code changes isn't, so two controls can keep each other in step.

### Drawing

```lua
window:draw("chart", {
  { x = 10, y = 20, width = 30, height = 80, color = "accent", corners = 3 },
  { x = 10, y = 104, text = "Mon", size = "caption", color = "secondaryText" },
  { x = 50, y = 20, width = 48, height = 48, picture = "sun.png" },
})
```

Each shape is a filled rectangle, unless it has `text` or a `picture`. Later ones go on top, and the region cuts off what's
outside it. There can be 10,000.

- `x` and `y` are from its top left corner, and `0` unless they're given.
- `color` and `size` are a [style](#style)'s, roles included, so a drawing follows the theme. They're `text` and `body` unless
  they're given.
- `picture` is a PNG in `Contents/Resources`, made to fit `width` and `height` without changing its shape.

A PNG can be 4096 pixels a side, and 8 megapixels in all. One that can't be read is reported, and left out.

### Alerts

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
- **`field`** adds a field that says what it's given, all selected. The function then gets what it says in the end as well.
- The function is optional, and gets the number of the button. It isn't called if the app quits first.
- The script carries on while the alert is open.

### Notifications

`foundation.notify("The download finished.")` shows a card with the app's name and icon for 5 seconds, and keeps it in the history
that the bell opens. It needs no scope.

- It says up to 200 characters, and shows three lines.
- Clicks go through it. It's for something worth knowing that needs no answer. For an answer, use an [alert](#alerts).
- With the history open, it goes straight in.
- The history keeps the last 50 until a restart. Up to 10 wait their turn to be shown.

### Words

What code says can come from the app's [tables](#string) too.

| Function | What it does |
| --- | --- |
| `foundation.cst.get(table, key)` | The words, or `nil` and why |
| `foundation.cst.format(table, key, ...)` | The same, with each `%s` and `%d` filled in, in order |

### Other apps

These need the `system` scope.

| Function | What it does |
| --- | --- |
| `foundation.desktop.open(app, part)` | Opens an app, by its name or its bundle's path, or brings its windows forward, which brings them back when they're all minimized. It happens once the function that asked has finished, and the system says so if the app won't open. `part` is optional, and goes to the app's `foundation.ui.onShow`. It can't be `desktop` |
| `foundation.desktop.describe(path)` | What a bundle says about itself: a table with `name`, and `icon`, a full path, `version`, and `description` if it has them. Or `nil` and why |
| `foundation.desktop.apps()` | The apps there are to open, as a table. Each has `name`, `path`, `identifier`, `icon` if it has one, and `open`, whether it's running |
| `foundation.desktop.windows()` | The windows someone could go to, in the order they were opened. Each has `id`, `title`, `icon` if its app has one, and `front` and `minimized`. An alert isn't one unless it's about no window |
| `foundation.desktop.raise(id)` | Brings one forward, or back if it's minimized, and gives whether it was still there |
| `foundation.desktop.minimize(id)` | Takes one off the screen, and gives whether it could |
| `foundation.desktop.look()` | How the desktop looks: a table with each setting's name and what it is, such as `theme = "dark"`. They're the ones `appearance` lists |
| `foundation.desktop.choices(setting)` | What a setting can be, as a table. Each has `name`, with `color` for an accent, and `picture`, a small one, for a wallpaper |
| `foundation.desktop.setLook(setting, value)` | Changes one, and gives `true`, or `nil` and why not. An accent can also be `#RRGGBB` |
| `foundation.desktop.restoreLook()` | Puts them all back but the wallpaper |
| `foundation.desktop.desktops()` | The apps that can have [the desktop](#the-desktop), as a table. Each has `name`, `path`, `icon` if it has one, and `chosen` |
| `foundation.desktop.setDesktop(path)` | Gives it to one of them, and gives `true`, or `nil` and why not |
| `foundation.desktop.shell()` | How the desktop is [arranged](#the-two-shells): `dock` or `taskbar` |
| `foundation.desktop.setShell(name)` | Arranges it at once, then asks whether to keep it. Dock comes back after 15 seconds with no answer |
| `foundation.desktop.vdb()` | Whether [vdb](../vdb/README.md) is `on`, its `address` and `port`, a `problem` if it has one, and `computers`, which it trusts. Each has `name`, `builtIn` if the build trusts it, and `connected`. `nil` when the system hasn't got vdb |
| `foundation.desktop.setVdb(on)` | Turns it on or off. A computer still has to be trusted by a person |
| `foundation.desktop.forget(name)` | Stops trusting a computer, and gives whether it did |
| `foundation.desktop.onChange(function)` | Calls the function when what those give may have changed, with what did: `apps`, `windows`, `look`, `shell`, `vdb`, or `clock`. An app that's added or deleted can take 5 seconds to count |

### Commands

These need the `shell` scope.

```lua
local shell = foundation.openShell({
  onOutput = function(parts) window:append("screen", parts) end,
  onDone = function(wasStopped) window:setDisabled("stop", true) end,
})
shell:run("ping example.com")
```

A shell runs a line at a time, beside the desktop. It has its own folder and history, and no console, so what a command reads is
empty.

| Function | What it does |
| --- | --- |
| `foundation.openShell(options)` | Opens one. `folder` is where it starts. `onOutput` is called with what was printed, as parts for `window:append`, `onClear` when a command clears the screen, and `onDone` when a line finishes, with whether it was stopped. All are optional |
| `shell:run(line)` | Runs a line, and gives `true`, or `nil` and why not. Up to 8 run at once, in every app |
| `shell:stop()` | Stops it |
| `shell:running()` | The line that's running, or `nil` |
| `shell:folder()` | Its current folder |
| `shell:older(text)`, `shell:newer()` | The line before what's shown, and the line after, or `nil`. What was being typed comes back after the newest |
| `shell:complete(text)` | The line with its last word finished as far as it can be, and what it could be, as parts |
| `shell:close()` | Stops what's running, and says nothing more. It happens by itself when the app ends |

A command prints in a colour with `foundation.write(text, role)`. Where there are no colours, it's plain text.

### Mistakes

- A name that isn't in the document, or a document that's refused, is an error where it's used.
- A function has 5 seconds to finish, since the desktop waits for it. One that fails is reported, and three failures within
  a minute close the app.
- An app can have 100 windows open, and 100 alerts. When someone asks for one window too many, `open` is an error that isn't counted
  as a failure, and a notification says why.
- When an app's last window closes, the app ends.

## Credits

It started from [Hudini](https://github.com/tonytins/Hudini)'s UIScript Extended, at commit `a16839a`, and they've been
separate since. The root, the `readout` style, `keys`, `right` and `bottom`, `<Toolbar>`, joined buttons, tabs in a box of their own, and
choosing a pane in the document are Rhodium's.
