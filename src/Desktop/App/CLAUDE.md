# CLAUDE.md

The app itself, whichever system it runs on. `dotnet test` covers all but `DesktopApp`, which needs a system's parts.

## The app and its system

- **`DesktopApp` knows parts and no system** (`AppParts`): the loop and the menu, the page's window, the settings' window, the mouse at the bubble, the person's files and folders, the card, secrets, and what ends its programs with it. Each system says what it is made of in one file,
  `Windows/App/WindowsApp.cs` and `Linux/X11/X11App.cs`. What only one of them has is a part or a value of `AppParts`, never a question for the system in here.
- **What a file is called on a system, `OnThis` says,** and `Catalog` holds the downloads of each: they differ for llama.cpp, for Node and for where makers put their programs.
- **While the menu is open nothing of the bubble's takes a press** (`_choosing`): the menu may lie over the words, which would have it first.
- **The app writes nothing into its own folder,** which every update replaces. What it keeps is in `Kept`.
- **Until everything is there only the front runs** (`_first`): the settings window is then the first start, and closing it closes the app.
- **`Change` keeps the model server running until another company's agent has answered for itself,** and starts it before that one is given up. What did not come up is taken back without loading a model again. `Stack.Stop` is what ends a program for good; one that is only killed is
  started again.
- **What a maker's installer changed is not in this process:** its search path is the one from its start. `IPerson.SearchPath` reads it anew.
- **A sign-in is the vendor's own program with the person's browser** (`SignIn`). The app reads its exit code and nothing it writes, which holds the address with the code in it. One that leaves the browser to the app (`SignInPage`) has that address opened, and it goes into no log.
- **The bubble's colour is set by `Look` alone.** The palette's comes from the page at any time, and must not win while an agent answers.
- **The stop is pulled in two programs:** the app silences the voice, and the agent cuts its hands and has the harness stop. Each hears the keys by itself, and for the button the app gives its own signal (`AppParts.GiveStop`).
- **A web view is not disposed from within its own call.** `OpenVoice` waits and posts the reopening for that reason.
  Closing the settings is posted too.
- **Both web views keep their pages' storage in one folder,** and so the storage by which the two pages tell each other their choices
  (`voice/src/choices.js`).
- **The settings are a page of the front's,** so the menu offers them only once everything is up, or on the first start.
- **`Mute` can come from both sides.** The page mutes itself when the person says so, and it is the one that knows. Only for the
  first state of a page just opened does the app's own `_muted` win.

## Settings

- **Four things decide a variable, each over the one before:** `SettingsFile.Defaults`, the person's `settings.env`, their models (`Selection`) and tuning (`SpeechTuning`), and what `StackPlan.For` sets to join the programs together. None of it says
  that it won.
- **A path in `settings.env` is whole.** Each program is started in its own folder and looks for any other from there.
- **The model server's port is given once, as `LLAMA_ARG_PORT`.** `StackPlan` makes the harness's `Llm__Endpoint` and the app's own
  question from it, and passes over an `Llm__Endpoint` in `settings.env`. The front's port is no setting: `StackPlan.Front`.

## The models

- **A file in `Catalog` is one that was tried:** its address names a revision or a release, and its size and digest are held against what comes. An address without a revision breaks every new installation on the day its publisher changes the file.
- **A part everybody needs is `Needed`,** and one for a computer with or without a card has `Card`. By these the version before knows what to get for this one (`Selection.Wants`), whose list it reads in the release. Without them a new part is missing after an update, and the app opens as on its first start.
- **A file that changes gets a new name or a new size.** A model that is there is known by both, and its digest is not read again.
- **`EngineRelease` is the llama.cpp the app is tried with.** A new one is a new release, two digests and maybe `EngineDriver`, and every installation gets it on its next start. Try it on Windows with a card first. A folder of llama.cpp without
  `tks-release.txt` is the person's own and is never replaced.
- **`ModelSet.Card` is measured:** the model server's peak with this app's settings and two pictures, with the recogniser (0.84 GB) and Windows beside it. The 12B takes 8.8 GB, the E4B 5.4, the E2B 3.6. A larger context or step moves all of them.
- **What is missing decides whether it is the first start** (`Selection.Missing`). A new kind of file belongs there, or the app starts without it and waits for four minutes.

## Its own versions

- **`Updates` rests on nothing else of the app,** and is asked before any program is started: a version in which something does not work has to be able to get the next one. What it shares with a release is `Release`: a field may be added there, and none renamed or taken away, since the versions people have read it.
- **Everything that is started is held against the signature and the digest right before it,** also what waited on the disk.
- **`tried` is what keeps the app opening:** a setup program that did not do its work is not started by itself again.
- **A setting an older version wrote is read by every newer one.** `tests/Desktop.Tests/kept` has a file of a version people have. A field that is renamed or means something else needs to read the old one too.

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
  (`ITether`).
- **A new program** is added to `StackPlan.For`, to what `DesktopApp.OpenWhenReadyAsync` waits for, to `scripts/bundle.sh` (and
  `scripts/publish-in-vm.sh` when it is built there) and to the table in `docs/guide.md`. `Stack` does not start at all while
  one of its files is missing.

`VoiceMessages.cs` and `VoiceStanding.cs` are one half of an agreement with the voice page, and `SettingsMessages.cs` of one with
the settings page: `voice/CLAUDE.md`.
