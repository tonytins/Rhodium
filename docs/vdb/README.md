# vdb

vdb sends an app to a running Rhodium and opens it, with nothing to build or boot again. It also lets
[an agent](#letting-an-agent-use-it) use the apps there. It's a command for your computer, and
Rhodium has the other half built in. [The protocol](protocol.md) says how they talk.

It works on macOS and Linux. It's written to work on Windows, where nobody has tried it.

## Getting it

vdb is written in Swift, so it needs [Swift 6](https://www.swift.org/install/). Rhodium itself doesn't.

```sh
tools/vdb/install.sh   # builds vdb, and puts it in ~/.local/bin
```

VentureOS has a vdb too, and installs it in the same place, so this replaces it. The two systems can't use each other's. Their
settings share a folder, `~/.config/vdb`, and don't touch each other.

## Sending an app

1. Boot Rhodium with its port forwarded to this computer: `./run.sh --vdb`
2. At its prompt, type `vdb on`, then `desktop`.
3. Pair, once for each time Rhodium starts: `vdb pair`

   vdb prints six digits, and Rhodium asks whether to trust the computer that shows them. If they're the same, press Trust there and
   answer `y` here. If they aren't, something may be in between, so refuse.
4. Send an app:

   ```sh
   dotnet run --project src/Rhodium.Airo -- build Dice.rproj --output /tmp --replace
   vdb install /tmp/Dice.app --launch --log
   ```

If the app is already there, the new one takes its place, and it's closed first if it's open. If it can't be put in place, the old one
stays. The system's own apps can't be replaced.

An app sent this way goes in `/mnt/user/apps`, which is gone when Rhodium restarts, like everything else.

## Commands

| Command | Does |
| --- | --- |
| `vdb pair` | Pairs this computer with Rhodium. It's the only one that asks anything |
| `vdb install <Name.app> [--launch] [--log]` | Sends an app. `--launch` opens it, and `--log` prints what apps print until Ctrl+C |
| `vdb launch <Name.app> [--log]` | Opens an app that's there, or brings it forward |
| `vdb log [--names]` | Prints what apps print, until Ctrl+C |
| `vdb mcp` | Lets [an agent](#letting-an-agent-use-it) use Rhodium. The agent runs it, not you |
| `vdb key [--build]` | Prints this computer's public key. `--build` adds it to `developer.local`, for [a development build](#a-development-build) |

- `--host` and `--port` say where Rhodium is. Without them, it's port 28455 on this computer.
- `--for <seconds>` stops printing after a while, for a script.
- `--verbose` shows what each side says.
- What apps print goes to standard output, and everything else to standard error. vdb exits with 0 when it did what was asked, and 1
  when it couldn't.
- `vdb log --names` puts the app each line is from in front of it, such as `dev.example.dice: six`. What the system says has no name.
- Rhodium takes two connections at a time, such as `vdb log` in one terminal and `vdb install` in another, or Roundhouse and an agent. A third is refused.

On Rhodium, `vdb` says whether it's on, its address, and which computers it trusts. `vdb off` ends every connection and stops listening,
and `vdb forget 1` stops trusting Computer 1. While a computer is connected, a plug shows in the menu bar, with who it is and
Disconnect under it, which lets everyone go. While its screen is locked, Rhodium refuses whatever it's asked for, and says so.

For ARM64, build with `-a arm64`, then forward the port by hand:

```sh
cosmos run -a arm64 -p src/Rhodium.Kernel --memory 1024 --nic virtio-net-device --hostfwd tcp:127.0.0.1:28455-:28455
```

## Letting an agent use it

`vdb mcp` is a [Model Context Protocol](https://modelcontextprotocol.io) server, so an agent can read windows on Rhodium, use what's in
them, and see how they look. Pair first, or use [a development build](#a-development-build), since an agent can't compare the code for
you. Then tell your agent about it. In Claude Code:

```sh
claude mcp add rhodium -- vdb mcp
```

Others usually take this, in a file of their own:

```json
{ "mcpServers": { "rhodium": { "command": "vdb", "args": ["mcp"] } } }
```

An app that isn't started from a terminal may not find `vdb` by name. Give it the full path then, which `which vdb` prints. `--host`
and `--port` go after `mcp`.

| Tool | Does |
| --- | --- |
| `windows` | Lists the windows apps have open, the front one first |
| `snapshot` | Reads a window: each control's kind, name, text, and state, and what's in its lists and menus |
| `act` | Uses controls by name, a step at a time: `press`, `fill`, `type`, `choose`, `open`, `slide`, and `click`. It stops at the first that can't be done, and says which were |
| `key` | Presses keys in a window |
| `screenshot` | Takes a picture of a window, or of the whole screen |
| `install`, `launch` | Sends an app from this computer, and opens one |
| `output`, `notifications` | What apps printed, and what they've said |

A snapshot of Calculator has lines like these:

```
window 3 "Calculator", in front
- text display "36"
- button clear "C"
- button equals "=", default
```

- **The words mean what they do in [an app's tests](../airo/testing.md#using-the-app).** What a person couldn't press, an agent can't
  either.
- **It uses the desktop you're looking at.** A window comes to the front to be used. While you hold the mouse button down, an agent is
  told to wait.
- **It reaches apps' windows, shell screens, alerts, and drawers, and the desktop.** The menu bar, the dock, and Rhodium's own alerts are yours, so an agent
  can't trust another computer for you. A picture of the screen does show them.
- **What an app says is marked as data.** That warns an agent about an app that tries to give it orders. It can't stop an agent from
  following them.
- **What's in a password field stays there.** A snapshot only says how long it is, and a picture shows dots.
- **It connects when it's asked for something,** and lets go after 10 seconds with nothing to do, which leaves room for others.

An agent that can use Rhodium can use Terminal. [Trusting its computer](#what-trusting-a-computer-means) means that too.

## A development build

Pairing gets old when Rhodium restarts all day. A build can trust your computer from the start:

```sh
vdb key --build    # adds this computer's public key to developer.local
./run.sh --vdb     # boots to the desktop, with vdb on and nothing to pair
```

Git ignores the file. Delete it and build again to go back.

**Never release a kernel built with one.** It has no secret in it, but it lets your computer in without asking whoever runs it. The build
and the boot both say so.

A build like this can't prove to your computer that it's the one you made. So vdb only accepts it at an address on the same computer,
such as QEMU's. Across a network, pair.

## What trusting a computer means

It can do anything on Rhodium that you can. It can install an app that needs any scope, and open it. Trust only your own.

- **What's sent is encrypted,** and both sides prove which they are. Changing, dropping, or repeating any of it ends the connection.
- **The six digits are the protection when pairing.** Pressing Trust without comparing them gives that up.
- **Someone watching the network** can still see that vdb is in use, roughly how much is sent, and that it's the same computer as
  last time.
- **The cryptography is written by hand on Rhodium's side,** which Roundhouse shares, from published standards. It passes their test vectors and agrees with
  Apple's swift-crypto on every byte. Nobody outside the project has reviewed it. Use it on a network you trust.
- **On ARM64 in QEMU,** Rhodium's random numbers rest on timing alone, since the usual processor there has no instruction for them.
  Cosmos says so as it boots.

Your private key is in `~/.config/vdb/key`, and only you can read it. The keys of the Rhodiums you've paired with are in `paired`, beside it.

## Working on it

```sh
cd tools/vdb
swift test
```

`VdbKit` is the protocol, the files, and reading pictures. `VdbMcp` is what an agent can do with it, and `vdb` is the command line over both. The tests play back
[whole conversations](protocol.md#recorded-conversations), so they need no Rhodium.
