# CLAUDE.md

This covers what the whole program shares, with `Stop/`, `Harness/` and `Pages/`. The other folders have a file each.

- **`Program.cs` is two programs.** With `agent` as its only argument, and always on Linux, it is the MCP server the
  harness starts. With anything else on Windows it is the app. While the app is open both run, as two processes, and each
  has an `EmergencyStop` and a keyboard watch of its own. The agent's stop cuts the input. The app's only silences the
  voice and sends the bubble off. A change to what a stop does may be needed in both.
- **In the agent, standard output is the MCP connection.** Whatever else is written there reaches the harness as a broken
  message. Report with `Console.Error`, which the harness keeps in its log, and give a program you start none of this
  one's streams (`DesktopEntries.Start` in `Linux/Common/`).
- **What both programs share reports with `Console.Error`,** as `BubbleThread` and `KeyboardWatch` do. In the app `DesktopApp`
  sends its lines to `app.log`, and only whole ones: `ErrorLog` writes nothing for a `Write` without a line's end.
- **A new `TKS_DESKTOP_` setting** goes into `DesktopSettings.From` and the table in `docs/agent.md`. Under the app it reaches
  the agent when `settings.env` names it, as the harness hands its environment on. The app itself reads none of them: its
  bubble takes the defaults of `DesktopSettings`.
- **What an older harness lacks fails without an error.** One that does not say when a turn has ended leaves the bubble on
  the screen after the first task. When a change needs a newer harness, name its version in `CHANGELOG.md`.

## The emergency stop

- **A handler of `EmergencyStop.Pulled` runs on the thread that hears the keyboard.** It has to return at once and do its
  work elsewhere, as `Work.Stopped` and `DesktopApp` do. While it runs, the next presses wait.
- **`IHands.ReleaseAll` runs under the stop's lock.** It must not wait for anything slow, such as a picture being taken.
- **`StoppedException` is an `OperationCanceledException`.** A `catch` of either, or of `Exception`, around an action hides
  the stop: nothing more is pressed, but the model is not told and its turn goes on. `Operator` turns only its own
  `NotDone` into an answer.
- **The stop compares two clocks:** when the turn began, by the harness's, and when the stop was pulled or this program
  started, by this computer's. On one computer they are the same. With a harness on another machine, as in the trial, a
  difference between them refuses good calls with the words of a stop nobody pulled, or, where the harness's clock is ahead,
  lets calls through after a stop that was pulled. So the stop is tried by `tests/Checks`, on one computer, and never through the trial.
