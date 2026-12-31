# The vdb/2 protocol

What a computer and Rhodium say to each other. [The guide](README.md) is for using vdb. This is for changing it, or for writing
another one.

There are two implementations: `Rhodium.Common/Vdb` in C#, and `VdbKit` in Swift. Roundhouse has the computer's side in C# as well, on the first one's handshake and
cryptography. The two share no code, only this page and
[the recorded conversations](#recorded-conversations), which both sides' tests play back.

## A connection

Rhodium listens on TCP port 28455 while its desktop shows and vdb is on. It has two connections at a time, such as someone's
tools and their agent's. A third waits up to a second for one of them to end, and is then told `error closing two are connected`.

Two things have one place to go on Rhodium, so one connection has each at a time:

- **An app being sent.** Another `install` gets `error another app is being sent` until that one is in place, refused, or cut off.
- **A pairing.** Another is told `error closing another computer is pairing`, and doesn't have to wait 30 seconds to try again.

A connection starts with lines of text, and carries on in sealed messages. The computer speaks first.

- **A line** is UTF-8, ends with a line feed, and is at most 512 bytes without it. Words are separated by one space.
- **Keys, numbers, and hashes** in a line are 32 bytes as 64 lowercase hexadecimal digits.
- **`error closing <reason>`** from Rhodium, as a line or as a message, means it has ended the connection.

Each side has an X25519 key pair of its own, and makes another for each conversation. The computer keeps its own. Rhodium makes its
own at every boot.

### Connecting

```
computer  hello vdb/2 connect <its key> <its key for now>
Rhodium   hello vdb/2 <its key> <its key for now>
```

A computer Rhodium doesn't trust gets the line `unpaired` instead, and the connection ends. After hello, everything is sealed.
Rhodium's first message is `ok` and what it can do: `install launch log listen`, then each command in
[Using windows](#using-windows). The computer's first message proves it has the
private half of its key, and until then Rhodium does nothing for it.

The computer checks that Rhodium's key is the one it paired with. If it isn't, it goes on only when the address is on the same
computer. That's for [a development build](README.md#a-development-build), whose key it can't know.

### Pairing

```
computer  hello vdb/2 pair <its key> <its key for now>
Rhodium   hello vdb/2 <its key> <its key for now> <commitment>
computer  number <its number>
Rhodium   number <its number>
```

1. Rhodium chooses a random number before it answers hello, and sends a commitment to it.
2. The computer sends a random number of its own, and only then is shown Rhodium's. It works out the commitment again, and ends the
   connection if it doesn't match.
3. Both work out the code, and show it. From here on, everything is sealed.
4. The computer sends `agree` once someone has said there that the codes match.
5. When it has, and someone has pressed Trust, Rhodium keeps the computer's key and sends the same `ok` as when connecting. The
   connection carries on like any other. Only then does the computer keep Rhodium's key.

The commitment is SHA-256 of this text, with the keys in the order they were sent:

```
vdb/2 commitment <computer> <computer for now> <Rhodium> <Rhodium for now> <Rhodium's number>
```

The code is made from SHA-256 of this text. Take its first 8 bytes as a big-endian number, and the remainder after dividing by a million,
in six digits:

```
vdb/2 code <computer> <computer for now> <Rhodium> <Rhodium for now> <computer's number> <Rhodium's number>
```

After a pairing that came to nothing, whatever the reason, another has to wait 30 seconds.

## Sealing

Three X25519 exchanges give 96 bytes, in this order:

1. The computer's key for now, and Rhodium's key for now.
2. The computer's key, and Rhodium's key for now.
3. The computer's key for now, and Rhodium's key.

An exchange that comes out as all zeroes ends the connection.

HKDF-SHA-256 turns them into two keys of 32 bytes. Its salt is SHA-256 of every line both sides have sent so far, in order, each with
its line feed. Its info is `vdb/2 to rhodium` for what the computer sends, and `vdb/2 to computer` for what Rhodium does.

A message is:

| Bytes | What |
| --- | --- |
| 2 | The length of the rest, little-endian |
| Up to 16,384 | What it says, encrypted with ChaCha20-Poly1305 |
| 16 | Its tag |

The nonce is four zero bytes, then how many messages this side has sent before, as 8 bytes, little-endian. It isn't sent, and there's no
additional data. A message that doesn't open ends the connection at once, with nothing said.

## Messages

A message is one line of text without a line feed. Some have more: a line feed, then bytes as they are.

| The computer says | Rhodium answers | |
| --- | --- | --- |
| `install <Name.app>` | `ok`, or `error <reason>` | Begins sending an app. One that was part way is thrown away |
| `file <size> <path>` | Nothing | Begins a file, by its path in the app, with `/` between folders |
| `data` and bytes | Nothing | The next part of the file |
| `commit` | `ok`, or `error <reason>` | Puts the app in place, once every file has arrived and its bundle can be read |
| `launch <Name.app>` | `ok`, or `error <reason>` | Opens the app, or brings it forward |
| `log` | `ok` | Asks for what apps print from now on |
| `listen` | `ok` | The same, with the app each line is from. The last of the two that was asked for counts |
| `next` | `data` and bytes, or `error <reason>` | The next part of [a longer answer](#longer-answers) |
| `agree` | | Only while pairing |
| `bye` | | Ends the connection |
| An empty message | Nothing | Keeps the connection open |

Something Rhodium doesn't know gets `error Rhodium doesn't know <word>`, and the connection goes on.

**While the screen is locked,** everything asked for gets `error the screen is locked`, and the connection goes on. An app that was part way is thrown away,
and the parts of it that are still arriving are ignored without an answer. A computer that says `hello` to connect still can. One that's pairing is told
`error closing the screen is locked`, even part way, since nobody can read the code. A `log` or `listen` that has begun goes on.

**`file` and `data` aren't answered,** so sending an app isn't held up by waiting. The first problem is kept, and `commit` gives it.

**After `log` or `listen`,** Rhodium sends these at any time, between answers too:

- `out <text>`: a line an app printed. It's cut at 2,000 characters, and a line break in it becomes a space.
- `from <identifier> <text>`: the same, after `listen`, when an app's own code printed it. What the system says about an app, such as an
  error that closed it, still comes as `out`.
- `skipped <count>`: how many lines there was no room for, when apps print faster than the connection takes.

### Longer answers

An answer that gives something is `ok <size>`, in bytes. The computer then sends `next`, and gets a part of it in a `data` message, until
it has them all. A part is as much as fits in a message. The next answer that gives something takes the place of one that wasn't
finished.

Rhodium's connection is served by the same thread that draws its desktop, and a send there waits for room. Asking for each part means
there's never more than one on its way, so a computer that stops reading can't stop the desktop.

### Using windows

Each of these answers `ok`, or `error <reason>` when it can't be done. `<window>` is a number from `windows`, or `front`. Names are the
ones in the window's document, and can have spaces, so they come last. An alert's buttons go by what they say.

| The computer says | After a line feed | Does |
| --- | --- | --- |
| `windows` | | Gives a line for each window, the front one first |
| `snapshot <window>` | | Gives what's in a window, a line for each thing |
| `picture <window>` | | Gives a picture of it, in [QOI](https://qoiformat.org), as if nothing were over it. `picture screen` is the whole screen |
| `press <window> <name>` | | Clicks a button or a checkbox, or chooses a menu item |
| `fill <window> <name>` | The text | Clicks a field or an area, and types in place of what's there |
| `append <window> <name>` | The text | The same, after what's there |
| `type <window>` | The text | Types wherever the keyboard is. A line feed is Enter |
| `choose <window> <name>` | The item, by its text or its name | Clicks something in a list, a grid, a popup, swatches, or tabs |
| `open <window> <name>` | The item | Double-clicks something in a list or a grid |
| `slide <window> <value> <name>` | | Drags a slider |
| `click <window> <x> <y> <name>` | | Clicks a point in a region, from its top left corner |
| `key <window> <key>` | | Presses a key, such as `7`, `Enter`, or `Ctrl+S` |
| `printed` | | Gives the latest lines apps printed, up to 200, each in quotation marks |
| `notifications` | | Gives what apps have said, a line each |

- **What an app wrote is in quotation marks,** with its line breaks, quotation marks, and backslashes escaped as JSON has them. So a
  line of a report is always Rhodium's own.
- **Reading changes nothing.** The rest bring the window to the front, and close any menu or drawer that's open over it.
- **A person comes first.** Nothing is used while someone there holds the mouse button down.
- **Only apps' windows, shell screens, alerts, and drawers can be reached.** Rhodium's own alerts and the dock aren't listed.

The words in a report are for reading, and can change. A program that needs one part of it should ask for a command of its own.

## Limits

| What | Most |
| --- | --- |
| Hello, or proving which computer it is | 10 seconds |
| Comparing the codes | 60 seconds |
| Saying nothing | 30 seconds |
| An app | 256 files, and 16 MiB |
| A path, or an app's name | 255 characters |
| Typing in one message | 200 UTF-16 units. `append` and `type` carry on a longer text |
| A text in a snapshot | 4,000 characters, and 200 items of a list |

Rhodium checks a size before it makes room for it. An app is gathered in `/mnt/incoming`, and moves to `/mnt/user/apps` only when it's
whole. If it's cut off or refused, the copy that was there stays.

## Changing it

- **A new command** adds a word to the list after Rhodium's first `ok`, so a computer can tell whether it's there before asking. An
  older Rhodium refuses the command and carries on.
- **Anything about hello, pairing, or sealing** needs a new version. Each side refuses the other's by name, in plain text, so whoever
  is running it can read why.

## Recorded conversations

[`conversations/`](conversations) has whole conversations. A test on each side plays its own part, and every byte has to match.

| A line starting with | Is |
| --- | --- |
| `#` | A note |
| `=` | A name and its value, such as a key. The private keys here were made for the recording, and nothing trusts them |
| `>` | A line the computer sends |
| `<` | A line Rhodium sends |
| `>>` | A message the computer sends: its bytes as they travel, in hexadecimal, then what it says |
| `<<` | A message Rhodium sends |
| `!` | Something that happens on Rhodium, such as an app printing a line |

`RHODIUM_RECORD=<repository> dotnet test --project tests/Rhodium.Common.Tests` records them again after a change that's meant. Run
vdb's tests afterwards, since they're what shows both sides still agree.
