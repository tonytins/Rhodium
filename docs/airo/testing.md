# Testing an app

An app's tests are Lua files in its project's `Tests/`. They use the app as a person would: click a button, type in a field,
read what a window says. `airo test` runs them on the same shell, windows, and menus the kernel runs, with nothing drawn.

They're drafts until 1.0, like the formats they test.

## An example

`Counter.rproj/App/Resources/main.uix`:

```xml
<Interface>
  <Window width="200" height="100"/>
  <Text name="count" x="20" y="20" width="160" text="0"/>
  <Button name="add" x="20" y="60" width="70" text="Add" keys="+"/>
  <Button name="reset" x="110" y="60" width="70" text="Reset"/>
</Interface>
```

`Counter.rproj/App/Lua/main.lua`:

```lua
local window = foundation.ui.open("main.uix")
local count = 0

local function show()
  window:setText("count", tostring(count))
end

window:on("add", function()
  count = count + 1
  show()
end)

window:on("reset", function()
  foundation.ui.alert({ title = "Start over?", buttons = { "Keep", "Start Over" }, cancel = 1 }, function(button)
    if button == 2 then
      count = 0
      show()
    end
  end)
end)
```

`Counter.rproj/Tests/counting.lua`:

```lua
test.case("Counts clicks and keys", function(app)
  app:press("add")
  app:key("+")
  test.equal(app:text("count"), "2")
end)

test.case("Starts over only when told to", function(app)
  app:press("add")

  app:press("reset")
  app:key("Escape")
  test.equal(app:text("count"), "1")

  app:press("reset")
  test.equal(app:text("heading"), "Start over?")
  app:press("Start Over")
  test.equal(app:text("count"), "0")
end)
```

## Cases

Each `.lua` file at the top of `Tests/` runs, in the order of their names. It declares its cases with
`test.case(name, function(app) ... end)`.

- **Every case starts over.** It gets a system of its own, with the app just opened, and the system is deleted afterwards.
- **The rest of the file runs once,** before its cases, so they share what it sets up.
- **A test file is a program on your computer.** It has all of Lua's libraries, and can reach your files. Read someone
  else's before you run them. The app itself can't leave its system.

| Check | Fails when |
| --- | --- |
| `test.equal(actual, expected[, message])` | They're different. It says both |
| `test.expect(value[, message])` | It's `false` or `nil` |

A case also fails when:

- the app can't be opened, or any of its code fails, even if the test never looks;
- the test tries something a person couldn't, such as clicking a disabled button;
- it takes over 30 seconds.

## Using the app

Everything is done to the window in front, so once an app opens another, that's the one in use. So is a
drawer, or what's under a status item, while it's open. A shelf is found wherever it is.
Call these with a colon. Names are the ones in the `.uix`. What's further down a `<Scroll>` is scrolled to first.

| Call | What it does |
| --- | --- |
| `app:press(name)` | Clicks a button, a checkbox, or a status item, or chooses a menu item, a status item's included |
| `app:key(keys)` | Presses a key: a character, `Enter`, `Escape`, `Space`, `Tab`, `Backspace`, `Delete`, `Left`, `Right`, `Up`, `Down`, `Home`, `End`, `PageUp`, `PageDown`, or `F10`, with `Ctrl+`, `Alt+`, or `Shift+` before it, such as `Ctrl+W` |
| `app:type(text)` | Types, wherever the keyboard is. A line break is Enter |
| `app:fill(name, text)` | Clicks a field or an area, and types in place of what it says. The toolbar's field needs `app:key("Enter")` after it |
| `app:choose(name, item)` | Clicks an item in a list, a grid, a popup, swatches, or tabs, by its name or what it says, scrolling to it first |
| `app:open(name, item)` | Double-clicks one, or clicks one on a shelf |
| `app:slide(name, value)` | Drags a slider as near to a value as it goes. Give it a `step`, or test its ends, to know exactly where that is |
| `app:desktop()` | Gives the app the desktop, as choosing it in Settings does, and goes there. What the test does next is done to it |
| `app:wait()` | Waits for the commands that windows are running, for up to 10 seconds |
| `app:click(name, x, y)` | Clicks a point in a region, from its top left corner |

| Call | What it gives |
| --- | --- |
| `app:text(name)` | What it says. For an area with output, it's what's typed |
| `app:output(name)` | What an area with output shows, before what's typed |
| `app:checked(name)` | Whether a checkbox, a button, or a menu item is checked |
| `app:disabled(name)` | Whether a control or menu item is disabled, or is in a menu that is |
| `app:items(name)` | What each item in a list, a grid, a popup, swatches, tabs, or a shelf says, as a table |
| `app:chosen(name)` | What the chosen item says, or `nil` |
| `app:value(name)` | What a slider or a progress bar is at |
| `app:has(name)` | Whether the window has something with that name, and isn't hiding it in another pane or tab |
| `app:title()` | The window's title |
| `app:windows()` | How many windows are open, alerts and minimized ones included |
| `app:notifications()` | What apps have said with `foundation.notify`, newest first, as a table |
| `app:printed()` | What the app and the system have written so far, as a table of lines |

**In an alert,** a button goes by what it says, as in `app:press("Start Over")`. The words are `heading` and `message`, and its field is `field`.

## Using the system

Paths are the system's, such as `/mnt/user/notes.txt`, and can't lead outside it.

| Call | What it does |
| --- | --- |
| `app:command(line)` | Runs a line at the prompt, and gives what it wrote, as a table of lines |
| `app:write(path, text)` | Writes a file, and makes the folders it needs |
| `app:read(path)` | Gives a file's text, or `nil` when there isn't one |

## What's different from a real system

- **What's in a region can't be read.** Say what matters in it somewhere else in the window, which is kinder to people too.
- **Nothing is drawn, and text is measured roughly.** A test can't tell you that a window looks right, or that a long word
  fits. Open the app in QEMU for that.
- **It's faster.** Code that's quick here can be slow on Cosmos.
- **There's no network,** and no reading of memory or disk space. An app sees each as missing.
- **Lua's own file functions are refused,** such as `io.open`, since they'd reach your computer. `foundation.files` works.
- **The app is the only one there.** It's in `/mnt/user/apps`, as one someone added would be.
