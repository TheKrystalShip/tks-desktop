# tks-desktop

The assistant on a person's own computer, worked by voice. On Windows it is an app: started, it listens, answers aloud and works the
desktop; closed, it is gone with everything it started. Under it is the agent that sees the screen in pictures and uses the mouse, the keyboard,
the windows and the programs, on Windows and on Linux with X11: an MCP server over stdio that the assistant harness starts as its child, in the
person's own signed-in session. What it is for and what the owner decided: `../kgsm-docs/plans/desktop-agent.md`.

## The app

`tks-desktop.exe` with no argument. It is seen as the speaking bubble, at the top of the first monitor in the middle, and the words beside it:

| The bubble | Means |
|---|---|
| faded | the models are loading: nothing is heard yet |
| whole, breathing | it hears |
| moving, with rings | it talks |
| smaller | it hears the person talk |
| with a crossed microphone | muted, or Windows gives it no microphone |

- **The words beside the bubble** are the person's on its left, as they are spoken, gray while they may still change, and in the end as they were heard, and the assistant's on its right: the step it is at and the window it names for it, one segment for each part of its own
  to-do list, and then the sentence it is saying. They come and go by themselves. A side is seen through while the mouse is on it, every click goes through it, and no screenshot has it.
- **Pointing at the bubble** shows the last exchange below it, with a button to copy the answer; while the assistant works, the parts of the job and the keys that stop it.
- **A click on the bubble** mutes the microphone and unmutes it. Asking it aloud to stop listening mutes it too. Saying *Mute*
  leaves the microphone open for *Unmute* alone: what else is said meanwhile goes no further than this computer's own recogniser, and is kept nowhere. **A right click**, the
  icon beside the clock, or the button on the taskbar opens a menu with *Mute microphone*, *Settings* and *Close TKS Assistant*.
- **Settings** is a window of its own, offered once the models are loaded, and what is changed there holds at once: the microphone, the speaker, the
  monitor of the bubble, the words beside it, starting with Windows, how it listens and speaks, the palette, the programs the assistant never uses, what it remembers, and a
  restart. The model is no choice there: `settings.env` names it.
- **Talking over it** lowers its voice at the first sound, brings it back when that was no words, and silences it when it was.
- **Two quick presses of Escape** silence it and cut what it does. The bubble leaves for a moment to say so.
- **Task Manager** shows it as one app, *TKS Assistant*, with everything it runs within.
- **Closing it** ends the model server, the harness, the front, the speech daemon and the agent, also when the app is killed. What the
  agent opened for the person stays open.
- A conversation lasts as long as the app is open. The harness keeps its state in `%LOCALAPPDATA%\tks-assistant`, and the app its own `app.json` and the pages' profile, which has the palette, the
  microphone, the speaker and whether the words show.

Its folder holds everything, and nothing else is installed:

| Path | What | From |
|---|---|---|
| `tks-desktop.exe`, `off-limits.json` | the app and the agent | `scripts/publish-in-vm.sh` |
| `harness\`, `front\` | tks-assistant's two programs | `scripts/publish-in-vm.sh` |
| `voice\`, `voice-page\` | tks-voice's daemon, and the voice page (`voice/`) | `scripts/bundle.sh` |
| `llama.cpp\` | llama.cpp's Windows CUDA release, with its CUDA runtime | downloaded |
| `models\`, `voice-models\` | the files `settings.env` names | downloaded |
| `settings.env` | the settings of every program, from `settings.env.example`; read as the app starts | |
| `logs\` | `app.log` and each program's output, the run before as `.log.1` | |

To install or update: `scripts/publish-in-vm.sh <folder>/build app harness front`, `scripts/bundle.sh <folder>`, and
`scripts/deploy.sh <host> <folder there> <folder>`, which also puts the shortcut on the desktop.

It needs Windows 10 from version 2004, the Edge WebView2 runtime Windows keeps current, and leave for desktop apps to use the microphone.

## What the agent does

- **Tools:** `look`, `look_at_monitor`, `open_app`, `open_address`, `click`, `open_item`
  (a double click), `right_click`, `drag`, `scroll`, `type_text`, `press_keys`, `wait`. Every action answers with
  the screen after it, or says that the screen did not change.
- **It waits for the screen to be still, and no longer.** The picture and the names are taken anew when the screen moved while the names were read. What never rests, such as a
  video, is waited for once, for two seconds, and passed over by the actions after it.
- **It waits for a web page that is loading**, as the browser says it is, for five seconds at most. A page that never ends loading is waited for once.
- **A dialog comes first.** What stands in a cookie notice or another dialog of a page is named to the model before what is behind it. One that opened since the
  model's picture is shown to it before anything behind it is clicked.
- **It adds a line where it is asked to**, at the end of a text or below one of its lines, and finds the place itself.
- **It knows what is open**: the windows, and which is in front, stand beside each message of the person's (`what_is_open`, a tool the harness calls and the model never sees; it takes a harness from 22.1.0). After an action it is told which windows that closed, and which opened out of sight.
- **It brings a window to the front itself** when an action names one that is not, and does nothing when that window does not come.
- **It scrolls by a page**, which it measures: the part of the window that scrolls, how far a notch of the wheel goes there, and how much is left. A page is a little less than what shows, so no line is missed.
- **It reads back what it typed**, where the field says what it holds, and types nothing while the person holds Ctrl, Alt, Shift or the Windows key.
- **On Windows it reads what a window holds by name**, from the program itself (UI Automation), and clicks a thing by its name. What
  has no name, and everything on Linux, is clicked in a box from 0 to 1000 across and down the newest picture. A window that
  is off limits is not asked, and a password is never read.
- **It opens a folder or a document by its path**, and never a program, a script or a shortcut that way.
- **It asks nothing.** There is no confirmation of any kind.
- **Two quick presses of Escape stop it**, from any window. What it is doing is cut at once, keys and buttons it holds are let
  go, the harness cancels its turn and drops what waits behind it, and only something the person asks afterwards is done.
  With nobody listening for the stop, nothing acts. The agent's own Escapes do not count.
- **It never starts on its own:** a call of a turn no person started is refused.
- **Files go to the recycle bin and never past it.** It does not press `Shift+Delete`, answers Windows' question whether to delete for good with Escape alone, and
  deletes nothing while the bin is switched off. A file that is only in OneDrive is left, since Windows does not put it in the bin. On Linux nothing stops a
  click on a menu's "Delete permanently"; the assistant is told not to.
- **It does not use** what stands in `off-limits.json` (below), nor, on Windows, a window that runs as administrator, where the
  person's Escape cannot be heard.
- **The speaking bubble** stands at the lower right of the monitor while it has a task, when no app shows it
  (`../kgsm-docs/decisions/0193-the-speaking-bubble-is-the-same-on-every-surface.md`). It is in no screenshot, and clicks pass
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

The harness offers every agent its `monitor`, which has no use here: the harness beside this agent switches it off
(`Harness__Tools__Defaults__monitor=false`).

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
