# CLAUDE.md

- **A member of `IDesktop` with a body compiles on a system that never wrote it,** and answers "nothing" or "no" there with
  no error. X11 takes all of these defaults but `Glance`'s. Give a new member a body only when that answer is right for a system
  without it. Then look at `WindowsDesktop`, `XDesktop` and the tests' `FakeDesktop`, one by one.
- **`Capture` is the picture for the model, and `Glance` is for comparing.** On X11 `Capture` takes the bubble off the screen
  and waits for what was under it to be drawn. In a loop, it would make the bubble flicker and slow each pass down.
- **Words of a title or a page are cleaned before the model reads them, in a block or in an answer:** `ComputerState.Plain` for a
  window's title or a dialog's, `OnScreen`'s `OneLine` for a name. A web page chooses its own title, and could otherwise close
  `<computer>` or open an `<on_screen>` of its own. Whoever looks a window up by its title compares both sides
  after `Plain`, since that is how the model saw it.

## `ComputerState.Beside`

The harness puts this text beside every message of the person's (`../kgsm-docs/reference/assistant-mcp.md`, "Lines beside a
message").

- **What plays is asked for within 300 ms,** and left out when a program does not answer by then.
- **Its length has a limit that shows no error.** The harness cuts it at the last line break that fits, and all the windows
  but the front one stand on one line. Past the limit that whole line is lost, and the closing `</computer>` with it.
  `Most` and `LongestTitle` keep the text under it.
- **It has one second,** or the turn goes on without it. So it asks for windows only, and never for what stands in one.
- **The words of `Meaning` were chosen by measuring.** Without them the model worked the computer to answer questions that
  need no screen. Stricter ones kept it from saving what the person was writing. A change is tried on `save-this`,
  `no-screen` and `no-screen-2` of the trial, and the wordings that were dropped are in `tools/trial/RESULTS.md`.
