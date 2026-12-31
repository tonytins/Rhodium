# The 0.3 tools and settings

**Status:** built, and documented in [the architecture](../architecture.md), [the format's spec](../interface/README.md), and
[vdb's guide](../vdb/README.md). **For:** 0.3, Lyra. **Date:** 2026-12-29.

0.3 brings vdb, which sends apps to a running Rhodium and lets an agent use them, the rest of the controls, and two apps that
need them: Settings and Notes. [The design](2026-12-27-rhodium-design.md) has the look and the format as a whole. This says
what 0.3 adds, how vdb keeps its conversations private, and the order it's built in.

## Why these together

- **Trying an app means a restart.** An app is built into the kernel or it isn't there, so each change costs a build and a boot.
- **An agent can't use what it builds.** airo tests an app with nothing drawn, and QEMU takes pictures. Nothing connects the two:
  reading a window or pressing a button on the running system still takes a person.
- **The look can only be changed by typing.** `appearance` works, and nobody would find it.
- **vdb helps build the rest.** It comes first, so Settings, Notes, and every control after it can be sent, used, and looked at
  on a real Rhodium as they're written.

## Goals

- Send an app to a running Rhodium and open it, with no restart.
- Let an agent read a window, use its controls by name, and see the result, over MCP.
- Keep everything that crosses the network private, pairing included.
- `<Checkbox>`, `<Popup>`, `<Form>`, `<Swatches>`, `<Scroll>`, and tabs, each with its spec, drawing, and tests.
- Settings and Notes, as ordinary apps.

## Non-goals

- **Keeping anything after a restart.** The disk is still memory. Settings, notes, and trusted computers all go, and the apps
  say so.
- **Roundhouse.** It comes later, in 0.5.
- **A second client in C#.** Roundhouse can add one if it needs it.
- **Driving the menu bar, the Dock, or the system's own alerts.** An agent reaches app windows only.
- **Working with VentureOS's vdb.** The two speak different versions, and each refuses the other by name.
- **Hiding that vdb is in use,** how much is sent, or which paired computer it is from one connection to the next.

## What was considered

| Question | Chosen | Not chosen |
| --- | --- | --- |
| What vdb is written in | Swift, brought over from VentureOS. It meets Rhodium only over the network, so the protocol is all they have to share. It also gives Rhodium's cryptography a separate implementation to agree with | C#, sharing the kernel's code. Sharing it means a mistake on one side is made on both, and passes |
| Pairing | A key exchange, with a code to compare | Sending the computer's secret in plain text once, as VentureOS does. Rhodium forgets who it trusts, so that would happen after every restart |
| The code | Six digits, new each time, shown on both sides | A long code made from the computer's key. It stays the same, so an attacker can take their time looking for a key that matches, and nobody compares 32 characters with care |
| Cryptography in the kernel | Written here, from published standards and checked with their test vectors | BouncyCastle, which runs on Cosmos, but is a large dependency for four small pieces |
| What's sent | Framed bytes | VentureOS's lines of base64 inside base64, which take 1.8 times the room. x64 can't spare it |
| Trust in advance | The computer's public key, as Android and Fuchsia do | A secret shared by both, which anyone with a copy of the kernel could use |
| MCP | By hand in vdb, over stdio | The official Swift package, a dependency for three methods |
| How tabs look | Joined buttons on the edge of a box | Folder tabs. Joined buttons match the toolbars |
| What tabs are | `<Tabs>`, which holds its own | Panes, chosen by a joined row. They'd conflict with a sidebar's |

## vdb

vdb keeps its name for now.

### Turning it on

vdb is off until someone turns on **Let computers connect** in Settings, or types `vdb on`. Rhodium then listens on
port 28455 while the desktop runs. With vdb off, nothing listens.

Under QEMU, `./run.sh --vdb` forwards the port, from this computer only. QEMU's shorter form of that option would open it to the
whole network.

### Trust

Trusting a computer means trusting it with everything. It can install an app that needs any scope, and use Terminal. The alert
says what it can do, and the documentation says this plainly.

**Each side has an X25519 key pair, and trust is keeping the other's public key.** vdb makes the computer's once, and its private half
never leaves that computer. Rhodium makes its own at every boot. There are two ways to exchange them: pairing, and a development build.

`vdb pair` pairs a computer:

1. Each side sends its public key, with another made for this conversation alone. Rhodium also sends a commitment: a hash of a
   random number it hasn't shown yet.
2. The computer sends a random number of its own. Rhodium then shows the one it committed to, and the computer checks it.
3. Both work out the same six digits from the keys and the two numbers.
4. Rhodium shows an alert with the code, and vdb prints it. The person presses **Trust** on one and answers `y` on the other.
5. Only when both have agreed does either keep the other's key.

Somebody in the middle has to use keys of their own with each side, so the two codes differ. The commitment stops them from searching
for keys that match: they have to choose before they know what they need, which leaves a one in a million chance for each alert. Bluetooth
compares numbers the same way.

- **The alert** keeps Don't Trust as its default, and Escape presses it too. It goes away after 60 seconds, as a refusal.
- **One pairing at a time.** After a refusal, the next has to wait 30 seconds, so nobody can bury the desktop in alerts.
- **Rhodium names the computers,** `Computer 1` and up. A name sent by the computer could say anything, and often holds its
  owner's.
- **`vdb pair` is the only command that asks.** The rest fail and say to run it, so scripts and agents never wait on a question.
- **While one is connected,** the menu bar says so, with Disconnect under it, and Developer Settings once there's a Settings. The Developer page in
  Settings lists the computers, and can forget one.

This is what the mockup showed, with two changes. The code is new each time, in place of one that belongs to the computer, and
computers have those names.

### A development build

Pairing after every restart would wear thin when a kernel is rebuilt all day. So a build can be given the computer's public key in
advance. `vdb key --build` writes it to `developer.local`, in the repository and ignored by Git. A kernel built with that file trusts
this computer from the start, turns vdb on, and opens the desktop once it has booted.

Others do the same. Android's development builds carry a computer's public key in a read-only file, its emulator is given one at
boot, and Fuchsia adds one to an emulator's image.

- **The kernel holds no secret.** Whoever has a copy can't use it to pose as this computer.
- **It still trusts this computer,** so a release is never built with one. The build prints a line whenever it includes the file.
- **It proves the computer to Rhodium, and not the other way,** since Rhodium's key is new at every boot. vdb accepts that only from an
  address on the computer it runs on, such as QEMU's. Across a network, it asks for pairing, which checks both.
- **It's given at build time** because `cosmos run` can't hand the kernel anything at boot. That can change without touching how trust
  works.

### Every connection

The keys for a conversation come from three exchanges: between the keys both sides made for it, and between each side's own key and
the one the other made. Signal calls this a triple Diffie-Hellman.

- **Both sides prove themselves** with their first sealed message. Without its private key, neither can make one that opens.
- **Old conversations stay closed.** Whoever gets a private key later still can't read what was recorded before.
- **Each direction has its own key** and counts its messages. One that's changed, dropped, repeated, or out of order doesn't open,
  and the connection ends at once with nothing said. An app that was part way there is thrown away.
- **Trust doesn't expire,** since a restart forgets it. Android drops a key after a week without use, and Apple after 30 days, which is
  worth having once there's a disk.

| Piece | Standard | In Rhodium | In vdb |
| --- | --- | --- | --- |
| Key exchange | X25519, RFC 7748 | New | swift-crypto |
| Hash, and keys from it | SHA-256, HMAC, and HKDF: FIPS 180-4, RFC 2104, and RFC 5869 | From VentureOS | swift-crypto |
| Sealing | ChaCha20-Poly1305, RFC 8439 | From VentureOS | swift-crypto |
| Random numbers | .NET's `RandomNumberGenerator` | Cosmos | The computer's |

Only how these are put together is Rhodium's, following Bluetooth's comparison for pairing and Signal's three exchanges for the
keys. X25519's code takes the same time whatever the key is, and refuses an exchange that comes out as all zeroes.

Cosmos seeds its random numbers from the processor's own instruction and from timing. QEMU's usual ARM64 processor has no such
instruction, so there it rests on timing alone, and Cosmos says so in the serial log.

### The protocol

It's `vdb/2`. Hello is lines of text, so VentureOS's vdb can read why it's refused. After it, a message is a length and sealed bytes. Inside is one line of text, such as `install Notes.app`, which can
be followed by raw bytes, such as part of a file. So it still reads well in a recorded conversation, and files go as they are.

- **Every size has a limit,** checked before anything is set aside for it. An app is at most 256 files and 16 MiB, as before, and
  also has to fit on the disk.
- **An app is put in place only when all of it has arrived** and its bundle can be read. It then replaces the copy that was there,
  after closing it. A system app can't be replaced.
- **The desktop never waits for the network.** Each frame reads and sends a little, and a computer that's silent for 30 seconds is
  let go.
- **Whole conversations are recorded** in `docs/vdb/`, and the tests on both sides play them back.

### What an agent can do

`vdb mcp` is a Model Context Protocol server on stdio.

| Tool | Does |
| --- | --- |
| `windows` | Lists app windows, the front one first |
| `snapshot` | Reads a window: each control's name, kind, text, and state, and what's in its lists and menus |
| `act` | Uses controls by name, a step at a time. It stops at the first that fails, and says which ran |
| `key` | Presses keys |
| `screenshot` | Takes a picture of a window, or of the whole screen when asked |
| `install`, `launch` | Sends an app, and opens one |
| `output`, `notifications` | What apps printed, and what they've said |

- **The words are airo's.** `press`, `fill`, `choose`, `open`, and `slide` mean what they do in
  [an app's tests](../airo/testing.md#using-the-app). One piece of code does both, so they can't drift apart.
- **It can do what a person could.** A disabled button is refused, with the reason. A window is brought to the front before it's
  used, as a click would.
- **What's typed in a `secure` field stays there.** A snapshot says how long it is, and nothing else.
- **What an app says isn't an instruction.** Every result that carries an app's text is marked as untrusted.
- **A picture can show more than an agent can use,** such as the menu bar.

Pictures are sent in [QOI](https://qoiformat.org), a small lossless format that suits flat colours, and vdb turns them into PNG.

## The controls

These are as the mockup has them. Each works by mouse and keyboard, in light and dark, and can be turned off.

| Part | What it is | From the keyboard |
| --- | --- | --- |
| `<Checkbox>` | A setting that's on or off, 15 across. Its label is part of what's clicked. On takes the accent, and the mark says so without it | Space |
| `<Popup>` | One choice of several. Its menu opens with the current choice over the button, and scrolls if it's long | Space or an arrow opens it, a letter goes to a line, Enter chooses, Escape closes |
| `<Form>` | Rows of a name and its controls. Names keep to the right of their column, which is as wide as the longest | Tab, as usual |
| `<Swatches>` | A row of colours to choose one of, each with a name | The arrows |
| `<Scroll>` | A page that can be longer than its room, with the scroll bar lists have | Page Up, Page Down, and whatever Tab reaches comes into view |
| `<Tabs>` | A box with a joined row of buttons on its top edge, one for each `<Tab>` it holds. The chosen one is graphite | The arrows, once Tab is on the row |

Writing this changed three things from the main design:

- **`<Tabs>` holds its own `<Tab>`s, apart from panes.** A pane changes what the whole window shows, and tabs divide up one part of
  it. One thing in a document chooses panes, so if tabs were panes, a window with a sidebar could never have them. Only a `<Tabs>`
  switches its `<Tab>`s, and nothing else can name one. It can be in a pane, and there can be more than one. Places in a tab are
  measured from its box. There are no tabs in tabs, and no panes in a tab. An earlier version of this plan had `tabs="true"` on a joined
  row of buttons, which ran into this. Hudini's tabs are chosen from the toolbar, which can wait until an app needs it.
- **`<Form>` only lays things out.** `default="true"` is already on the button that Enter presses, so Escape's gets
  `cancel="true"` beside it. The form doesn't name either.
- **`<Swatches>` is new.** Nothing in the format could make the row of accents. A region can't be used from the keyboard.

In code, `window:setChecked`, `setItems`, `chosen`, and `value` already say what these need. New events follow the ones there are:
`changed` for a checkbox, and `chosen` for a popup or a swatch.

## Settings

One window with a sidebar. A change shows at once, and there's no OK button.

| Page | Has |
| --- | --- |
| Appearance | Theme, accent, corners, menu bar, pinstripes, transparency, motion, and Restore Defaults |
| Wallpaper | The pictures, and None |
| Clock | The time, and the offset from UTC |
| Developer | vdb, its address, and the computers it trusts |
| About | The version, the processor, and memory |

- **The accent** is one of the nine, or a colour by its number, such as `#8A5A2B`. One that can't be read says so and changes
  nothing. Rhodium's rule keeps any of them readable.
- **What can't apply is turned off,** and says why: `Glass needs transparency.`
- **It has no private way in.** Settings needs the `system` scope, as Dock does, and `foundation.desktop` gains functions to read
  and change the look and vdb. The `appearance` command uses the same list of settings, so neither can know one the other doesn't.
- **It opens** from the system's menu.
- **The line at the bottom** says `Settings last until Rhodium restarts.`

Trusted computers are a list with Forget under it. The mockup had a button in every row, which a list can't hold.

## Notes

A list of notes beside the text of one.

- **A note is a text file** in `/mnt/user/notes`, so Files can see it, and the disk will keep it when there is one. It's called by
  its first line.
- **It saves as you type.** There's no Save, and closing asks nothing.
- **Delete doesn't ask.** The line at the bottom says what was deleted, with Undo, until something else is changed or the
  app quits.
- **New twice makes one note.** An empty one is used again, and is gone when Notes quits.
- **The line at the bottom** says `Notes last until Rhodium restarts.`

If a note can't be saved, such as on a full disk, Notes says so and keeps the text in its window.

## Where the code goes

| Where | Gets | May refer to |
| --- | --- | --- |
| `Rhodium.Common/Cryptography` | X25519, SHA-256, HMAC, HKDF, and ChaCha20-Poly1305 | .NET |
| `Rhodium.Common/Vdb` | Pairing, trust, sealing, and installing | As now |
| `Rhodium.Desktop` | The controls, the look's settings, using a window by name, and vdb's commands for windows | As now |
| `Rhodium.Kernel/Vdb` | The socket, read a little in each frame | All of them |
| `Rhodium.Airo.Kit` | Its tests' words, over what's in `Rhodium.Desktop` | As now |
| `tools/vdb` | The Swift tool, with its own tests | swift-argument-parser, swift-log, swift-crypto, and GitVersion |
| `docs/vdb` | The protocol, the tool, and the recorded conversations | |
| `apps/Settings.rproj`, `apps/Notes.rproj` | The apps, with their tests | |

There's no new .NET dependency. vdb's four Swift packages are already approved for it, and vdb needs the Swift 6 toolchain. Rhodium itself
still builds without it.

## Phases

Each leaves the project working on x64 and ARM64, with its tests passing, and is checked by booting it.

### Phase 1: Sending apps

- Find out why x64 sends slowly, before the protocol is settled.
- The cryptography, pairing, `developer.local`, and installing and opening an app.
- The Swift tool: `vdb pair`, `key`, `install`, `launch`, and `log`.
- The `vdb` command, the alert, and the menu bar's item. Settings isn't here yet.

**Done when** an app that's been changed is running on Rhodium a moment later, on both processors, and a changed or repeated message
ends the connection with nothing installed.

**Found out:**

- **x64 was slow because of Cosmos' driver.** In 3.0.99, its driver for QEMU's usual card took about 17 ms to send each packet. 3.0.109 doesn't.
  12 MB now goes in under 4 seconds on x64 and under 3 on ARM64.
- **Cosmos 3.0.99 could stop the machine on ARM64** the first time it collected memory, if anything had used certain LINQ. Sending
  large apps brought that on. 3.0.109 has the fix, so Rhodium moved to it first.
- **X25519 is quick enough.** Connecting, checking the keys, and opening an app takes under half a second.

**Built differently:**

- A computer that isn't trusted gets the word `unpaired`, so vdb can say to pair.
- `file` and `data` aren't answered. `commit` gives the first problem, so sending isn't held up by the round trips.
- `vdb forget` and the `vdb` command do what the Developer page will, until it's here.
- The wait between pairings follows any that came to nothing, and not only a refusal.
- One computer connects at a time, and one vdb.

### Phase 2: Agents

- Using a window by name moves from airo into `Rhodium.Desktop`, with airo's tests passing unchanged.
- `vdb mcp`, snapshots, actions, keys, and pictures.

**Done when** an agent installs Calculator, does a sum with it, reads the answer, and sees its window.

**Found out:**

- **Terminal could stop the desktop.** Typing a line long enough to wrap, whose second line had nothing Rhodium wrote on it, ended the
  desktop and went back to the prompt. It had been there since 0.2. An agent typing 200 letters found it.
- **Sending can wait forever.** Cosmos' sockets wait for room with no limit, so a computer that stopped reading could have frozen the
  desktop. The computer now asks for each part of a long answer, and a send gives up after a second.
- **Pictures are quick enough.** A window takes about a tenth of a second, and the whole screen, 1.2 MB as a PNG, about one.
- **The Model Context Protocol changed in July 2026,** and no longer begins with a session. vdb answers both kinds of agent.

**Built differently:**

- **The agent installs a copy of Calculator** under another identifier, since the system's own apps can't be replaced.
- **`act` and `key` read the front window afterwards,** so an agent doesn't have to ask what changed.
- **`act` can also `type` and `click`.** airo has both, for a terminal and for what an app draws itself.
- **An agent is refused while someone holds the mouse button down,** so it can't take a window out of their hand.
- **vdb lets go of the connection after 10 seconds** with nothing to do, since there's only one.

### Phase 3: Choices

- `<Checkbox>`, `<Popup>`, `<Form>`, and `<Swatches>`, in the spec, the reader, the drawing, airo, vdb, and Sampler.
- Settings.

**Done when** everything `appearance` can change can be changed in Settings, by mouse or by keyboard alone.

**Found out:**

- **Reading the wallpapers was slow.** Settings' Wallpaper page held the desktop up for two seconds and used 90 MB to show four small
  pictures. Each wallpaper now ships with a small copy, and the page opens at once. Choosing one still took up to a second, until phase 5.
- **Changing the theme reads the wallpaper again,** since its veil changes. That held the desktop up for about half a second, and a click
  made in that time was lost, until phase 5.
- **vdb's keys moved the mouse.** A key it pressed put the pointer back where it had last clicked, so an open menu followed the person's mouse
  when it came back. Keys now leave it alone.

**Built differently:**

- **There's no `cancel="true"`.** `keys="Escape"` already does it.
- **Another accent is typed in a field that's always there,** in place of the mockup's `+` at the end of the row.
- **Restore Defaults leaves the wallpaper,** which is on a page of its own.
- **Settings' window is wider than the mockup's,** so that two large pictures fit side by side. The form has no lines between its rows.
- **`<Grid>` gained `icons="large"`,** and an item `color`, for the wallpapers and None.
- **An app with the `system` scope can turn vdb on.** Pairing still needs a person to press Trust.
- **An offset is chosen, not typed.** The list has the ones in use, daylight time's included. Rhodium doesn't change for daylight time
  by itself, and the page says so.
- **Settings has no icon yet.** The dock shows its first letter.

### Phase 4: Longer windows

- `<Scroll>` and `<Tabs>`, the same way. Settings' pages scroll when they need to.
- Notes.

**Done when** someone can write, find, delete, and bring back a note, and a page longer than its window can be used from the
keyboard.

**Found out:**

- **Saving at every key is cheap.** It takes about 2 ms, and typing in a note of 100,000 letters is as quick as in an empty one.
- **A full disk leaves empty files behind.** Each try at saving a new note made one, called by as much of its first line as there was.
  Notes now removes them.
- **An agent's `fill` is slow in Notes when it's long.** It types each letter, and each is saved, so 16,000 letters take about 40 seconds.

**Built differently:**

- **Notes' list has one line for each note,** with no time or count. A row holds one line, and nothing gives a file's time yet. New notes
  go on top, and they're in order of name once Notes opens again.
- **Finding a note is by the list.** A letter goes to the next that starts with it. There's no search.
- **Undo Delete is a button that's always there,** turned off until there's something to bring back.
- **There's always a note to type in,** so there's no page for having none.
- **A file someone else named keeps its name.** Only one called by its first line follows it.
- **What can't be saved is asked about** when Notes is closed, since it would be lost.
- **`<Scroll>` has `padding`,** so the ring around a control at its edge isn't cut off. A tab's places are measured inside the same room.
- **A page with nothing to use on it is a Tab stop,** or its end couldn't be reached from the keyboard.
- **A sidebar's last list scrolls** when the window is too short for it. Many notes needed it.
- **Settings' window can be resized.**
- **Notes' icon is a placeholder,** from the mockup.

### Phase 5: Finish

- Contrast on every accent for the new controls, and a hundred of each in a window.
- vdb left running for an hour, and cut off part way through everything it does.
- The architecture, the README, AGENTS.md, and vdb's guide.

**Done when** 0.3 is: an agent can send an app to a running Rhodium, use it, and see the result, and someone can change the look in
Settings and write a note.

**Found out:**

- **An empty checkbox could hardly be seen in dark.** Its edge was the window's, which is nearly black. A slider's knob and the swatches
  had the same edge. All three now have one that reaches 3 to 1.
- **A new wallpaper no longer holds the desktop up.** It's read beside the desktop, and the one before stays until it's ready. The longest wait
  for an answer from the desktop went from up to a second to under a fifth of one. Another theme doesn't read the wallpaper again.
- **A vdb command straight after another was sometimes refused,** since it arrived before word that the last one had ended. A
  second connection now waits up to a second for the first to go.
- **Memory ran out of long pieces.** After 11 minutes of vdb being cut off on ARM64, a picture had no room, though over 100 MB was free, and the
  machine stopped. Pictures and wallpapers now use their memory again, and one that has no room is refused. A wallpaper that has none leaves
  the plain colour. It stopped once more, later on, inside .NET's own reading of a file, so Rhodium reads large files itself now, and `run.sh`
  gives the machine 1 GB. With both, an hour of being cut off finished on both processors, though three requests went unanswered and
  one was refused.
- **A hundred of each control is slow, and works.** The window opens in about a quarter of a second and takes about 64 ms a frame on x64, and
  everything in it can be reached from the keyboard.
- **A hundred tabs in one row drew a dashed line,** from labels with no room. A label that can't fit at all isn't drawn.

## How it's checked

- **Cryptography** against its standards' own test vectors, then against swift-crypto through the recorded conversations.
- **Pairing** with somebody in the middle, in tests: the codes have to differ, and neither side may keep the other's key.
- **The connection** with bytes missing, changed, repeated, too long, and arriving one at a time.
- **The controls** as in 0.2: tests for what can be decided without a screen, and QEMU, by eye, for the rest.
- **vdb on the Mac and on Linux.** Windows is meant to work, and can't be checked here.

## Risks

- **Pictures are large.** How fast Rhodium sends hasn't been measured since the move to Cosmos 3.0.109, and a photograph doesn't shrink
  much. One window is the default.
- **The cryptography is written by hand,** and nobody else will have reviewed it. Standards, test vectors, and a separate
  implementation at the other end find mistakes in the pieces. How they're put together is the part that only reading can check.
  vdb is for a developer's own network, and the documentation says so.
- **Someone can press Trust without comparing the codes.** The alert asks, and can't make them.
- **An agent can use Terminal and Settings,** since they're app windows. That's what trusting its computer means.
- **Phases 1 and 3 are large.** Pictures can move from phase 2 to phase 5, and `<Swatches>` can start as a popup of names.

## After 0.3

[The roadmap](../ROADMAP.md) has the order: shell screens in 0.4, Roundhouse in 0.5, the remaining apps in 0.6, and the disk in 0.7.
