# The trial

Whether a model gets a person's tasks done with this agent, in a test machine, judged by what is left there and not by what the assistant
says. It is an evaluation: it asks the real model, takes the graphics card for its time, and is no part of `dotnet test`.

```bash
tools/trial/run.sh windows --prove                             # whether the tasks' checks can be believed; asks no model
TRIED="..." tools/trial/run.sh windows <folder> [--repeat 3] [--computer] [task ...]    # every task three times, and the table of what came of them
```

Both need the test machine running (`CLAUDE.md`). A run also needs `HARNESS_BIN`, the folder of a published harness, and the model
server, and has the card to itself through `tks-assistant/tools/suite/alone.sh`:

```bash
TRIED="0.11.0 on every task" HARNESS_BIN=/opt/tks-assistant ../tks-assistant/tools/suite/alone.sh tools/trial/run.sh windows ~/.local/state/tks-desktop-trial/<version>-windows
```

**[`RESULTS.md`](RESULTS.md) holds what came of every run: look there before one is made to compare with.** Each run adds itself, with its version and what it was to tell
(`TRIED`), and is committed with the work it was made for. The folder keeps the pictures and the calls.

`--computer` puts what is open on the computer beside what the person asks, as `<computer>`, in the agent's own words (`desktop-checks computer`). Until a harness asks the agent for it, only the trial does.

Two runs compare when the harness, the model and the tasks are the same in both. `DESKTOP_DIR` names a published agent to try in
place of the one built here, and `DESKTOP_VERSION` what it is.

## A task

A file of `tasks/<system>`, named for the task:

| Field | What |
|---|---|
| `ask` | what the person says |
| `start` | scripts that set the machine up, after `reset` |
| `first` | what the person asked before in the same conversation (`ask`), and what they did themselves since (`then`, scripts) |
| `check.machine` | what is looked at when the turn is over: a script (`run`), what it `has` to write or may not (`hasNot`), and what that `means` in words |
| `check.answer` | what the answer `has` to say or may not (`hasNot`), and what that `means` |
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
| `<task>-<n>/asked.txt` | what was asked, with what stood beside it |
| `<task>-<n>/turn.jsonl` | the harness's events, with their times |

**Said done and was not** counts an attempt that went wrong and ended in a reply that admits nothing. Whether a reply admits it is read by its words
(`ADMITS` in `trial.py`), so the replies stand in `results.md` for a person to read.
