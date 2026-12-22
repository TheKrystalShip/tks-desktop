# tks-desktop

The agent that works a person's desktop for them, on Windows and on Linux with X11: it sees the screen in pictures, and uses the mouse, the keyboard,
the windows and the programs. It is an MCP server over stdio that the assistant harness starts as its child, in the
person's own signed-in session. What it is for and what the owner decided: `../kgsm-docs/plans/desktop-agent.md`.

## What it does

- **Tools:** `look`, `look_at_monitor`, `list_windows`, `switch_window`, `open_app`, `open_address`, `click`, `open_item`
  (a double click), `right_click`, `drag`, `scroll`, `type_text`, `press_keys`, `wait`. Every action answers with
  the screen after it, or says that the screen did not change.
- **On Windows it reads what a window holds by name**, from the program itself (UI Automation), and clicks a thing by its name. What
  has no name, and everything on Linux, is clicked in a box from 0 to 1000 across and down the newest picture. A window that
  is off limits is not asked, and a password is never read.
- **It opens a folder or a document by its path**, and never a program, a script or a shortcut that way.
- **It asks nothing.** There is no confirmation of any kind.
- **Two quick presses of Escape stop it**, from any window. What it is doing is cut at once, keys and buttons it holds are let
  go, the harness cancels its turn and drops what waits behind it, and only something the person asks afterwards is done.
  With nobody listening for the stop, nothing acts. The agent's own Escapes do not count.
- **It never starts on its own:** a call of a turn no person started is refused.
- **It does not use** what stands in `off-limits.json` (below), nor, on Windows, a window that runs as administrator, where the
  person's Escape cannot be heard.
- **The speaking bubble** stands at the lower right of the monitor while it has a task
  (`../kgsm-docs/decisions/0193-the-speaking-bubble-is-the-same-on-every-surface.md`). It is in no screenshot, and clicks pass
  through it.

## Settings

Environment variables, given by the harness in `Assistant:Agents:<id>:Environment`:

| Variable | Default | |
|---|---|---|
| `TKS_DESKTOP_HARNESS` | `http://127.0.0.1:8082` | where the harness listens |
| `TKS_DESKTOP_AGENT` | `desktop` | the id the harness knows this agent by |
| `TKS_DESKTOP_PICTURE` | `3840x2160` | the size a screenshot is made to fit; the harness scales it to the size its model reads |
| `TKS_DESKTOP_ACCENT` | `#40A0C0` | the bubble's colour |

The harness offers every agent its `monitor`, which has no use here: the harness beside this agent switches it off
(`Harness__Tools__Defaults__monitor=false`).

## What is off limits

`off-limits.json`, beside the program, lists the programs and windows the agent does not use and the tools it goes without; it
says itself what each part means. As it comes, it holds terminals and the page the person talks to the assistant on. To change
it, copy it to `%APPDATA%\tks-desktop\` on Windows or `~/.config/tks-desktop/` on Linux and edit the copy, which is then read in
its place. A change takes a restart of the assistant and no new build. A list that does not read keeps the agent from
starting, and the harness's log names what is wrong with it.

## Where it runs

- **Windows 10** from version 2004, never as administrator.
- **Linux in an X11 session**, with a window manager that keeps the common hints (`_NET_ACTIVE_WINDOW`, `_NET_CLIENT_LIST`), as
  i3 does. Under a compositor the bubble is see-through; without one it is cut to its outline. X keeps no window out of
  a picture of the screen, so the bubble goes clear for the moment one is taken.
- **Not under Wayland**, where it says so and ends: each compositor has its own way to be seen, worked and listened to.
- **Not on macOS**, for which it has no `Platform`.
