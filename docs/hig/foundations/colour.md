# Colour

Colours are named by what they're for. Ask for a role, such as `secondaryText`, rather than a colour, so a window follows the theme, the accent, and any later
look with no change of its own.

## Surfaces

Each step into a window is a different surface, and the surface says what's on it.

| Surface | Looks | Holds |
| --- | --- | --- |
| Wallpaper | A picture | Nothing, or the desktop's icons |
| Bar | Smooth, lighter at the top | The title, the toolbar, and menus |
| Body | Pinstriped | Controls that sit on the window itself |
| Box | Flat, with an edge | Controls that belong together |
| Pane and sidebar | Flat | What's read, and places to go |
| Field and readout | Sunk in, with a shade along the top | What's typed, and what's shown |

**Raise what can be pressed, and sink what holds a value.** Everything else is flat. Don't raise something to make it look important, since it will be
clicked.

## The palette

Where a cell has two colours, they're the top and the bottom.

| Colour | Light | Dark |
| --- | --- | --- |
| Text | `#1C1C1F` | `#F1F2F5` |
| Secondary text | `#50525B` | `#B3B6C0` |
| Quiet text | `#666873` | `#8B8F9C` |
| Chrome | `#ECEDF0` | `#252830` |
| Bar | `#F4F5F7` `#DEE1E6` | `#363A44` `#282B33` |
| Box | `#E2E4E9` | `#1F2229` |
| Box edge | `#B9BDC6` | `#14161B` |
| Pane | `#FFFFFF` | `#1B1D22` |
| Alternate row | `#F7F7F9` | `#20232A` |
| Sidebar | `#E7E9ED` | `#20232A` |
| Line | `#C8CBD2` | `#3D414C` |
| Window edge | `#797D87` | `#07090D` |
| Shape edge | `#6A6E79` | `#7C8290` |
| Field | `#FFFFFF` | `#121419` |
| Field edge | `#8A8E98` | `#4A4F5B` |
| Readout | `#DFE2E7` | `#15171C` |
| Readout text | `#1C1C1F` | `#F1F2F5` |
| Readout edge | `#858993` | `#4A4F5B` |
| Track | `#CBCFD7` | `#111318` |
| Track edge | `#8A8E98` | `#424651` |
| Neutral selection | `#CFD2DA` `#C2C6CF` | `#434854` `#3A3E49` |
| Good | `#1A6B3A` | `#7FD79C` |
| Warning | `#9A4300` | `#FFB35C` |
| Folder | `#1F5AA6` | `#8AB8FF` |
| Card | `#FFFFFF` | `#2A2E37` |
| Card edge | `#B9BDC6` | `#0F1115` |
| Backdrop | `#9AA1AE` | `#3A3F4A` |

- **Chrome** is a window's body and status line, and the bar of a window that's behind.
- **Use quiet text for placeholders and what's turned off,** and nothing else. It can't be read on an alternate button in dark.
- **The shape edge** goes round what has neither words nor the accent, such as an empty checkbox or a slider's knob.
- **Say good and warning in words too.** The colour is for finding the words.
- **The backdrop** is what's behind the windows when there's no wallpaper.

## Faces

A face is what a button is made of. A line of light along the top and a lip below lift it off the window.

| Face | Light: top, bottom, edge, text | Dark: top, bottom, edge, text |
| --- | --- | --- |
| Standard | `#FDFDFE` `#E6E8ED` `#888C96` `#1C1C1F` | `#3F4450` `#2F333C` `#16181E` `#F1F2F5` |
| Alternate | `#EAEBEF` `#D5D8DE` `#7D818B` `#1C1C1F` | `#4A4F5C` `#393D47` `#13151A` `#F1F2F5` |
| Checked | `#50545E` `#353941` `#24272E` `#FFFFFF` | `#D8DBE1` `#BEC3CD` `#7E8492` `#15171C` |
| Disabled | `#F1F2F5` `#E4E6EA` `#B7BAC2` `#666873` | `#2B2E36` `#252830` `#3B3F49` `#8B8F9C` |

The default button's face is the accent. A checked button is graphite, so the two are never mistaken for each other.

## The accent

People choose their accent: blue, teal, green, yellow, orange, red, pink, violet, graphite, or a colour of their own. Their choice gives the hue. The system
darkens it in light until white can be read on all of it, and lightens it in dark until near-black can.

It goes on four things: what's chosen, what's on, what has the keyboard, and the button that answers.

- **Don't decorate with it.** An icon, a heading, or a line isn't a state, and colour there makes the real states harder to find.
- **Mark the state another way as well.** A checked box has its mark, and a chosen icon has a plate behind it.
- **Expect it to go.** What's chosen in a list without the keyboard is neutral, and so is everything in a window that's behind.
- **Look at a design with yellow,** which is brown in light. A colour picked to go with blue won't go with it.

| Follow | Avoid |
| --- | --- |
| The default button in the accent, and the rest standard | Every button in the accent, so none of them answers |
| A heading in the text colour | A heading in the accent, which looks like something chosen |

## Details

Rhodium's older details each have one place, where they explain something.

| Detail | Its place | What it says |
| --- | --- | --- |
| Pinstripes | A window's body | Controls sit on the window itself |
| Bevels | Buttons, a slider's knob, and a scroll bar's thumb | It can be pressed or dragged |
| Glass | The dock, drawers, what a status item opens, and the menu bar if it's chosen | It's over someone's work, and will go away |
| Round red and yellow buttons | A window's corner | Close and minimize |

- **Give an app at most one detail of its own.** Calculator's readout is green, and everything around it is neutral, so it's what people remember.
- **Don't depend on any of them.** Pinstripes, round corners, transparency, and motion can each be turned off in Settings.

## Contrast

| What | At least |
| --- | --- |
| Text, on whatever is behind it | 4.5 to 1 |
| A ring, or the edge of something with no words | 3 to 1 |

These hold on every accent, custom ones included, in light and dark. On glass, they hold over any wallpaper. On the desktop, a name has a dark plate behind it
and the ring is white with a dark one round it, since no accent can be read over every picture.
