# tks-desktop

The agent that works a person's Windows desktop for them: it sees the screen in pictures, and uses the mouse, the keyboard,
the windows and the programs. It is an MCP server over stdio that the assistant harness starts as its child, in the
person's own signed-in session. What it is for and what the owner decided: `../kgsm-docs/plans/desktop-agent.md`.

## What it does

- **Tools:** `look`, `look_at_monitor`, `list_windows`, `switch_window`, `open_app`, `open_address`, `click`, `open_item`
  (a double click), `right_click`, `drag`, `scroll`, `type_text`, `press_keys`, `wait`. Points run from 0 to 1000 across and
  down the newest picture. Every action answers with the screen after it, or says that the screen did not change.
- **It asks nothing.** There is no confirmation of any kind.
- **Two quick presses of Escape stop it**, from any window. What it is doing is cut at once, keys and buttons it holds are let
  go, the harness cancels its turn and drops what waits behind it, and only something the person asks afterwards is done.
  With nobody listening for the stop, nothing acts. The agent's own Escapes do not count.
- **It never starts on its own:** a call of a turn no person started is refused.
- **It does not use** a window that runs as administrator (the person's Escape cannot be heard there), the page the person
  talks to it on, or, unless a setting allows it, a terminal.
- **The speaking bubble** stands at the lower right of the monitor while it has a task
  (`../kgsm-docs/decisions/0193-the-speaking-bubble-is-the-same-on-every-surface.md`). It is in no screenshot, and clicks pass
  through it.

## Settings

Environment variables, given by the harness in `Assistant:Agents:<id>:Environment`:

| Variable | Default | |
|---|---|---|
| `TKS_DESKTOP_HARNESS` | `http://127.0.0.1:8082` | where the harness listens |
| `TKS_DESKTOP_AGENT` | `desktop` | the id the harness knows this agent by |
| `TKS_DESKTOP_TERMINALS` | `false` | whether it may use a terminal |
| `TKS_DESKTOP_CHAT_TITLE` | `Assistant` | the title of the chat's page, which it never uses |
| `TKS_DESKTOP_PICTURE` | `1600x1200` | the size a screenshot is made to fit |
| `TKS_DESKTOP_ACCENT` | `#40A0C0` | the bubble's colour |

It runs on Windows 10 version 2004 or later, never as administrator. The harness's schedules, monitors and events are switched
off for it.
