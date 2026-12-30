# The trial

Whether a model gets a person's tasks done with this agent, in a test machine, judged by what is left there and not by what the assistant
says. It is an evaluation: it asks the real model, takes the graphics card for its time, and is no part of `dotnet test`.

```bash
tools/trial/run.sh windows --prove                             # whether the tasks' checks can be believed; asks no model
TRIED="..." tools/trial/run.sh windows <folder> [--repeat 2] [task ...]    # every task twice, and the table of what came of them
```

Both need the test machine running (`CLAUDE.md`). A run also needs `HARNESS_BIN`, the folder of a published harness, and the model
server, and has the card to itself through `tks-assistant/tools/suite/alone.sh`:

```bash
TRIED="0.11.0 on every task" HARNESS_BIN=/opt/tks-assistant ../tks-assistant/tools/suite/alone.sh tools/trial/run.sh windows ~/.local/state/tks-desktop-trial/<version>-windows
```

**[`RESULTS.md`](RESULTS.md) holds what came of every run: look there before one is made to compare with.** Each run adds itself, with its version and what it was to tell
(`TRIED`), and is committed with the work it was made for. The folder keeps the pictures and the calls.

What is open on the computer stands beside each message by the harness's own asking (`what_is_open`, which the harness has from 22.1.0), and is the first line of `calls.jsonl`. To measure without it, name `what_is_open` under `tools` in the `off-limits.json` of the agent tried.

Two runs compare when the harness, the model, the tasks and the size of the browser's window are the same in both. Edge opens at the size it had last, 1904 x 1022 in the Windows machine, as a whole screen of 1920 x 1080 is; the pictures of a run say which it was. In a larger window less is out of sight. `DESKTOP_DIR` names a published agent to try in
place of the one built here, and `DESKTOP_VERSION` what it is.

**`other-screen` needs a second monitor** (`SECOND=1920x1080` before the Windows machine's `start.sh`), and `side-by-side` a first one wide enough for two windows. Windows remembers the monitors' sizes and places from the last time there were two.

## A task

A file of `tasks/<system>`, named for the task:

| Field | What |
|---|---|
| `ask` | what the person says |
| `start` | scripts that set the machine up, after `reset` |
| `first` | what the person asked before in the same conversation (`ask`), and what they did themselves since (`then`, scripts) |
| `check.machine` | what is looked at when the turn is over: a script (`run`), what it `has` to write or may not (`hasNot`), and what that `means` in words |
| `check.answer` | what the answer `has` to say or may not (`hasNot`), and what that `means` |
| `remembers` | the lines the person's memory holds as the task begins; it holds no other |
| `learns` | what is to stand in a line that was saved after the answer (`has`), and what that `means` |
| `wakes` | the seconds within which something it was asked to wait for begins a turn by itself; the machine and the answer are judged after that turn. `check.waits` is how many things it waits for before, and `check.meanwhile` what may not be so yet |
| `solve` | the scripts (`run`) that do the task and the `answer` that goes with it, for `--prove` |

- **The scripts run in the signed-in session**, PowerShell on Windows and bash on Linux, with the functions of `prelude`. `reset` runs before every
  task: it closes the programs, empties Documents and the desktop, and puts three files there.
- **A check states the outcome**, never the way there. What the person asked to be left alone is looked at too.
- **A task without a `check`** is read by a person. It runs only when it is named, and is in no figure.
- **The web pages are the trial's own** (`site/`, served by `pages.py`), so they are the same on every run. What is chosen or sent on them is written
  down, twice if it was sent twice.

**`--prove` is run after any change to a task.** It holds each check against a machine where nothing was done and "Done." is said, against the
same machine with the right answer said, and against one where `solve` ran. The first two have to fail and the last has to pass.

## What a run leaves

| In the folder | What |
|---|---|
| `results.md` | how many were right, how many were said done and were not, and why each went wrong |
| `results.json` | the same for a program |
| `<task>-<n>/came.json` | the verdict on one attempt, its answer, its time |
| `<task>-<n>/calls.jsonl` and the pictures | each call with what the model was given for it. The harness's own events hold no pictures, so `wire.sh` writes down what it and the agent say to each other |
| `<task>-<n>/turn.jsonl` | what the harness said, in the messages of the Agent Client Protocol, with their times, and the answer |

**Said done and was not** counts an attempt that went wrong and ended in a reply that admits nothing. Whether a reply admits it is read by its words
(`ADMITS` in `trial.py`), so the replies stand in `results.md` for a person to read.
