# Changelog

## 0.4.0

- **"The screen did not change" is not said to be a failure:** `press_keys` says that copying and saving often show nothing,
  and `open_app` and `open_address` that nothing is shown yet, to wait, and not to open it again; the same one is not started twice.
- **A program is opened by the name the list of programs writes**, its sort in brackets included: `Mousepad (Text Editor)`.
- `scroll` and `wait` say when they did less than was asked: 20 notches and 15 seconds are the most one call does.

## 0.3.0

- **A click names a box, not a point:** `click`, `open_item` and `right_click` take `box_2d`, `[y1, x1, y2, x2]` from 0 to
  1000 on the newest picture, the form Gemma is trained to answer in, and press its middle. On 88 marked places of real
  4K screenshots a box and a point hit as often; a box that misses, misses by less than half as far.
- **A screenshot is handed over whole:** up to 3840x2160 by default (`TKS_DESKTOP_PICTURE`), so the harness does the only
  scaling, to a size the model is trained on.
- `tools/grounding` measures how well a model points at things on screenshots of a real desktop.

## 0.2.0

- Linux with X11: the agent works an X session as it works Windows, the emergency stop and the bubble included.
- What is off limits is a file, `off-limits.json`: programs, windows and tools, changed without a new build. The settings
  `TKS_DESKTOP_TERMINALS` and `TKS_DESKTOP_CHAT_TITLE` are gone; both are entries of the file.
- An action's effect is told against the picture the model has: a program that was slow to answer is seen with the next action.

## 0.1.0

- The agent: it sees the screen, points, types, switches windows and starts programs, with two presses of Escape as the
  emergency stop and the speaking bubble on the desktop while it works.
