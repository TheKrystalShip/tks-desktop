# CLAUDE.md

- **`run.sh` deletes the results folder it is given before it starts.** Name a new one, never one that holds anything.
- **`CHECKS_ONLY` takes the first argument of a `Check`,** spaces included, or of several, joined by commas: what fails only after another check is tried so.
- **Each check opens what it needs, so that it runs alone too.** A new one that works in a window left by the one before it passes in
  a whole run and fails by itself.
- **A check that needs something done from outside** (a picture of the machine's display, a key on its real keyboard) writes a
  file with `Bench.Signal`, and `run.sh` watches for that file. Add both halves.
- **What is done to the machine itself is a file `machine-<name>.txt`** (`Bench.Machine`): QEMU's own commands, with `sleep <seconds>` between them. So a stick is plugged in (`usb.img` in the machine's folder, a disk with one FAT partition called PHOTOS), a headset, and the cable pulled out. ssh goes over that cable: put it back in the same file.
- **The check `printing` needs a printer called `Office`** in the Windows machine, which writes a file (`Microsoft Print To PDF` on a port that is a file's path). On Linux the check makes its own.
- **The emergency stop is tried with the machine's own keyboard,** through QEMU. On Linux the agent passes over what `xdotool`
  presses.
- **The build here is not the native one,** and nothing here starts the app (`src/Desktop/Windows/App`). A clean run says nothing of
  either.
- **`checks.txt` is the only place to report to,** by `Bench.Say` and `Bench.Note`: the program is a window's program, and Windows
  shows no console for it.
- **`EveryDesktop.cs` is the list every desktop has to pass,** with the programs of its machine (`Machine`). What only one of them has stands in `WindowsChecks.cs` or `X11Checks.cs`. A new desktop brings a `Machine`, a line in `Program.cs` and a test machine, and is done when the list is good there.
- **The names in `WindowsChecks` are those of an English Windows,** such as `Recycle Bin`, as the test machine is.
- **`Serve.cs` belongs to the trial.** `tools/trial/run.sh` runs this program in the Windows machine to reach the agent and to run
  its scripts. `tools/trial/run.sh windows --prove` tries the scripts' half of a change there, and only a run the agent's.
