# CLAUDE.md

`trial/README.md` says how the trial is run and what a task is. Here is what fails without saying so.

- **What asks this machine's model server runs through `../tks-assistant/tools/suite/alone.sh`,** `voice-check/run.sh` and
  `grounding/grounding.py` too, though they do not say so. The live assistant lends the graphics card, and stops the model
  server under a run.

## `trial`

- **The first table of `RESULTS.md` is written by `record.py`,** which finds its place by the line under the table's header. Leave
  that line as it is, and add no second table of seven columns: the run would then end with an error and no row. The table
  "Measured without the model" is written by hand.
- **What a task leaves behind is undone in `reset`,** in `tasks/<system>/`. It knows only the programs, folders and settings of the
  tasks there are. Anything else stays for the next task and is taken for the assistant's doing.
- **A check of the machine tells capitals apart, and a check of the answer does not** (`judge` in `trial.py`).
- **The agent built here is not the native one.** Before a version goes to a person's computer, its native build is tried with
  `DESKTOP_DIR` and `DESKTOP_VERSION`.

## `grounding`

- **It reads the agent's words out of the source:** the instructions from `Instructions.cs`, and the descriptions of `look`,
  `click` and its arguments from `DesktopTools.cs` (`words`). The arguments' names and types are written out in
  `grounding.py`, so a change of those is made there too.

## `voice-check`

- **Its agent is `../tks-assistant/tests/Agent.Mcp.Core.Sample` and not this one,** as nothing here is about the desktop. One step
  expects that sample's tool `what_time`.
- It serves the page as it was last built: `voice/CLAUDE.md`.
