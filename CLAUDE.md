# CLAUDE.md

`tks-desktop` is the assistant on a person's own computer: the agent that works the desktop, on Windows and on Linux with X11, and on Windows the
app that runs the whole assistant by voice. `README.md` shows people what it is for, `docs/guide.md` is everything the app does, and `docs/agent.md` how the agent works; the scope and the owner's
decisions are `../kgsm-docs/plans/desktop-agent.md`. The workspace rules in `../CLAUDE.md` bind this repo.

## Commands

```bash
dotnet build tks-desktop.slnx                 # 0 warnings expected
dotnet test  tests/Desktop.Tests              # hermetic, on any system
tests/Checks/run.sh windows|linux <folder>    # what only a real system can say, in its test machine; results land in <folder>, which is deleted first. CHECKS_ONLY names one check, or several joined by commas
(cd voice && npm ci && npm run lint && npm test && npm run build)   # the app's voice page
(cd voice && npm run draw)                    # the sheets of the design canvas, from the app as it is (voice/design/README.md)
tools/voice-check/run.sh                      # talks to the voice page in a browser: a harness, a front, the speech daemon and the model of this machine, with the page as it was last built
scripts/presence-golden.sh                    # the bubble's expected states, from Pocket's
```

The Native AOT binary is published on Windows, with the Visual Studio C++ tools: `scripts/publish-in-vm.sh <folder> [app] [harness] [front]` does
it in the test machine, from each repository's last commit; `scripts/bundle.sh` and `scripts/installer.sh` make the setup program of it (`docs/guide.md`). Expect no IL or ILC warning. `tools/trial/run.sh windows|linux <folder>` gives the agent a person's tasks there
with a real model and judges what is left on the machine; `--prove` in place of the folder holds its checks against machines where the tasks
are and are not done, with no model (`tools/trial/README.md`). **What came of every run is in `tools/trial/RESULTS.md`: a "before" that stands there is not run again.**

On Linux it is `dotnet publish src/Desktop/tks-desktop.csproj -c Release -r linux-x64`, as clean.

**`docs/releasing.md` says how a version gets out:** `scripts/release.sh` for everybody, through GitHub, and for the owner's PC, when they ask for it and with their app closed:

```bash
scripts/publish-in-vm.sh <folder> app      # builds the program, in the test machine
scripts/deploy.sh mainpc <folder>          # updates the app that is installed there
```

A `llama-server.exe` that runs there without the app is another session's test: ask, never stop it.

**The owner's PC is never used without telling them first.** The test machines are on hotrod, each with `start.sh`,
`screen.sh <png>` and ssh on loopback: `~/vm/win10-desktop` (port 2222), `~/vm/arch-i3` (port 2223, Arch with i3 and picom, which lets ssh in a minute after it starts) and `~/vm/arch-kde` (port 2224, Arch with Plasma on Wayland; what KWin offers is tried by the programs in its `trials/`).
`SECOND=1920x1080 ~/vm/win10-desktop/start.sh` gives the Windows one a second monitor, and `~/vm/arch-kde/start.sh` takes the same.
Shut them down when they are not in use: their memory is the game servers'.

## Layout

- `src/Desktop/App`: the app: `DesktopApp`, the programs it runs (`Stack`), its settings, what it starts and with what, the models it can get (`Catalog`) and how (`Downloads`), the messages of its two pages, and the parts it needs of a system (`AppParts`).
- `src/Desktop/Windows/App`: those parts on Windows: the web view (`WebView`) and the two windows that hold one, the see-through one of the words (`PageWindow`) and the settings (`SettingsWindow`), what the settings ask of Windows (`PersonChoices`), the person's mouse at the bubble and the words (`BubbleMouse`).
- `src/Desktop/Linux/Common/Gtk`, `src/Desktop/Linux/X11`: the same on Linux: GTK and WebKitGTK for every desktop, and the window of the words, the mouse and the bubble on X11.
- `src/Desktop/App/PersonFolders.cs`, `DesktopApp.Files.cs`: the folders the assistant searches. The harness holds the index and the app asks it (`/knowledge/files`); `FilesTold` is what the page is told, and a run that indexes swaps the server that embeds (`StackPlan.FilesName` on the processor, `FilesCardName` on the card, one address) and stops what is in the way on the card.
- `voice/`: the voice page: `krystal-chat`'s session, talk-over and playback, and the words beside the bubble, drawn with Krystal in the person's palette. How they look is on the design canvas, drawn by `voice/design`. The settings page, which is the first start as well, is in `voice/src/settings`. A change to how a session behaves is
  made in `krystal-chat`, for every site.
