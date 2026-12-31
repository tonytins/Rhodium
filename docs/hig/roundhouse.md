# Roundhouse

Roundhouse is where interfaces and apps are made for Rhodium. It runs on macOS, Linux, and Windows, and wears Rhodium's look there. These rules are for it
alone, and no other app has a use for them.

**Inside the window, it's Rhodium. Around it, it's the computer's.** Someone who knows Rhodium knows the controls, and someone who knows their own computer
knows how to move, close, and quit.

| Rhodium's | The computer's |
| --- | --- |
| Surfaces, buttons, fields, lists, and sizes | The window's own buttons, and what they do |
| The accent rule | Where menus go |
| Open Sans, and Fira Code for text | Dialogs to open and save files |
| Words, but for what the computer names | The shortcut key, Command or Ctrl |
| Light and dark, as the computer has it | How a window is moved, resized, and tiled |

## Window buttons

| On | They are |
| --- | --- |
| macOS | The system's own three, at the left, sharing the row with the toolbar |
| Windows | The system's own three, at the right |
| Linux | On the side the desktop has them, with the ones it has. When that can't be told, minimize, maximize, and close at the right |

- **Don't copy the computer's buttons** where it can draw its own. A copy misses what the real ones do.
- **When the window manager draws the title bar,** as a tiling one does, leave it its bar, and put the toolbar under it with no buttons.
- **Always show Rhodium's on the canvas.** It shows a window as Rhodium will, whatever computer it's on.

## Menus

On macOS, menus are along the top of the screen, as in Dock. On Linux and Windows, they're in the window under its title, as in Taskbar. They're the same
menus, but on macOS About and Quit are in the app's own.

## The main window

- **The canvas leads.** Files and the outline are at the left, the text is below, and the inspector is at the right with the palette under it.
- **Show an interface where Rhodium puts it:** a window by itself, and a shell screen, a panel, a drawer, or a status item on a screen. What code fills is
  shown by its name.
- **Move an element within its stack,** with buttons that say which way. Outside one, it's held by the edges that are chosen, and a line goes to each.
- **Give code the room to itself.** With Lua open, there's no canvas, inspector, or palette, and the outline lists its functions or tests.
- **Take room for tests only when one fails.** Passing is a line on the status line. A failure opens a list under the open file, and choosing one goes to its
  line. What an app prints on Rhodium goes in the same place.
- **Go between panes with F6,** and back with Shift+F6, since Tab is typed in the text.
- **Name every control and row for the computer's screen reader,** by what someone would call it: `Button, clear`.
- **Save as people go.** There's nothing to say about it unless a file couldn't be saved.
- **Share files with coding agents.** What one changes shows at once, is said on the status line, and is one undo.

## The text's colours

Text has a few colours, and none is the accent. A mistake is in the warning colour, with words on the status line.

| Text | Light | Dark |
| --- | --- | --- |
| Element, or a keyword in Lua | `#7A2E6E` | `#E3A3D6` |
| Value | `#1A6B3A` | `#7FD79C` |
| Attribute | `#50525B` | `#B3B6C0` |
| Comment | `#666873` | `#8B8F9C` |

## The livery

A livery is the paint that says whose a locomotive is. Roundhouse has one, and nothing else does: not Rhodium, its apps, or the canvas.

- **It isn't the accent.** The accent marks state. The livery marks nothing, and never changes.
- **It goes around the whole window:** the bar, then 5 pixels down each side and along the bottom. Nothing chosen goes around a whole window, so it reads as
  what the window is made of.
- **It's one colour, with no stripe.** White text reads on it at 4.5 to 1 or better.
- **The bar's buttons are gold, and orange in dark, with white text,** so what can be pressed stands out from the blue. Nothing else is. One that's turned off
  has the usual face, and one with the keyboard has a white ring.
- **It goes when the window is behind,** with the rest of the colour.

| The livery | Light | Dark |
| --- | --- | --- |
| Top of the bar | `#2E7BAB` | `#2473A3` |
| Middle of the bar | `#2473A3` | `#1C5D85` |
| Bottom of the bar, and the sides | `#1C5D85` | `#164968` |
| Top of a button | `#F2C230` | `#F7A54A` |
| Middle of a button | `#E0A800` | `#E98A25` |
| Bottom of a button | `#C28C00` | `#CC7012` |
| Edge of a button | `#6E5200` | `#3D1F00` |
| Edge of its letters | `#4A3500` | `#3D1F00` |

**Never leave out the dark edge around a button's letters.** White on gold can't be read without it.
