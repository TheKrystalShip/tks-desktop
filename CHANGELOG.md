# Changelog

## 0.2.0

- Linux with X11: the agent works an X session as it works Windows, the emergency stop and the bubble included.
- What is off limits is a file, `off-limits.json`: programs, windows and tools, changed without a new build. The settings
  `TKS_DESKTOP_TERMINALS` and `TKS_DESKTOP_CHAT_TITLE` are gone; both are entries of the file.
- An action's effect is told against the picture the model has: a program that was slow to answer is seen with the next action.

## 0.1.0

- The agent: it sees the screen, points, types, switches windows and starts programs, with two presses of Escape as the
  emergency stop and the speaking bubble on the desktop while it works.
