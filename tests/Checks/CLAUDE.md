# CLAUDE.md

- **`run.sh` deletes the results folder it is given before it starts.** Name a new one, never one that holds anything.
- **A `CHECKS_ONLY` that names no check runs nothing and reports `ALL GOOD`.** The name is the first argument of `Check`, spaces
  included. Look for its `---` line in `checks.txt`.
- **On Linux two checks fail when they run alone.** `workspaces and switching` needs the editor that `the editor` opened, and
  `the pointer` the file manager that `workspaces and switching` left in front. The others open what they need, and a new
  one does too.
- **A check that needs something done from outside** (a picture of the machine's display, a key on its real keyboard) writes a
  file with `Bench.Signal`, and `run.sh` watches for that file. Add both halves.
- **The emergency stop is tried with the machine's own keyboard,** through QEMU. On Linux the agent passes over what `xdotool`
  presses.
- **The build here is not the native one,** and nothing here starts the app (`src/Desktop/Windows/App`). A clean run says nothing of
  either.
- **`checks.txt` is the only place to report to,** by `Bench.Say` and `Bench.Note`: the program is a window's program, and Windows
  shows no console for it.
- **The names in `WindowsChecks` are those of an English Windows,** such as `Recycle Bin`, as the test machine is.
- **`Serve.cs` belongs to the trial.** `tools/trial/run.sh` runs this program in the Windows machine to reach the agent and to run
  its scripts. `tools/trial/run.sh windows --prove` tries the scripts' half of a change there, and only a run the agent's.