- `src/Desktop/Stop`: the emergency stop (`EmergencyStop`, the gate every input passes) and the two presses (`DoubleEscape`).
- `src/Desktop/Screen`: the parts a desktop is made of (`Parts.cs`: `IScreen`, `IWindows`, `IHands`, `IPrograms`, `INames`, `IArranger` or `ITiles`, `IMedia`, `IVideo`, `IBin`), and `Frame`, a picture of the screen: compared, scaled, PNG.
- `src/Desktop/Screen/Computer.cs`: what is open on the computer, read around every action, and the words the model reads of it.
- `src/Desktop/Screen/WindowSignals.cs`: where the system tells of windows and menus as they come and go. A signal says that something is to be read anew, and never what is there. `LiveComputer` follows them, and `Operator.UntilAsync` is woken by them.
- `src/Desktop/Windows/Media.cs`, `WindowWatch.cs`: what plays, and the signals of Windows.
- `src/Desktop/Tools`: `Operator`, how every call runs; `OffLimits`; the tools' declarations; the model's instructions.
- `src/Desktop/Tools/OnScreen.cs`: the names of what is on the screen, how they are listed and how one is found. `Windows/Automation.cs`
  reads them, and only reads: every click and key still goes through the pointer, the keyboard and the stop.
- `src/Desktop/Tools/TabSearch.cs`: how each browser is asked for a tab by its address. A tab that was left from its address bar has the keyboard there when it comes back, so that says nothing of whether it was reached.
- `src/Desktop/Pages`: `PageSignals`, where the moments of web pages (loading, loaded, a dialog opened or closed) are told and heard. The window's names tell
  them now. A new source, such as a browser extension, calls `Tell` as `PageSource.Browser` with the window it means, and is believed over the names; who acts on a moment asks it, or listens to `Told`.
- `src/Desktop/Harness`: the harness's route for the emergency stop, and `Work`, whether the agent has a task: the harness tells it when a turn has ended.
- `src/Desktop/Captures`: what is captured for the person: which area a box means (`CaptureArea`), the recording's pace (`Clip`), the GIF, the outline's measures and times (`Outline`, drawn by `Windows/OutlineWindows.cs`) and the agent's link to the app (`CaptureLink`), which has the red dot and the still. `Tools/Operator.Capture.cs` is the tool. On Windows `ScreenCopy` takes
  the pictures from the graphics card and `VideoFile` writes the MP4.
- `src/Desktop/Notes`: how common things are done, a document for each kind of window. `Tools/HowTo.cs` says which belongs to a window, and `Operator.LookAsync` gives it once a turn.
- `src/Desktop/Waiting`: what goes on by itself and can be waited for: `UnderWay` finds a thing by the name the person gives it and says how far it is, `BrowserDownloads` and `SteamGames` are the sorts (`IGoingOn`), each told by the system as its files change. Where they are on a system is `Windows/Waits.cs` and `Linux/Common/Waits.cs`. The waiting itself is the harness's
  (`../kgsm-docs/systems/assistant/harness.md`, "Monitors"). What the person sees of it is `voice/src/waits.js`, `Waits.jsx` and `settings/Waiting.jsx`.
- `src/Desktop/Waiting/Happenings.cs`: what happens by itself and is over in a moment. It finds which thing is meant, keeps it by an id that says all that is needed to find it again, and knows when it has happened. What a system tells for it are its `Signs` (`Signs.cs`: `IRuns`, `ICalls`, `IAttention`): `Windows/RunningPrograms.cs`, `Microphones.cs`, `Flashing.cs`, `Linux/Common/ProcRuns.cs`, `PulseCalls.cs`, `Linux/X11/XAttention.cs`. Windows and media come from the parts
  that work them. The assistant's own programs are left out (`Run.OfThis`), so a check starts what it waits for apart from itself.
- `src/Desktop/Waiting/Happenings.Devices.cs`: the same for what comes to the computer: files (`Folders.cs` finds a folder by its name), drives, headsets, the battery, the internet, printing. Its signs are plain questions, asked once a second while a wait stands: `Windows/Waits.cs`, `PluggedDrives.cs`, `SoundDevices.cs`, `PrintQueues.cs`, `Linux/Common/Waits.cs`, `Devices.cs`, `PulseSinks.cs`, `Network.cs`, `CupsJobs.cs`.
- `src/Desktop/Notices`: the notifications: `NoticeBook` keeps those of the programs that are switched on, for a day and in memory, `NoticeLink` tells the agent what the app keeps, `Messages` is what the model asks and what a wait watches. A system's are an `INoticeSource`: `Windows/NoticeCentre.cs`, `Linux/Common/NoticeBus.cs`. The programs are always the system's
  own list, never one written here. The page is `voice/src/settings/Notifications.jsx`.
