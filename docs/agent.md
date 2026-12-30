# How the agent works

Under the app is an agent that sees the screen in pictures and uses the mouse, the keyboard, the windows and the programs, on Windows and on Linux with X11. It is an MCP server over stdio that the assistant harness of [tks-assistant](https://github.com/TheKrystalShip/tks-assistant) starts as its child, in the person's own signed-in session.

## What the agent does

- **Tools:** `look`, `look_at_monitor`, `open_app`, `open_address`, `click`, `open_item`
  (a double click), `right_click`, `drag`, `scroll`, `type_text`, `press_keys`, `arrange_window` (on Windows), `close_window`, `wait`, `media`,
  `capture`, `paste`, `under_way` and `reply`. Every action answers with
  the screen after it, or says that the screen did not change.
- **It waits for the screen to be still, and no longer.** The picture and the names are taken anew when the screen moved while the names were read. What moved while the model
  was reading, such as a video or a progress bar, is passed over, and what begins to move is told apart from a window on its way within some six tenths of a second.
- **Windows tells it when a window opens, closes, comes to the front or changes its title, and when a menu does.** What it waits for goes on then, and what is open is asked of Windows
  anew each time. Windows has no word for a program that has finished drawing, so the picture is still looked at until it rests.
- **An address that is open in a tab is shown there** and not opened a second time, in Firefox, Edge and Chrome on Windows: the agent searches the browser's open tabs for it from the address bar.
- **What fits a message out of the person's folders stands beside it,** each passage under its file's whole path, which `open_item` takes.
- **What worked is remembered:** after a request of three actions or more the harness asks for the shortest way and saves it as a line of the person's memory, which they see and delete in the settings.
- **A menu that is open is shown and read alone**, and nothing behind it is waited for. What the window behind it holds can be clicked all the same.
- **It asks what plays to pause, to go on or to skip**, through the system and without the program's window (`media`), and answers with what the program says then. What plays stands beside
  each message of the person's. What Windows is not told of, it clicks.
- **It knows what goes on by itself** (`under_way`): the downloads of the browsers, by the file each writes while one goes on, in the Downloads folder and in the folders chosen in the browsers themselves, and the games Steam downloads, by Steam's own file for each. The harness's `monitor` waits for one of them. The system tells the agent when such a file
  is renamed or written, and the agent tells the harness to look. Chrome and Edge may keep a download's name to themselves until its end; then the one that has none is the one that was named. Only names, sizes and those settings are read.
- **It captures the screen for the person** (`capture`), as a picture, an MP4 without sound or a GIF, into their Pictures or Videos. The model says how much: what the person looks at, the whole window, the monitor or a part. Only for a part does it give a box, which is taken for the picture or the table that shares its edges. An outline
  round it, the rest of the monitor darker and a red dot on the bubble show the person what is taken, and are in no capture.
- **It has a clipboard of its own**, on Windows. The last ten things it selected, copied or captured go in by themselves, a document it opened by its path too, and are there after a restart. They are listed beside each message, and `paste` puts one of them, a file by its path or what the person copied themselves where the cursor is, into a field or below a line. Of the person's clipboard the list says only what sort of thing it holds. The person's clipboard is borrowed for it and given back.
  `Ctrl+C` leaves what it copied on the person's, unless it is pasted in the same request. `Ctrl+V`, or a program's own button to paste, gives the newest thing of the request, and else what the person copied.
- **It is told how common things are done in the window it works in**, on Windows: a short note for file managers, browsers and text documents (`src/Desktop/Notes`), once in a request for each kind. An editor nobody named is known by the large field it is made of.
- **It knows what happens by itself** (`under_way` with `what` as one of `program_ends`, `window_opens`, `window_closes`, `wants_attention`, `playing_ends`, `call_begins`, `call_ends`, `person_back`). The system tells of a program's end, of windows and on Windows of attention; the rest is looked at once a second, and only while something is waited for. A call is a program that uses the microphone, and it is over once that is free for ten seconds; a video that is
  paused is not over; the person is back with the first movement after a minute without one that is not the assistant's.
- **It knows what comes to the computer** (`new_file`, `drive_connected`, `headset_connected`, `battery_reaches`, `internet_back`, `printing_ends`), looked at once a second and only while something is waited for. A folder is found by its name among the person's own and up to a few levels below them, and is read when the system says that something changed there; a file is new once it has stood still for two seconds and no program writes it. A drive is told once the system has opened it, or after six seconds without. On Linux the kernel tells of drives and the battery, the sound server of headsets, CUPS of what is printed, and NetworkManager of the internet; without NetworkManager a way out of the local network counts as the internet.
- **It knows the notifications** (`under_way` with `what='message'`): it answers with the newest first, and a wait of the harness's `monitor` for the same call is over once a newer one has come, each time where that is asked for. On Windows the agent reads Windows' own list of them once a second, on Linux it hears them on the session's bus. Whose
  may be seen stands in `choices.json`. The app keeps them and tells the agent over a pipe; an agent without the app keeps its own.
- **It answers who wrote** (`reply` with `person` and `text`), out of the notifications it knows. The model says whom and what, and the tool does the rest: it clicks the notification in Windows' own list, knows the chat by the window's title or the field's name and by the message that stands in it, types, presses Enter, and says that it was sent once the field is empty and the text stands in the chat. A chat that no notification led to has to show both the name and the message. While an answer is not sent, `type_text` refuses its words. At the end the window from before is in front again, also after an answer that was not sent, unless the person is at the computer.
- **It waits for a web page that is loading**, as the browser says it is, for five seconds at most. A page that never ends loading is waited for once.
- **A dialog comes first.** What stands in a cookie notice or another dialog of a page is named to the model before what is behind it. One that opened since the
  model's picture is shown to it before anything behind it is clicked.
- **It adds a line where it is asked to**, at the end of a text or below one of its lines, and finds the place itself.
- **It knows what is open**: the windows, and which is in front, stand beside each message of the person's (`what_is_open`, a tool the harness calls and the model never sees; it takes a harness from 22.1.0). With more than one monitor it is told which each window is on. After an action it is told which windows that closed, and which opened out of sight.
- **It brings a window to the front itself** when an action names one that is not, and does nothing when that window does not come.
- **It minimizes, maximizes, restores and places a window** in a half, a quarter or the middle of the screen, and moves it to another monitor, of however many there are. There it stands in the middle at the size it has, made smaller only when it would
  not fit, and one that filled its monitor fills the next. The agent asks Windows for it and looks where the window came to stand, so a monitor's size and scale do not matter. On Linux the window manager places the windows.
- **It closes a window with `close_window` alone**, which asks the program as its button does, so that it can ask about what is not saved. `Alt+F4` is never pressed. After one window is closed the next is held back once.
- **It scrolls by a page**, which it measures: the part of the window that scrolls, how far a notch of the wheel goes there, and how much is left. A page is a little less than what shows, so no line is missed.
- **It reads back what it typed**, where the field says what it holds, and types nothing while the person holds Ctrl, Alt, Shift or the Windows key.
- **On Windows it reads what a window holds by name**, from the program itself (UI Automation), and clicks a thing by its name. What
  has no name is clicked in a box from 0 to 1000 across and down the newest picture. A description that is no name is taken for what stands in its box, when they have a word in common and nothing else fits it better. A window that
  is off limits is not asked, and a password is never read.
- **It opens a folder or a document by its path**, and never a program, a script or a shortcut that way.
- **It asks nothing.** There is no confirmation of any kind.
- **Two quick presses of Escape stop it**, from any window. What it is doing is cut at once, keys and buttons it holds are let
  go, the harness cancels its turn and drops what waits behind it, and only something the person asks afterwards is done.
  With nobody listening for the stop, nothing acts. The agent's own Escapes do not count.
- **It acts by itself only on what was asked for in advance:** a turn that no person started does what they asked to have done once something is over, after their mouse and keyboard have been still for four seconds. Any other is refused.
- **Files go to the recycle bin and never past it.** It does not press `Shift+Delete`, answers Windows' question whether to delete for good with Escape alone, and
  deletes nothing while the bin is switched off. A file that is only in OneDrive is left, since Windows does not put it in the bin. On Linux nothing stops a
  click on a menu's "Delete permanently"; the assistant is told not to.
- **It does not use** what stands in `off-limits.json` (below), nor, on Windows, a window that runs as administrator, where the
  person's Escape cannot be heard.
- **The speaking bubble** stands at the lower right of the monitor while it has a task, when no app shows it
  . It is in no screenshot, and clicks pass
  through it.

## The agent's settings

The program is the agent when it is started as `tks-desktop agent`, and always on Linux. Environment variables, given by the harness in `Assistant:Agents:<id>:Environment`:

| Variable | Default | |
|---|---|---|
| `TKS_DESKTOP_HARNESS` | `http://127.0.0.1:8082` | where the harness listens |
| `TKS_DESKTOP_AGENT` | `desktop` | the id the harness knows this agent by |
| `TKS_DESKTOP_PICTURE` | `3840x2160` | the size a screenshot is made to fit; the harness scales it to the size its model reads |
| `TKS_DESKTOP_ACCENT` | `#40A0C0` | the bubble's colour |
| `TKS_DESKTOP_BUBBLE` | `on` | `off` where the app shows the bubble |

The waiting itself is done by the harness's `monitor`, which calls `under_way`.

## What is off limits

`off-limits.json`, beside the program, lists the programs and windows the agent does not use and the tools it goes without; it
says itself what each part means. As it comes, it holds terminals and the page the person talks to the assistant on. To change
it, copy it to `%APPDATA%\tks-desktop\` on Windows or `~/.config/tks-desktop/` on Linux and edit the copy, which is then read in
its place. A change takes a restart of the assistant and no new build. A list that does not read keeps the agent from
starting, and the harness's log names what is wrong with it.

What the person chooses under *Programs* in the app's settings stands in `choices.json` in that same folder: the programs they added, and
whether terminals stay off limits. The agent reads it as each request begins, so it needs no restart. While it does not read, what was chosen
before still holds, and a start is refused as with the list. The app's settings window is off limits always.

## Where it runs

- **Windows 10** from version 2004, never as administrator.
- **Linux in an X11 session**, with a window manager that keeps the common hints (`_NET_ACTIVE_WINDOW`, `_NET_CLIENT_LIST`), as
  i3 does. Under a compositor the bubble is see-through; without one it is cut to its outline. X keeps no window out of
  a picture of the screen, so the bubble goes clear for the moment one is taken.
- **Not under Wayland**, where it says so and ends: each compositor has its own way to be seen, worked and listened to.
- **Not on macOS**, for which it has no `Platform`.
