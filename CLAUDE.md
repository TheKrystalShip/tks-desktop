# CLAUDE.md

`tks-desktop` is the assistant's agent for a Windows desktop. `README.md` says what it does; the scope and the owner's
decisions are `../kgsm-docs/plans/desktop-agent.md`. The workspace rules in `../CLAUDE.md` bind this repo.

## Commands

```bash
dotnet build tks-desktop.slnx                 # 0 warnings expected
dotnet test  tests/Desktop.Tests              # hermetic, on any system: everything but Windows itself
tests/Windows.Checks/run.sh <folder>          # what only Windows can say, in the test machine; results land in <folder>
scripts/presence-golden.sh                    # the bubble's expected states, from Pocket's
```

The Native AOT binary is published on Windows, with the Visual Studio C++ tools: `scripts/publish-in-vm.sh <folder>` does it in
the test machine, from the last commit. Expect no IL or ILC warning. `tools/trial/run.sh` gives the agent a person's tasks there
with a real model; it takes a slot of the model server, so nothing else may be measuring on it.

**The owner's PC is never used without telling them first.** Windows is tested in the virtual machine on hotrod
(`~/vm/win10-desktop`: `start.sh`, `screen.sh <png>`, ssh on `127.0.0.1:2222`). Shut it down when it is not in use:
its memory is the game servers'.

## Layout

- `src/Desktop/Stop`: the emergency stop (`EmergencyStop`, the gate every input passes) and the two presses (`DoubleEscape`).
- `src/Desktop/Screen`: `IDesktop`, everything asked of the computer, and `Frame`, a picture of it: compared, scaled, PNG.
- `src/Desktop/Tools`: `Operator`, how every call runs; `OffLimits`; the tools' declarations; the model's instructions.
- `src/Desktop/Harness`: the harness's two routes, and `Work`, whether the agent has a task.
- `src/Desktop/Bubble`: the speaking bubble's model, shape and drawing, ported from `speakingPresence.js`.
- `src/Desktop/Windows`: `IDesktop` on Windows, the keyboard watch and the bubble's window.

## Rules

- **Every input passes `EmergencyStop.Pass.Do`.** Nothing calls `IDesktop`'s input outside it but the release of held keys.
- **No work under the stop's lock but sending input.** Whatever may block (starting a program) checks the pass and runs outside.
- **The stop has no dependency:** not on the model, the harness, the bubble or any call that runs.
- **The input this program sends carries `Native.Marker`**, which is how the stop tells it from the person's.
- **The bubble is changed in the reference first** (`krystal-chat`'s `speakingPresence.js`), then here; the parity tests hold it.

## Versions

`<Version>` in `src/Desktop/tks-desktop.csproj`, an entry in `CHANGELOG.md`, and an annotated tag `v<version>`, which stays local.
