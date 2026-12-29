# CLAUDE.md

These are the app's parts that can be tested on any system. What runs them is in `src/Desktop/Windows/App`.

## Settings

- **Four things decide a variable, each over the one before:** `SettingsFile.Defaults`, the person's `settings.env`, their models (`Selection`) and tuning (`SpeechTuning`), and what `StackPlan.For` sets to join the programs together. None of it says
  that it won.
- **A path in `settings.env` is whole.** Each program is started in its own folder and looks for any other from there.
- **The model server's port is given once, as `LLAMA_ARG_PORT`.** `StackPlan` makes the harness's `Llm__Endpoint` and the app's own
  question from it, and passes over an `Llm__Endpoint` in `settings.env`. The front's port is no setting: `StackPlan.Front`.

## The models

- **A file in `Catalog` is one that was tried:** its address names a revision or a release, and its size and digest are held against what comes. An address without a revision breaks every new installation on the day its publisher changes the file.
- **`EngineRelease` is the llama.cpp the app is tried with.** A new one is a new release, two digests and maybe `EngineDriver`, and every installation gets it on its next start. Try it on Windows with a card first. A folder of llama.cpp without
  `tks-release.txt` is the person's own and is never replaced.
- **`ModelSet.Card` is measured:** the model server's peak with this app's settings and two pictures, with the recogniser (0.84 GB) and Windows beside it. The 12B takes 8.8 GB, the E4B 5.4, the E2B 3.6. A larger context or step moves all of them.
- **What is missing decides whether it is the first start** (`Selection.Missing`). A new kind of file belongs there, or the app starts without it and waits for four minutes.

## Who answers online

- **Everything the app knows of another company's agent is its line in `Catalog.Online`.** Nothing else here names one. The harness has to know the same id (`../tks-assistant/src/Harness.Outside`).
- **`HomeVariables` keep an agent's sign-in and settings in a folder of the app's.** The sign-in and the harness have to be told the same one, or the person signs in and nobody is.
- **One without a program** (`Program: null`) is asked by the harness itself, with a key of the person's account. `RouterSignIn` gets it, and `Secret` keeps it, and it goes to the harness alone, in `Harness__Outside__Key`.
- **The maker's program is the person's** (`MakersProgram`): the app installs, updates and deletes none. It is found again each time (`Installed.Find`), because it may come, go or change at any moment. `Oldest` is the oldest that was tried, and there is no newest: raise it when the adapter or the harness needs more.
- **Who answers is asked of `Selection` in three ways:** `Local` (the model of this computer), `Agent` (another company's) and `Remote` (another computer's model). "No agent" does not mean that this computer answers.
- **What another computer's server is, `ServerFound.AskAsync` says,** and its address and key are never sent anywhere else: a key belongs to the server it was typed for, and is dropped with another address. The page is told that there is one and never which. A model that is not loaded there is not asked about, since that would load it for everybody.
- **An `Adapter` is of one release,** pinned as every file the app gets, and is got anew by every installation that uses it when `Release` changes. It is changed when a maker's program does not work with it any more, and tried first as `../tks-assistant/src/Harness.Outside/CLAUDE.md` says. Its packages stand under `node_modules` because Node looks for
  one another's there.
- **`Selection.Model` stays what it was while `Online` is set:** it is what is gone back to. Ask `Selection.Agent` first whether it is the one that answers.
- **What an agent lets be set is what it says itself** (`OutsideOptionTold`), and no option is named here. It says so only while it answers, so the last of it is kept (`AgentKept`), with what the person chose. The harness passes over a choice the agent has not.
- **How the agent stands is the harness's to say** (`OutsideTold`, `GET /outside`), and its words for the person are written twice: `Cannot.Of` for the card and the voice, `cannot` in `voice/src/settings/Answers.jsx` for the settings.

## The programs it starts

- **`ModelFlags` is a copy** of the flags in `../tks-assistant/deploy/model-server/tks-model-server.service`, where each is
  explained. Change them together.
- **The model server gets one model by `LLAMA_ARG_MODEL`, and not a file of presets as on a server.** With presets it is a router
  that starts each model as a process of its own, and those would be outside the job that ends everything with the app
  (`src/Desktop/Windows/App/CLAUDE.md`).
- **A new program** is added to `StackPlan.For`, to what `DesktopApp.OpenWhenReadyAsync` waits for, to `scripts/bundle.sh` (and
  `scripts/publish-in-vm.sh` when it is built there) and to the table in `README.md`. `Stack` does not start at all while
  one of its files is missing.

`VoiceMessages.cs` and `VoiceStanding.cs` are one half of an agreement with the voice page, and `SettingsMessages.cs` of one with
the settings page: `voice/CLAUDE.md`.
