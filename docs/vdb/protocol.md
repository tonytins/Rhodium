# The vdb/2 protocol

What a computer and Rhodium say to each other. [The guide](README.md) is for using vdb. This is for changing it, or for writing
another one.

There are two implementations: `Rhodium.Common/Vdb` in C#, and `VdbKit` in Swift. They share no code, only this page and
[the recorded conversations](#recorded-conversations), which both sides' tests play back.

## A connection

Rhodium listens on TCP port 28455 while its desktop shows and vdb is on. It has one connection at a time, and tells a second
one `error closing another vdb is connected`.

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
Rhodium's first message is `ok` and what it can do, now `ok install launch log`. The computer's first message proves it has the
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
5. When it has, and someone has pressed Trust, Rhodium keeps the computer's key and sends `ok install launch log`. The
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

A message is one line of text without a line feed. Only `data` has more: a line feed, then bytes as they are.

| The computer says | Rhodium answers | |
| --- | --- | --- |
| `install <Name.app>` | `ok`, or `error <reason>` | Begins sending an app. One that was part way is thrown away |
| `file <size> <path>` | Nothing | Begins a file, by its path in the app, with `/` between folders |
| `data` and bytes | Nothing | The next part of the file |
| `commit` | `ok`, or `error <reason>` | Puts the app in place, once every file has arrived and its bundle can be read |
| `launch <Name.app>` | `ok`, or `error <reason>` | Opens the app, or brings it forward |
| `log` | `ok` | Asks for what apps print from now on |
| `agree` | | Only while pairing |
| `bye` | | Ends the connection |
| An empty message | Nothing | Keeps the connection open |

Something Rhodium doesn't know gets `error Rhodium doesn't know <word>`, and the connection goes on.

**`file` and `data` aren't answered,** so sending an app isn't held up by waiting. The first problem is kept, and `commit` gives it.

**After `log`,** Rhodium sends these at any time, between answers too:

- `out <text>`: a line an app printed. It's cut at 2,000 characters, and a line break in it becomes a space.
- `skipped <count>`: how many lines there was no room for, when apps print faster than the connection takes.

## Limits

| What | Most |
| --- | --- |
| Hello, or proving which computer it is | 10 seconds |
| Comparing the codes | 60 seconds |
| Saying nothing | 30 seconds |
| An app | 256 files, and 16 MiB |
| A path, or an app's name | 255 characters |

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
