# CLAUDE.md

## What the model reads

- **A wording is measured, and many were already tried.** Before you change a tool's description, an answer or
  `Instructions.cs`, search `tools/trial/RESULTS.md` for "Not kept". How such a change is decided:
  `../kgsm-docs/systems/assistant/working-with-the-model.md`.
- **Plain words, and few** (owner). A sentence says one thing, in the words a person would use. What a tool does and when to take it stands in its description, and `Words` holds what several say of the same argument.
- **Each instruction is read cold** (owner): it stands on its own, as if it were the only one the model gets, and names what it is about and every step. Never "the same with", or "it" for something of another line.
- **Every line of `Notes/` is done as it says by the check `notes`** (`CHECKS_ONLY=notes`), on Windows. Add the step there with the line. A key that differs between languages stays out: saving is `Ctrl+G` in a Spanish Word.
- **What the model needs to decide stands where it decides:** in the answer, beside the dialog, on the page's own line. The instructions alone are followed least. `CookiesRefused` stands beside a page's dialog although
  `Instructions.Text` has the rule in short: with the rule there alone, the model accepted the cookies in every attempt of the trial.
- **`tests/Checks` asserts the words of answers too,** and `dotnet test` only compiles it. After you reword an answer, or a
  `reason` of `off-limits.json`, search there for the old words.
- **`tools/grounding/grounding.py` takes the instructions out of `Instructions.cs`** as the text between the first pair of
  `"""`. Another raw string above `Text` would be measured in its place.

## A tool

- **`Parallel` and `Replay` of `[AgentTool]` are true unless set.** Every tool that looks or acts sets `Parallel = false`,
  because each picture replaces the one before it. One that changes anything also sets `Replay = false`, or the harness may
  run it a second time after a lost connection.
- **A call has the harness's default time unless `TimeoutSeconds` is set.** `type_text` sets it: on Windows a character takes
  16 to 19 ms, so `MostText` of them take more than a minute. Raise it with `MostText` or `BetweenCharacters`.
- **Renaming or removing a tool can keep the agent from starting.** A person's own `off-limits.json` may name it, and an
  unknown name there ends the program. Say in `CHANGELOG.md` that the name has to be taken out.
- The list of tools in `docs/agent.md` is written by hand.

## An action in `Operator`

- **It goes through `ActAsync`,** but for `media`, which shows nothing and presses nothing. `ActAsync` brings the named window forward, waits for the screen and says what changed.
- **Before its first input** it awaits `HandsOffAsync` (a key the person holds would turn the input into a shortcut) and
  `NotForGoodAsync` (the recycle bin). Nothing calls them for you, and without them the action works and the rule is gone.
- **What was checked before an input is checked again inside the same `pass.Do`:** the window under the pointer or with the
  focus, by `Allowed`. The person or a program may have changed it since.
- **A refusal is `throw new NotDone(...)`,** which says what was not done and what to do instead, with `look: true` when the
  model's picture is out of date. Any other exception reaches the model as a tool that "could not finish", with no reason.
- **`Vain.What` tells one call from another.** It holds every argument that makes a difference, `window` included. With one
  left out, a different call is refused as "exactly this". An action without a `Vain` may be repeated freely.
- **A field that belongs to one turn is reset in `RunAsync`,** in the assignment beside `_turn`. One that is not there carries
  over into the person's next request.
- **Asking a program something can take over a second:** `Controls`, `Scrolling`, `AsksToDeleteForGood` and `DeletesUnasked`.
  They run in `Task.Run` and never inside `pass.Do`, where the emergency stop would wait for the answer.

## `capture`

- **Its form was tried with the model,** and what other forms came to is in `../kgsm-docs/plans/desktop-agent-improvements.md`, phase 30. `cap-*` of the trial are its tasks, judged by the line `Captures …` that it writes to the agent's log.
- **An answer never asks for the same again.** "If it is not right, capture again" had the model repeat one call 18 times. What can be wrong is found here and refused with what to do.

## The clipboard

