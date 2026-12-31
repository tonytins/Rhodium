# Rhodium

**Status:** agreed; the parts for 0.1 to 0.3 are built, and [the architecture](../architecture.md) says how they work. **For:** 0.1 to 0.7.
**Date:** 2026-12-27, with the look of the desktop's parts, the pinstripes, the drawer, and the order of releases settled
2026-12-29.

Rhodium starts over from [VentureOS](https://github.com/tonytins/VentureOS): a clean repository, the code that worked, an
interface format of its own, a new look, and a desktop put together from smaller parts. It stays in C# on Cosmos, and
Roundhouse, airo, and vdb come along.

Decisions here are Tony Bark's unless they're listed under [Still open](#still-open). Numbers marked as a start are where
building begins, and change when they're seen on a screen.

## Why

- **The interface format had two homes.** VentureOS's reader followed an old copy of UIScript, while
  [Hudini](https://github.com/tonytins/Hudini) kept the spec and grew it for games. A game and a desktop need different
  things, and neither list is the other's.
- **The look had piled up.** Glass, gel, ink overlays, and libadwaita's colours each came for a reason, but together a
  window carried more shine than its structure needed.
- **A few parts did too much.** The desktop session handled windows, menus, running apps, notifications, and the
  wallpaper. Files was the desktop, and also held the menu bar.
- **Interfaces built since have worked better.** CityLimits, a game with dozens of windows on Hudini, showed what holds up
  when windows are small, fit their text, and share one set of rules.

A clean repository means none of this has to keep old documents or an old desktop working along the way.

## Goals

- An interface format that belongs to Rhodium, with one spec and one reader.
- A look that's compact and calm, readable on every accent in light and dark, and inherited by apps without changing them.
- A desktop made of parts that each decide one thing.
- Built-in apps with no private way in.
- Screens that aren't windows: an app that takes the whole screen, a lock screen, and a desktop that can be replaced.

## Non-goals

- **Running VentureOS's apps or documents unchanged.** The built-in apps are brought over by hand.
- **Following Hudini.** Rhodium takes from its spec once. Later changes there come over only when Rhodium wants one.
- **A copy of Mac OS X 10.0.** Early Aqua is the source of the rules, not of the pixels.
- **Accounts and passwords.** The lock screen is a cover, not security, and nothing should call it that.
- **New fonts or a theme for each app.** Open Sans and Fira Code stay.

## What was considered

| Question | Chosen | Not chosen |
| --- | --- | --- |
| Where to build it | A clean repository, with the code that matters | Reworking VentureOS in place, which means migrating every document and keeping the old look alive meanwhile. Starting from nothing, which throws away a kernel, shell, and tools that work |
| Language | C# on Cosmos | Embedded Swift, tried in Osmium |
| Format | Its own, starting from Hudini's current spec | Following Hudini, which puts games first. Keeping VentureOS's old copy, which lacks stacks, forms, and tabs |
| Look | Early Aqua's rules, rebuilt | Adjusting VentureOS's gel and glass. Leaving Aqua behind. A faithful copy of 10.0 |
| Licence | MPL 2.0, which keeps Rhodium's files open and leaves apps to their authors | GPL 3.0 and EUPL 1.2 |

## What worked in CityLimits and Distro Tycoon 2

- **A core with clear ways in and out.** CityLimits' simulation knows nothing of windows. Commands go in, events come out,
  and drawing changes nothing.
- **Built-in content follows everyone's rules.** The base game is read by the code that reads mods.
- **One window, one job.** Most windows are a document and a small file of behaviour.
- **Windows fit what they say.** Stacks and wrapped text give a window its height.
- **One thing leads** in each window.
- **Features came from use.** Popups, scrolling pages, and full-screen documents each answered a window that needed one.
- **One contract for every app.** In Distro Tycoon 2 it's a view, menus, a refresh, and events.
- **One accent colours everything,** and tests check that text reads on all of them.

One lesson came the hard way. CityLimits' map moved while a list had the arrow keys, and one Escape did two things. Who has
the keyboard is decided in one place from the start.

## What comes from VentureOS

From commit [`b2d5be2`](https://github.com/tonytins/VentureOS/commit/b2d5be2638c383243d33dff06c7e7b3dbb07b3a8).

| | Parts |
| --- | --- |
| **Mostly as is** | The kernel and boot steps, the command shell, Lua, bundles, processes, string tables, the XML reader, networking, vdb's encryption, glass, icons and images, fonts, and wallpapers |
| **Adapted** | Roundhouse, airo, vdb, the built-in apps, and the tests for whatever moves |
| **Rebuilt** | The format's reader and schema, layout and control drawing, the palette, window management, and the session |
| **Left behind** | Gel, the old root and Hudini's copied examples, old release notes, the changelog, the scorecard, and past designs |

VentureOS's code is in the public domain, so it can come under the MPL. Fonts and pictures keep their own licences.

"Mostly as is" still means renamed, read through, and tested here. History stays in VentureOS, so each commit that brings
something over names where it came from.

## Names

- The project is **Rhodium**. Namespaces start with `Rhodium`, and its apps' identifiers with `dev.tonytins.rhodium`.
- Lua code reaches the system through a table called `foundation`, after Swift's Foundation. It isn't named for Rhodium, so a
  rename never breaks an app. Shared modules follow it, such as `foundation.args`.
- Roundhouse and airo keep their names. Releases are named after nebulae: Orion for 0.1, Carina for 0.2, Lyra for 0.3, and Vela for 0.4.

## The desktop's structure

The session puts these together and decides none of their rules:

| Part | Decides |
| --- | --- |
| Windows | Which are open, their order, and where they are |
| Keyboard | Who gets a key |
| Menus | What the menu bar shows, and what a choice reports |
| Apps | What's running, what's restarted, and what crashed |
| Notifications | What's shown, waiting, or kept |
| Shells | How the desktop is arranged, the room that leaves, and what comes back when part of it stops |
| Look | The palette, sizes, and settings everything draws with |

- **Input, then update, then draw.** Drawing changes nothing.
- **The system draws the menus and window frames,** so they're there whatever app fails, and look the same in every app.
- **A shell is an arrangement, not an app.** It names an app for the desktop, an app for the panel, and where menus go. There are two from 0.4:
  Dock, with menus along the top, and Taskbar, with menus in each window. Apps run in both without knowing which.
- **Files is an ordinary app** that's also the default desktop app: the one that's active when no other is.

## The interface format

### The root and the spec

- The root is `<Interface version="1">`, and any other is refused. There's no `<UIScript>` alias, since there are no old
  documents to open.
- `version` stays `1` while the format is a draft. `requires` isn't carried over: with one reader, an unknown element
  already refuses the document.
- Documents keep the `.uix` extension.
- The spec lives in `docs/interface/`, under CC0, and starts from Hudini's `docs/uiscript/UIX.md` at `a16839a`. A section
  goes in along with the reader and the drawing for it, and from 0.5, Roundhouse too.

### What goes in, and when

| Release | Parts |
| --- | --- |
| 0.2 | `<Window>`, `<Panel>`, `<Drawer>`, `<StatusItem>`; text, buttons with `default` and `tone`, text fields and areas, lists, sliders, progress bars, `<Region>`, `<Shelf>`, and a `<Grid>` of `<Item>`s; `<VStack>`, `<HStack>`, `<Box>`, and wrapping and shortened text; menus with submenus, toolbars, sidebars that can hold controls, and panes; colour and size roles, and ready-made styles |
| 0.3 | `<Checkbox>`, `<Popup>`, `<Form>`, `<Swatches>`, `<Scroll>`, and tabs, as [its plan](2026-12-29-tools-and-settings-design.md#the-controls) has them |
| 0.4 | `<Shell>` |

Left out: Hudini's grid of controls, since `<Grid>` already means a grid of items to choose from.

The table is an order, not a gate. A control doesn't need an app that uses it to go in, and one that isn't ready doesn't hold
up its release.

- **Ready-made styles** are `heading`, `value`, `dim`, `primary`, `good`, `warning`, and Rhodium's own `readout`, for a
  display such as Calculator's. A document's own style with one of these names changes what it sets, and keeps the rest.
  That's how Calculator's readout is green: its style gives a light and a dark colour, and the shape stays the system's.
- **Default and cancel.** `default="true"` is on the button Enter presses, and `cancel="true"` on the one Escape does. A
  document can have one of each.
- **Focus.** Tab moves within the front window and never wanders into the menu bar or dock. Arrow keys stay in the list,
  popup, or slider that has them.

### `<Drawer>`

A tall panel that slides in from the left or right edge of the screen. It takes the place of `<Window>`, and started from
Hudini's. The notification history is the first one.

```xml
<Interface version="1">
  <Drawer width="300" height="500" edge="right"/>
  …
</Interface>
```

- **What it holds.** It keeps its width, and is laid out as tall as the room from the menu bar to the bottom of the screen.
  It has no title field, sidebar, panes, or menus. A default or cancel button refuses the document, since Enter would press
  something nobody had read.
- **Where it goes.** Over windows, or an open one would hide it. The dock, alerts, the menu bar, and the lock screen stay
  above it. It doesn't move windows.
- **Opening.** A button, a menu item, or an icon in the menu bar opens it, and the same one closes it. There's no handle. Any
  app can have one, but only opens it in answer to something the person did, so it can't land on their work.
- **One at a time.** Opening another closes the first.
- **Closing.** Escape or a click outside also closes it, and the click still does what it would have. The system closes it,
  so an app can't refuse.
- **Keyboard.** It has the keyboard while it's open, and Tab stays inside it. Closing it gives the keyboard back to where it
  was, unless a click put it somewhere else.
- **Sliding** takes 0.2 seconds, or none with motion off. Its controls answer once it has arrived, so a button never slides
  under the pointer and gets pressed.

Swiping one in needs a touchscreen or a trackpad that reports gestures, and Cosmos 3.0.99 has neither. It can be added
without changing the format.

### `<Shell>`

One interface that fills the screen, with no frame, title bar, or shadow. The document doesn't say what it's for: the
system puts it in a place, and the place has the rules.

| Place | Sits | Rules |
| --- | --- | --- |
| Desktop | Behind every window, over the wallpaper | One, belonging to the desktop app. What it doesn't paint shows the wallpaper |
| App | Among the windows, covering the ones behind it | It takes its turn in front as a window does, and goes when its app does |
| Lock | Over everything, the system's bar and the panel included | The system's alone |

- **Layout.** Its background covers the screen. Its controls are laid out in the room the shell leaves, such as between the menu
  bar and the dock, except on the lock screen, which has the whole screen.
- **Toolbars and titles** refuse the document, since there's no title bar for them.
- **Menus** go where the shell has them: in the menu bar while it's active, or in a row along its top. The lock screen has none.
- **The system's bar and the panel stay above** the desktop and app places, so there's always a way out.

**The desktop app can be replaced,** by any app that says it has a desktop. Files is the default, and its desktop shows the home folder. If
another app fails to start or keeps crashing, Files comes back. Because the system draws the menus and the panel is an app of its
own, neither depends on which app has the desktop.

**The lock screen** is a clock, with a line below saying that Space unlocks it. While it's up, nothing else is drawn or
takes input, vdb included. Apps keep running, and notifications wait in the history. The system handles unlocking itself,
and draws a plain clock and hint if the document can't be read.

In the docs, **the command shell** is the prompt, **a shell screen** is one of these, and **a shell** is an arrangement of the desktop.
[The 0.4 plan](2026-12-30-shells-design.md) has the rest.

## The look

[The Human Interface Guidelines](../hig/README.md) have the look as it is now, with values the tests hold to the code. This is where it started.

### Rules

1. **One thing leads.** A window has one heading, value, or button that's read first.
2. **Compact.** Room goes to content, not to what's around it.
3. **The accent marks state:** chosen, on, focused, or the button that answers. It never decorates.
4. **Surfaces step:** wallpaper, smooth bars, the window's striped body, flat panes and sidebars, then inset fields.
5. **Bevels explain controls.** What can be pressed is raised, and what holds a value is inset. Everything else is flat.
6. **Pinstripes belong to a window's body,** where controls sit on the window itself. Everything else is smooth or flat.
7. **A checked button is graphite,** so it never looks like the button that answers.
8. **The front window is obvious.** The ones behind lose their colour and most of their shadow,
   and their default button looks like any other.
9. **Roles carry the look.** An app asks for `secondaryText`, and the system decides what that is today. An exact colour
   stays exact.

### Surfaces and text

These values, and those below, came from mockups Tony Bark reviewed. They're a start.

| Role | Light | Dark |
| --- | --- | --- |
| Text | `#1C1C1F` | `#F1F2F5` |
| Secondary text | `#50525B` | `#B3B6C0` |
| Quiet text | `#666873` | `#8B8F9C` |
| Chrome: a window's body, its status line, and the bars of a window behind | `#ECEDF0` | `#252830` |
| Title bar and toolbar, top to bottom | `#F4F5F7` to `#DEE1E6` | `#363A44` to `#282B33` |
| Box, and its edge | `#E2E4E9`, `#B9BDC6` | `#1F2229`, `#14161B` |
| Pane | `#FFFFFF` | `#1B1D22` |
| Alternate row | `#F7F7F9` | `#20232A` |
| Sidebar | `#E7E9ED` | `#20232A` |
| Line | `#C8CBD2` | `#3D414C` |
| Window edge | `#797D87` | `#07090D` |
| Shape edge | `#6A6E79` | `#7C8290` |
| Field, and its edge | `#FFFFFF`, `#8A8E98` | `#121419`, `#4A4F5B` |
| Slider track, and its edge | `#CBCFD7`, `#8A8E98` | `#111318`, `#424651` |
| Readout, its text, and its edge | `#DFE2E7`, `#1C1C1F`, `#858993` | `#15171C`, `#F1F2F5`, `#4A4F5B` |
| Calculator's own readout | `#E7F3D6`, `#203020`, `#7F8A72` | `#1A3323`, `#D9F4D9`, `#0D1811` |
| Scroll bar's thumb, and its edge | `#FDFDFE` to `#E6E8ED`, `#6A6E79` | `#6A7080` to `#606674`, `#16181E` |
| Selection without the keyboard, and its text | `#CFD2DA` to `#C2C6CF`, `#1C1C1F` | `#434854` to `#3A3E49`, `#F1F2F5` |
| Good, and warning | `#1A6B3A`, `#9A4300` | `#7FD79C`, `#FFB35C` |

Quiet text is for placeholders and what's turned off. It reads at 4.5 to 1 on chrome, panes, and sidebars, but only at 2.5
to 1 on dark mode's alternate button, so it never goes there.

The scroll bar's thumb has colours of its own because the standard button's are too faint on the track. Its edge in light,
and its face in dark, reach 3 to 1.

The shape edge goes round what has no words and no accent: an empty checkbox, a slider's knob, and a swatch. It reaches 3 to 1
on every surface they sit on. The window edge is nearly black in dark, so an empty checkbox couldn't be made out with it.

### Buttons

Each face is a gradient from top to bottom, inside a 1-pixel edge, with a light line along the top and a 1-pixel lip below.

| Face | For | Light: top, bottom, edge, text | Dark: top, bottom, edge, text |
| --- | --- | --- | --- |
| Standard | Most buttons | `#FDFDFE` `#E6E8ED` `#888C96` `#1C1C1F` | `#3F4450` `#2F333C` `#16181E` `#F1F2F5` |
| Alternate | A group set apart, with `tone="alternate"` | `#EAEBEF` `#D5D8DE` `#7D818B` `#1C1C1F` | `#4A4F5C` `#393D47` `#13151A` `#F1F2F5` |
| Checked | One that's on | `#50545E` `#353941` `#24272E` `#FFFFFF` | `#D8DBE1` `#BEC3CD` `#7E8492` `#15171C` |
| Disabled | One that's turned off | `#F1F2F5` `#E4E6EA` `#B7BAC2` `#666873` | `#2B2E36` `#252830` `#3B3F49` `#8B8F9C` |
| Default | The one that answers | The accent | The accent |

### The accent

There are nine ready-made accents, blue, teal, green, yellow, orange, red, pink, violet, and graphite, and any custom
colour. The chosen colour gives its hue, and the system works out a top, middle, and bottom for each theme, with text to go
on them.

**The rule:** light mode darkens the colour until white text reaches 4.5 to 1 on every part of the fill, and dark mode
lightens it until near-black text does. The same colours are used for selections, a checked box, and a filled slider.
A chosen tab is graphite, as any checked button is. A focus ring has to reach 3 to 1 against what's around it.

VentureOS limited how bright an accent could be, which wasn't enough: white text on its standard blue reads at 3.8 to 1,
and eight of its nine ready-made colours fall short of 4.5. Some will look different here, and yellow turns brown in light
mode. In dark, the middle goes on to 7.5 to 1, which is where the mockup's blue is, and duller fills look flat beside it.
That blue is the example to match, and the rule comes within a few levels of it:

| Blue | Top | Middle | Bottom | Text |
| --- | --- | --- | --- | --- |
| Light | `#2873D8` | `#1B66CE` | `#154FA8` | `#FFFFFF` |
| Dark | `#72B5FF` | `#5AA8FF` | `#4694EC` | `#061322` |

### Sizes

| Part | Size |
| --- | --- |
| Text | `caption` 11, `body` 13, `title` 17, `largeTitle` 22 |
| Corners | 9 on windows, 4 on controls, 3 on a readout, and none when square corners are chosen |
| Title bar | 26, or 38 with toolbar items, each with its bottom line |
| Buttons and fields | 27 high |
| Rows | 22 in a list or a menu, 23 in a sidebar |
| Status line | 22 |
| Scroll bar | 13 wide, with a thumb at least 26 long |
| Icon grid | Cells 78 by 82, with icons 48 across |
| Alert | 340 wide |
| Status panel | 268 wide |
| Notifications | A drawer 300 wide, with cards 280 wide and 8 apart |
| Window buttons | 11 across, at the left |

There's one weight of Open Sans, so bold text is drawn twice, a pixel apart, as in VentureOS.

Calculator is the window to compare against: 208 by 278, with keys 44 by 34 and 4 apart, a readout at the top, operators in
the alternate tone, and `=` as the default.

### The desktop's parts

- **Menus** join the menu bar, with square top corners, and the open title and the chosen item take the accent. Shortcuts
  are at the right in secondary text, a check mark at the left, and a triangle marks a submenu. A menu is opaque, on the
  pane colour.
- **Scroll bars** are neutral, since a position isn't a state. The thumb is raised, with three grip lines, in an inset
  track, and there are no arrow buttons. One shows only when there's more to see, and takes its own room.
- **Toolbars** share one row with the window buttons. Related buttons are joined, and the chosen one is graphite. A path or
  a title that can be edited is a field there, in place of a title.
- **The icon grid** marks what's chosen twice: the name takes the accent, and the icon sits on a neutral plate, so no icon
  has to work on every accent. Without the keyboard, or behind another window, both are neutral. A long name is shortened.
- **Alerts and About** put their buttons at the bottom right, the default last. When the other button would lose something,
  the default is the one that keeps it.
- **Status panels** are glass at 89%, joined to the menu bar as a menu is.
- **Drawers** are the same glass, which is as clear as it can be with text still
  readable over a black or white wallpaper. They have a line and a shadow on the side facing the screen, and standard controls.
- **The bell**, at the right end of the menu bar, opens the notification history. It's an outline, filled in when something
  new has arrived, and takes the accent while the drawer is open. The clock beside it is only a clock.
- **Notifications** are cards, the same as a toast and in the history: the app's icon and name, the time, and up to three
  lines. A card is solid, white in light with a `#B9BDC6` edge, and `#2A2E37` in dark with a `#0F1115` one.
- **The history** has a card for each app, newest first. More from the same app show as edges under it, and a click spreads
  them out. Without any, it says `No notifications`. What arrives while it's open goes straight in, with no toast.

### Shadows

The mockup's shadow was drawn for a browser. On screen, start from Hudini's, which was measured from macOS:

| Window | Blur | Drop | Drawn in by | Strength |
| --- | --- | --- | --- | --- |
| In front | 10 | 12 | 5 | Full, black at 43% |
| Behind | 6 | 6 | 3 | 55% of that |

The canvas has no graphics card behind it, and a change can redraw the whole screen. Shadows are made once for each kind of
window and theme, then drawn as pictures. If QEMU still struggles, the blur shrinks first.

### Pinstripes and glass

- **Pinstripes** are 1-pixel white lines every 3 pixels, at 30% in light and 1.8% in dark, which is about 6 levels in 255 and
  4. For comparison, Mac OS X's measure about 25 in 10.0, title bar included, and 3 in 10.4, under a smooth title bar.
- **Where they go** is a window's body, and nowhere else: not a bar, box, pane, sidebar, list, status line, field, readout,
  or menu. A window whose panes cover it, such as Files, has none.
- They're on unless turned off in Settings, by the `appearance` command, or in `appearance.xml`.
- **Glass** stays on the menu bar when it's set to translucent, the dock, drawers, and status panels. It isn't used on
  windows, menus, or toasts. Reduce Transparency makes all of it opaque.

## Releases

[The roadmap](../ROADMAP.md) has them. In short: 0.1 boots to the command shell, 0.2 brings the desktop and airo, 0.3
vdb with the rest of the controls, Settings, and Notes, 0.4 shell screens, 0.5 Roundhouse, 0.6 the
remaining apps, and 0.7 the disk.

Roundhouse and vdb were in 0.2 at first, then together in 0.3. vdb comes sooner because it lets an agent use the running system,
which helps with everything after it. Roundhouse was to come last, once the format it edits had settled. It's now ahead
of the disk, which comes last because nothing else needs it. Until Roundhouse arrives, `.uix` documents are written by hand.

Stacks are in 0.2 because layout is the base of the drawing code. The format and the look arrive together, since the new
drawing code needs both. That leaves Rhodium with no desktop until 0.2.

## Risks

- **0.2 is large.** The format, the drawing, and the session arrive at once. [Its plan](2026-12-29-desktop-design.md) starts
  with the smallest window that works as its first step.
- **Untried controls.** The mockups cover windows, buttons, fields, lists, sliders, progress bars, the readout, menus,
  scroll bars, toolbars, the icon grid, alerts, status panels, and the notification drawer. The 0.3 mockup added
  checkboxes, popups, forms, and tabs. The 0.4 mockup added both shells, the desktop's icons, Running Apps, and the lock screen.
  An app's own drawer, tooltips, and scrolling pages need one before they're drawn.
- **Custom accents.** Any colour can be chosen, so the accent rule has to be tested well past the nine.
- **Small targets.** Rows and buttons are compact. A row takes a click across its whole width, and everything works from the
  keyboard.
- **Drawing cost.** Shadows and pinstripes are both more work than VentureOS did. Check them in QEMU, not only in
  Roundhouse.
- **Parts that worked because of what was around them.** "Mostly as is" is a guess until each part runs here.

## Still open

- **What vdb is called.** It was named for VentureOS, and keeps the name for now.