- `src/Desktop/Windows/WinRt.cs`: how Windows' own objects are called by the places of their methods, for `Media.cs` and `NoticeCentre.cs`.
- `src/Desktop/Clipboards`: the assistant's clipboard (`ClipboardHistory`, kept on the disk) and what is asked of the system's (`IClipboard`, which is `Windows/SystemClipboard.cs`). `Tools/Operator.Clipboard.cs` is what goes in and how it is pasted.
- `src/Desktop/Bubble`: the speaking bubble's model, shape and drawing, ported from `speakingPresence.js`.
- `src/Desktop/Platform.cs`: a desktop as the list of its parts. One that is null is not there, and the model is not offered what rests on it.
- `src/Desktop/Windows`: the parts on Windows; `WindowsDesktop.cs` puts them together.
- `src/Desktop/Linux`: `Common` is the same on every Linux (names by AT-SPI in `AtSpiNames.cs`, and what is made of them in `Accessible.cs`; what plays by MPRIS; all over `Bus.cs`), `X11` what every desktop of X11 shares, and `LinuxDesktops.cs` the list of desktops the session is looked up in. **A new desktop is a folder of its own, one file in it that puts its parts together, and a line in that list.** It uses `Common` and `X11` or `Wayland`, never another desktop: what a second one needs moves down a layer. `PlatformTests` fails otherwise.

## Rules

- **What the model sees and how it points follows Google's guidance for Gemma**: the skill `gemma-dev`, and
  `../kgsm-docs/systems/assistant/working-with-the-model.md`.
- **Every input passes `EmergencyStop.Pass.Do`.** Nothing calls `IHands` outside it but the release of held keys.
- **No work under the stop's lock but sending input.** Whatever may block (starting a program) checks the pass and runs outside.
- **The stop has no dependency:** not on the model, the harness, the bubble or any call that runs.
- **The stop tells the agent's own keys from the person's**: by `Native.Marker` on Windows, by the X server's test device on X11.
- **What is off limits is the file's to say** (`off-limits.json`), never the code's, but for the administrator's windows, which the
  stop's hearing rests on, and the app's own settings. What the person adds in those is `choices.json` (`OffLimitsChoices`), which the app
  writes and the agent only reads.
- **Files go to the recycle bin and never past it** (owner's rule, no setting): every click, key, drag and text passes `Operator.NotForGoodAsync`. What a system
  knows of it is its `IBin`'s: `Windows/RecycleBin.cs` tells Windows' questions by the texts of `shell32.dll`.
- **What a person sees is drawn first,** on the canvas https://claude.ai/artifact/DfwrjsMNSAd93KZHtWGyrE, on its page Proposals, and built once the owner has approved it. **Read its page Start here, or `voice/design/states`, before a change to what is seen:** they have every state of the app as it is.
- **A change to what is seen changes its sheets in the same piece of work:** the state in `voice/design/states`, `npm run draw` in `voice/`, and what came of it sent to the canvas (`voice/design/README.md`). A sheet is not drawn when a word or a measure it names is gone from the code. The chat's own canvas, where the bubble itself is drawn, is
  `9fnzKMUVRt1yTggvpfRXGK`.
- **The bubble is changed in the reference first** (`krystal-chat`'s `speakingPresence.js`), then here; the parity tests hold it.

## Rules by folder

A folder with rules of its own has a CLAUDE.md. Read it before you edit there, and when another file points to it.

- `src/Desktop`: the two programs in one, what may be written to standard output, and what the emergency stop asks of the code
  around it.
- `src/Desktop/Tools`: what the model reads, the steps for a tool and for an action, names, scrolling, `off-limits.json`.
- `src/Desktop/Screen`: a new member of a part, and the text beside each message.
- `src/Desktop/Bubble`: the steps of a change to the bubble, through three repositories.
- `src/Desktop/Windows`, `src/Desktop/Windows/App`, `src/Desktop/Linux`: what fails without an error on each system, and in the app.
- `src/Desktop/App`, `deploy/windows`: settings of the app, and a new program it starts.
- `voice`: the messages between the page and the app.
- `tests/Desktop.Tests`, `tests/Checks`, `tools`, `scripts`: what makes a test, a check, a trial or a build say something wrong.

## Versions

`<Version>` in `src/Desktop/tks-desktop.csproj`, an entry in `CHANGELOG.md`, and an annotated tag `v<version>`. **A pushed tag is a release that people download,** so the tag of a version that is only for trying stays local, and `scripts/release.sh`, when the owner asks for a
release, is what pushes one.