- **There is no tool to copy with.** `WentInAsync` runs after every action: a change of the system's clipboard is a copy the model made, and after a drag, `Ctrl+A` or `Shift` with a key that moves the cursor the program is asked what is selected. An action that selects says so with `selects`.
- **Whatever changes the system's clipboard here sets `_changes`,** or the next look takes the assistant's own doing for a copy.
- **The person's content is read before the model copies over it** (`KeepPersonsAsync`), and given back by `LentAsync` after a paste. A new way to paste goes through `LentAsync`.
- **Of the person's clipboard only the sort is told** (`IClipboard.Sort`), and it is read when the model pastes `person` or copies over it. With no line for it, the model pasted something of its own when it was asked for what the person had copied.
- **Where a thing goes in a document just opened is asked once a turn** (`SomewhereAsync`). The model pasted before the first word and said that it was at the end.
- **A folder that the last click selected is opened for a file that is pasted** (`ChosenFolder`). The model clicks a folder and takes it for open, with a note that says otherwise too. Pasted where it is already is refused once, since a second copy may be meant.
- **A paste of a picture or a file leaves what the field holds,** and one of a text replaces a field of one line, as `type_text` does.

## Menus

- **While a menu is open, `NamesAsync` gives its names alone** and `Showing` its area. The window's own are `OnScreen.Behind`. What reads names to find the keyboard or a field asks there too, if it can happen under a menu.
- **`_menu` is as old as the last reading.** `SettleAsync` reads anew when `WindowSignals.Menus` has moved on, and `LookAsync` ends on a reading of its own.

## Windows

- **A window is asked, and then looked at.** `Stand`, `Put` and `Close` return before the program has done anything, so that one that hangs cannot hold the
  stop. Whoever calls them waits for what came of it, by `Now`, and says that.
- **Where a window goes is worked out in `Screen/Places.cs`,** which knows no system and no scale. A program may take another size on another monitor, or have a
  least one: `StandAsync` puts it again by the size it then has.
- **`Alt+F4` is refused in `PressAsync`.** A small model asked to minimize a window presses it.

## Names

- **A desktop without `INames` is worked from pictures alone,** and so is any program that says nothing of itself. There `OnScreen.IsEmpty` is true for every window. What rests on names needs a way for that case too, with an answer that
  names something the model can do there.
- **An empty list may also mean that nobody answered in time.** Do not take it for a window with nothing in it.

## Scrolling

`ScrollAsync` goes one page, measured. The system says which parts scroll and where their end is (`ScrollPart`), and the
picture says how far one notch went (`Frame.SlidSince`). Do not take that distance from the system first: a browser tells
of its position up to half a second late, with half-way values in between.

## `off-limits.json`

- **A person's own copy replaces the shipped file whole.** A group or a program added here does not reach whoever has one.
- **A property the program does not know ends it.** So a new property needs the new program, and a renamed one breaks every
  copy. The comments in the file are its documentation for people, so change them with it.
- **What the person chose in the settings is no part of it:** `choices.json` beside their copy, read again as a turn begins
  (`OffLimits.Refresh`). Its switch for terminals is about the group named `terminals`, so that name stays.
- **`programs` are compared with `WindowInfo.Program`:** on Windows the file's name without `.exe`, on X11 the last part of the
  window's class. One program may need both. `names` match any part of the name asked for, so a short one refuses others.
- **The group with a `title` knows the assistant's own chat by that page's title,** which is `Assistant` in
  `../tks-assistant/page/index.html`. If the page is renamed there and not here, the agent can write to itself.

## What it does by itself

- **A turn nobody started may act only on what the person asked for in advance** (`CallMeta.AskedAt`), and `EmergencyStop.Enter` decides that. `Operator.RunAsync` has such a turn wait until the person's hands are still, before its first call.
- **`under_way` answers with `WithProgress`,** by which the harness's monitor knows when it is over. A thing keeps its id from the first look on (`Again`), however its file is called meanwhile. A name that fits nothing is an error, or a wait would be made for nothing.
- **Each word of `under_way`'s `what` names what is to happen,** and never a state: a small model chooses among words more surely than it fills in a condition. A new one goes into `Happenings.Kinds`, the argument's description and the line of `Instructions.Text` that says when to take which.
- **For messages `under_way` looks back and is waited for by one call.** What it answers a direct call with is what came until then, and `Again` and `Next` carry since when a wait counts. A wait goes by who wrote, never by a name that only stands in the text: what was asked for in advance would be done for the wrong message.
