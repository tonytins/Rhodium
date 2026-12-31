# airo

airo builds an app and runs its tests, on the computer you're making it on. There's nothing to boot. It needs the
[.NET 10 SDK](https://dotnet.microsoft.com/download), and isn't released yet, so it runs from this repository:

```sh
dotnet run --project src/Rhodium.Airo -- test apps/Calculator.rproj
dotnet run --project src/Rhodium.Airo -- build apps/Calculator.rproj --output ~/Desktop
```

## A project

An app is made in a folder named `Name.rproj`:

```
Dice.rproj/
  App/          becomes Dice.app/Contents/
    Info.xml
    Lua/main.lua
    Resources/main.uix
  Tests/        stays behind
    rolling.lua
```

The `.app` is named after the project's folder. What people see is the name in `Info.xml`.

## `airo build <project> --output <folder> [--replace]`

Builds the `.app`, then reads its `Info.xml` as Rhodium does, and prints where it is. `-o` is short for `--output`, and
the folder is made if it isn't there.

- It won't replace an `.app` that's there already unless `--replace` says to. If the new one can't be built, the old one
  stays.
- It doesn't run the app, so a mistake in its Lua or its `.uix` isn't found here. A test finds those as soon as it opens
  the app.
- An attribute in `Info.xml` that Rhodium doesn't know is skipped, and mentioned, since it may be a typo.

[vdb](../vdb/README.md) sends an `.app` to a running Rhodium. The built-in ones, in `apps/`, are built into the kernel.

## `airo test <project>`

Runs [the project's tests](testing.md), and prints a line for each:

```
pass Tests/rolling.lua: Rolls between 1 and 6
fail Tests/rolling.lua: Counts the rolls: Tests/rolling.lua:12: expected "2", got "1"
1 passed, 1 failed
```

When the app is what failed, the reason starts with `the app failed`, and names the file and line as they are in the project, such as `App/Lua/main.lua:118`.

`--shell taskbar` runs them with the desktop arranged as Taskbar, in place of `dock`. An app isn't told
[which it's in](../interface/README.md#the-two-shells), so its tests should pass in both.

## In a script

airo never asks anything. What it made, or how the tests went, is on the output. Everything else, such as a mistake on
the command line or what a test prints, is on the error output. It exits with 0 when it did what was asked and every test
passed, and 1 when it didn't.
