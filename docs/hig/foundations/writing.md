# Writing

The system says what happened, and stops. That goes for the desktop, the command shell, Settings, alerts, notifications, and the built-in apps. An app can
have a voice of its own, and a game should, but its errors still say what went wrong. What the system says about an app is always in the system's voice.

Write in Canadian English: `colour`, `centre`, `grey`.

## Saying what happened

- **Say what someone can see, and add only what they can't.** `Dock stopped, and was started again.` explains a flicker, and that's enough.
- **Name the thing.** A name says which one.
- **Leave out jokes, blame, and apologies.** Good news and bad are said the same way, so the words are what matters.
- **Don't have software talk about itself.** `Rhodium noticed that…` is about Rhodium.
- **Use the common word.**
- **Say what a choice would lose.** It's what someone needs to decide.

| Follow | Avoid |
| --- | --- |
| Calculator crashed | Oops! Something went wrong. |
| It needs a name. | Please enter a valid name. |
| There's no Photos | The item could not be found |
| Delete Photos? | Are you sure you want to delete this folder? |
| Everything in it goes too. It can't be undone. | This action is permanent! |
| No notifications | No notifications yet. Check back later! |

## Advice

Leave out tours, tips, and suggestions. A window that needs a tour needs changing, and one tip invites the next. When someone would truly be stuck, one line
can stay. The system has two:

- `Type "help" for a list of commands.` starts the prompt, because an empty one shows nothing to try.
- `A note is called by its first line.` is in an empty note, because nothing else says where its name comes from.

## Capitals and full stops

- **Use title case** for buttons, menu items, tabs, and window titles: `Restore Defaults`.
- **Use sentence case** for labels, descriptions, and questions: `Trusted computers`, `Keep Taskbar?`
- **End a sentence that explains with a full stop,** such as an alert's text. A label, a status line, and an alert's title have none.
- **End a menu item with an ellipsis** when it asks for something more before it acts: `Rename…`. One that only opens a window has none: `Settings`.

## Names

Call the same thing by the same name everywhere.

| Say | For | Not |
| --- | --- | --- |
| Choose, chosen | Picking from a list, a menu, or a row of colours | Select, except for text |
| Open, close | Windows, files, and apps | Launch, dismiss |
| Quit | Ending an app | Exit, kill |
| Turned off | A control that can't be used now | Greyed out, disabled |
| In front, behind | Which window is active | Focused, inactive |
| App | Something that's opened and used | Application, program |
| Folder | A place for files | Directory |
| Computer | A machine, whoever's it is | Host, device, client |
| The command shell | The prompt, on the screen or in Terminal | The shell, the console |
| A shell | Dock or Taskbar, as a way to arrange the desktop | A theme, a layout |
| A shell screen | An interface that fills the screen | A shell |

These are for words people read. Code keeps .NET's names, and a document the format's.

## Where words go

Keep an app's words in its `.cst` tables, so all of them can be read and changed in one place.
