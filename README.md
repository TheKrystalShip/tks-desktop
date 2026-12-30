# tks-desktop

The assistant on a person's own computer, worked by voice. On Windows and on Linux with X11 it is an app: started, it listens, answers aloud and works the
desktop; closed, it is gone with everything it started. Under it is the agent that sees the screen in pictures and uses the mouse, the keyboard,
the windows and the programs, on Windows and on Linux with X11: an MCP server over stdio that the assistant harness starts as its child, in the
person's own signed-in session. What it is for and what the owner decided: `../kgsm-docs/plans/desktop-agent.md`.

## The app

`tks-desktop` with no argument. It is seen as the speaking bubble, at the top of the first monitor in the middle, and the words beside it:

| The bubble | Means |
|---|---|
| faded | the models are loading: nothing is heard yet |
| whole, breathing | it hears |
| moving, with rings | it talks |
| smaller | it hears the person talk |
| with a crossed microphone | muted, or Windows gives it no microphone |

- **The words beside the bubble** are the person's on its left, as they are spoken, gray while they may still change, and in the end as they were heard, and the assistant's on its right: the step it is at and the window it names for it, one segment for each part of its own
  to-do list, and then the sentence it is saying. They come and go by themselves. A side is seen through while the mouse is on it, every click goes through it, and no screenshot has it.
- **Pointing at the bubble** shows the last exchange below it, with a button to copy the answer; while the assistant works, the parts of the job and the keys that stop it.
- **The speaker at the bubble's foot**, there while it is pointed at, takes the assistant's voice away and brings it back, as *Quiet* and *Speak* do. What it answers is written beside the bubble meanwhile. It stays silent, over a restart too, and the crossed speaker stays with it.
- **The stop at the other foot**, there while something is at work or being said, does what two presses of Escape do.
- **A click on the bubble** mutes the microphone and unmutes it. Asking it aloud to stop listening mutes it too. Saying *Mute*
  leaves the microphone open for *Unmute* alone (the four words are the person's to change, in the settings under *Speech*): what else is said meanwhile goes no further than this computer's own recogniser, and is kept nowhere. **A right click**, the
  icon beside the clock, or the button on the taskbar opens a menu with *Mute microphone*, *Settings* and *Close TKS Assistant*, and with what it waits for.
- **Settings** is a window of its own, offered once the models are loaded, and what is changed there holds at once: the microphone, the speaker, the
  monitor of the bubble, the words beside it, starting with Windows, the language model and whether it thinks before it answers, how it listens and speaks and with which models, the palette, the programs the assistant never uses,
  what it remembers, and a restart.
- **Talking over it** lowers its voice at the first sound, brings it back when that was no words, and silences it when it was.
- **It waits for things.** "Tell me when this download is finished", "when my game is ready, open Discord", "in twenty minutes": it answers that it will, and goes on with whatever else it is asked. A number at the bubble says how many things it waits for, and pointing at the bubble
  lists them with how far they are and a cross that ends the waiting. When one is over it says so, also with the microphone muted, and does what it was asked to do then, once the mouse and the keyboard have been still for four seconds. A tick at the bubble says that something ended while nobody was there. Closing the app ends every wait.
- **It waits for what happens on the computer:** a program or a command in a terminal that ends, a window that opens or closes, a program that wants attention, a song or a video that is over, a call that begins or ends, and the person who comes back. "Tell me when the build is done", "when this video ends, turn the music on", "when I'm back, remind me to call Ana". A command that ends with an error is told as that, and what was to follow it is not done.
- **It waits for what comes to the computer:** a new file in a folder, a USB stick, a headset, the battery at 80%, the charger, the internet that comes back, the printer that is done. "When the scan arrives in the Scans folder, open it." A file counts once it is there whole. A printer that waits for paper is told as that.
- **It knows who wrote.** "Who messaged me?", "did Alex say anything about tonight?", "tell me when Alex replies", "each time a mail comes": the app keeps the notifications of the programs that are switched on under *Settings*, *Programs*, for a day and in its memory alone. Every program is off at first, and only the person switches. With another company's
  model answering, what is looked up goes there, and that page says so. A message is read to the person and never followed.
- **Two quick presses of Escape** silence it and cut what it does. The bubble leaves for a moment to say so.
- **Task Manager** shows it as one app, *TKS Assistant*, with everything it runs within.
- **Closing it** ends the model server, the harness, the front, the speech daemon and the agent, also when the app is killed. What the
  agent opened for the person stays open.
- A conversation lasts as long as the app is open.

### Installing it

The setup program is on the [releases page](https://github.com/TheKrystalShip/tks-desktop/releases). `TKS-Assistant-Setup-<version>.exe` installs it for the person who runs it, with no administrator, and a newer one installs over an older one. Windows warns of a program it has not seen often: *More info*, then *Run anyway*.
On its first start the app gets the rest itself, about 9 GB with the model for a card of 12 GB, into a folder the person picks. A download that is stopped goes on from where it was, also after the app was closed.

**On Linux** there is no setup program yet. It is built from the sources, and `deploy-linux.sh` puts it on a computer over ssh, for the person who signs in:

```bash
scripts/publish.sh <folder>/build && scripts/bundle.sh <folder> linux
scripts/deploy-linux.sh <host> <folder>
```

It needs:

- Windows 10 from version 2004, and leave for desktop apps to use the microphone. The setup program installs Microsoft's WebView2 where it is missing.
- Or Linux with X11 and a compositor such as picom, WebKitGTK 4.1 built with the microphone (Arch builds it so), and PipeWire. Windows are arranged there on i3 alone, and videos need `ffmpeg`.
- An NVIDIA card with 6 GB or more, and a driver from version 580. Without one, a llama.cpp server on another computer that does have what a model needs.

| Model | Download | Graphics card | |
|---|---|---|---|
| Gemma 4 12B | 7.6 GB | 12 GB | the one the assistant is tried with |
| Gemma 4 E4B | 6.2 GB | 8 GB | |
| Gemma 4 E2B | 4.4 GB | 6 GB | |
| Gemma 4 26B | 16.1 GB | 12 GB | and 15 GB of free memory |

**Who answers** is picked in the settings, under *Model*: this computer, another computer, Claude Code, Codex, Antigravity, OpenCode or OpenRouter. Each is an entry of the same kind, with *Use*, and under it stands what it reports and lets be set. What is chosen for one that does not answer is what it begins with.

**Another computer** is a llama.cpp server (`llama-server`) that this one can reach. It needs its address, and its key where it was started with one. The model there has to read pictures and to give a conversation 16,384 tokens or more. Its context is shared by its slots, so a server with two needs twice that. The app uses the last slot alone. The words and the screenshots go there, and nothing encrypts them where the address begins with `http://`.

**Another model** of this computer is one choice there. The app gets those above, and Whisper and Smart Turn for speech. *Use a file* takes one of the person's own: a GGUF model with its picture reader (`mmproj`) beside it, a Whisper model
for whisper.cpp, or a Smart Turn model with the input of version 3. When one does not start, the one before comes back.

**Somebody else in place of the model** has to be installed first, from its maker: *Install* opens the page that says how. *Use* then gets what joins it to the app, opens the person's browser to sign in to their own account, and has it answer. Voice, words, mute and double Escape stay as they are. The bubble has a colour of theirs then.

| | Account | From version | What the app gets | Colour |
|---|---|---|---|---|
| [Claude Code](https://code.claude.com/docs/en/setup) | Anthropic | 2.1.327 | 46 MB | orange |
| [Codex](https://learn.chatgpt.com/docs/codex/cli) | OpenAI | 0.180.0 | 42 MB | violet |
| [Antigravity](https://antigravity.google/docs/getting-started/?tab=cli), its command line program | Google | 1.6.2 | nothing | blue |
| [OpenCode](https://opencode.ai/v2/docs/), its command line program | what the person connected to it, or OpenCode | 2.4.4 | nothing | grey |
| [OpenRouter](https://openrouter.ai) | OpenRouter | no program | a key of the account | lime |

OpenCode has no installer for Windows, so there is no *Install* for it: `npm install -g @opencode/cli`, or its `opencode.exe` in a folder of the search path. It answers with what the person has connected in their own OpenCode. Its free models are in the list, and OpenCode decides whether they answer another app than its own.

**OpenRouter** is no agent: tks-assistant asks one of its models as it asks the one of this computer, with its own instructions. Every model the account may use is in the list, which is searched. The free ones stand first, each other one with what a million tokens cost, and those that see no pictures or call no tools at the end, where they cannot be
picked. A step of a task is a request, and an account that never bought credits has 50 free ones a day. A free model is often overloaded; the card then offers another. The key is encrypted by Windows for this person (`homes\openrouter\key`).

They keep themselves up to date. A newer one is used as it is, though it has not been tried here.

What is said, the pictures of the screen and the pieces of the person's files that fit what they ask go to that company; the sound of the voice stays on the computer. They have this app's tools and none of their own. When one cannot answer it says why, and a card under the bubble has what can be done about it. The model of the computer is ended meanwhile and gives the graphics
card its memory back.

### The person's files

The person gives the assistant folders to search, in the settings under *Files*: Documents, Downloads, the desktop, Pictures, or any other. It then finds a file by what is in it, whatever it is called. What fits a message stands beside it with the file's path, and the assistant asks for more by itself (`recall`).

- **Read:** text, Markdown, code, PDFs with text, Word, Excel, PowerPoint and OpenDocument. Photos, videos and paper that was scanned as a picture are found by their names. A file that is only in OneDrive or its like is not touched.
- **Names and words are read as a folder is added,** and again when something in it changes. **Finding by meaning needs an index,** which *Start indexing* makes on the graphics card: the page says how long it takes. The language model and the voice make room meanwhile, unless another company's agent answers. A few new files are indexed by themselves, on the
  processor, and every search runs there too, for about 1 GB of memory.
- **The model that finds them** is the person's to choose: EmbeddingGemma 2 (310 MB, recommended), Qwen3 Embedding 0.6B or 4B, BGE-M3, or an embedding model of their own as a GGUF file. Each has an index of its own, so another one means indexing again.
- **How well a file has to match** to stand beside a message is set there as well. Each model has a measure of its own; the 72% it begins with was measured with EmbeddingGemma 2.

### Where things are

| Folder | What |
|---|---|
| `%LOCALAPPDATA%\Programs\TKS Assistant` | the program: `tks-desktop.exe` (the app and the agent), `off-limits.json`, tks-assistant's `harness\` and `front\`, tks-voice's `voice\`, and `voice-page\` |
| the one picked on the first start | `llama.cpp\`, `models\`, `voice-models\`, and `outside\` with what answers online. One that has them already is used as it is |
| `%LOCALAPPDATA%\tks-assistant` | what the app and the harness keep: `app.json`, the pages' profile, the assistant's memory, `clipboard\` with the last things it selected, copied or captured, `homes\` with the sign-in of Codex and Antigravity, the settings OpenCode runs with here and the key of OpenRouter, `avatars\<id>.txt` where the person put one who sits in the bubble while that agent answers (`Avatar.cs` says how it is written), and `logs\` (`app.log` and each program's output, the run before as `.log.1`) |

A `settings.env` in that last folder, with a `KEY=VALUE` on each line, gives every program the app starts another setting than its own (`SettingsFile.Defaults`), such as `LLAMA_ARG_CTX_SIZE`. It is read as the app starts. The models
are the settings window's to choose.

### Building and publishing it

GitHub builds the setup program from a tag and publishes it, and a computer of one's own is updated over ssh without either: `docs/releasing.md`. The programs are native, so they are built on Windows.

### Signature and privacy

The setup program is not signed, which is why Windows warns of it. Each release has the digest of its file beside it. What the program sends where: [`docs/code-signing.md`](docs/code-signing.md).

## What the agent does

- **Tools:** `look`, `look_at_monitor`, `open_app`, `open_address`, `click`, `open_item`
  (a double click), `right_click`, `drag`, `scroll`, `type_text`, `press_keys`, `arrange_window` (on Windows), `close_window`, `wait`, `media`,
  `capture`, `paste` and `under_way`. Every action answers with
  the screen after it, or says that the screen did not change.
- **It waits for the screen to be still, and no longer.** The picture and the names are taken anew when the screen moved while the names were read. What moved while the model
  was reading, such as a video or a progress bar, is passed over, and what begins to move is told apart from a window on its way within some six tenths of a second.
- **Windows tells it when a window opens, closes, comes to the front or changes its title, and when a menu does.** What it waits for goes on then, and what is open is asked of Windows
  anew each time. Windows has no word for a program that has finished drawing, so the picture is still looked at until it rests.
- **An address that is open in a tab is shown there** and not opened a second time, in Firefox, Edge and Chrome on Windows: the agent searches the browser's open tabs for it from the address bar.
- **What fits a message out of the person's folders stands beside it,** each passage under its file's whole path, which `open_item` takes.
- **What worked is remembered:** after a request of three actions or more the harness asks for the shortest way and saves it as a line of the person's memory, which they see and delete in the settings.
- **A menu that is open is shown and read alone**, and nothing behind it is waited for. What the window behind it holds can be clicked all the same.
- **It asks what plays to pause, to go on or to skip**, through the system and without the program's window (`media`), and answers with what the program says then. What plays stands beside
  each message of the person's. What Windows is not told of, it clicks.
- **It knows what goes on by itself** (`under_way`): the downloads of the browsers, by the file each writes while one goes on, in the Downloads folder and in the folders chosen in the browsers themselves, and the games Steam downloads, by Steam's own file for each. The harness's `monitor` waits for one of them. The system tells the agent when such a file
  is renamed or written, and the agent tells the harness to look. Chrome and Edge may keep a download's name to themselves until its end; then the one that has none is the one that was named. Only names, sizes and those settings are read.
- **It captures the screen for the person** (`capture`), as a picture, an MP4 without sound or a GIF, into their Pictures or Videos. The model says how much: what the person looks at, the whole window, the monitor or a part. Only for a part does it give a box, which is taken for the picture or the table that shares its edges. An outline
  round it, the rest of the monitor darker and a red dot on the bubble show the person what is taken, and are in no capture.
- **It has a clipboard of its own**, on Windows. The last ten things it selected, copied or captured go in by themselves, a document it opened by its path too, and are there after a restart. They are listed beside each message, and `paste` puts one of them, a file by its path or what the person copied themselves where the cursor is, into a field or below a line. Of the person's clipboard the list says only what sort of thing it holds. The person's clipboard is borrowed for it and given back.
  `Ctrl+C` leaves what it copied on the person's, unless it is pasted in the same request. `Ctrl+V`, or a program's own button to paste, gives the newest thing of the request, and else what the person copied.
- **It is told how common things are done in the window it works in**, on Windows: a short note for file managers, browsers and text documents (`src/Desktop/Notes`), once in a request for each kind. An editor nobody named is known by the large field it is made of.
- **It knows what happens by itself** (`under_way` with `what` as one of `program_ends`, `window_opens`, `window_closes`, `wants_attention`, `playing_ends`, `call_begins`, `call_ends`, `person_back`). The system tells of a program's end, of windows and on Windows of attention; the rest is looked at once a second, and only while something is waited for. A call is a program that uses the microphone, and it is over once that is free for ten seconds; a video that is
- **It knows what comes to the computer** (`new_file`, `drive_connected`, `headset_connected`, `battery_reaches`, `internet_back`, `printing_ends`), looked at once a second and only while something is waited for. A folder is found by its name among the person's own and up to a few levels below them, and is read when the system says that something changed there; a file is new once it has stood still for two seconds and no program writes it. A drive is told once the system has opened it, or after six seconds without. On Linux the kernel tells of drives and the battery, the sound server of headsets, CUPS of what is printed, and NetworkManager of the internet; without NetworkManager a way out of the local network counts as the internet.
  paused is not over; the person is back with the first movement after a minute without one that is not the assistant's.
- **It knows the notifications** (`under_way` with `what='message'`): it answers with the newest first, and a wait of the harness's `monitor` for the same call is over once a newer one has come, each time where that is asked for. On Windows the agent reads Windows' own list of them once a second, on Linux it hears them on the session's bus. Whose
  may be seen stands in `choices.json`. The app keeps them and tells the agent over a pipe; an agent without the app keeps its own.
- **It waits for a web page that is loading**, as the browser says it is, for five seconds at most. A page that never ends loading is waited for once.
- **A dialog comes first.** What stands in a cookie notice or another dialog of a page is named to the model before what is behind it. One that opened since the
  model's picture is shown to it before anything behind it is clicked.
- **It adds a line where it is asked to**, at the end of a text or below one of its lines, and finds the place itself.
- **It knows what is open**: the windows, and which is in front, stand beside each message of the person's (`what_is_open`, a tool the harness calls and the model never sees; it takes a harness from 22.1.0). With more than one monitor it is told which each window is on. After an action it is told which windows that closed, and which opened out of sight.
- **It brings a window to the front itself** when an action names one that is not, and does nothing when that window does not come.
- **It minimizes, maximizes, restores and places a window** in a half, a quarter or the middle of the screen, and moves it to another monitor, of however many there are. There it stands in the middle at the size it has, made smaller only when it would
  not fit, and one that filled its monitor fills the next. The agent asks Windows for it and looks where the window came to stand, so a monitor's size and scale do not matter. On Linux the window manager places the windows.
- **It closes a window with `close_window` alone**, which asks the program as its button does, so that it can ask about what is not saved. `Alt+F4` is never pressed. After one window is closed the next is held back once.
- **It scrolls by a page**, which it measures: the part of the window that scrolls, how far a notch of the wheel goes there, and how much is left. A page is a little less than what shows, so no line is missed.
- **It reads back what it typed**, where the field says what it holds, and types nothing while the person holds Ctrl, Alt, Shift or the Windows key.
- **On Windows it reads what a window holds by name**, from the program itself (UI Automation), and clicks a thing by its name. What
  has no name is clicked in a box from 0 to 1000 across and down the newest picture. A description that is no name is taken for what stands in its box, when they have a word in common and nothing else fits it better. A window that
  is off limits is not asked, and a password is never read.
- **It opens a folder or a document by its path**, and never a program, a script or a shortcut that way.
- **It asks nothing.** There is no confirmation of any kind.
- **Two quick presses of Escape stop it**, from any window. What it is doing is cut at once, keys and buttons it holds are let
  go, the harness cancels its turn and drops what waits behind it, and only something the person asks afterwards is done.
  With nobody listening for the stop, nothing acts. The agent's own Escapes do not count.
- **It never starts on its own:** a call of a turn no person started is refused.
- **Files go to the recycle bin and never past it.** It does not press `Shift+Delete`, answers Windows' question whether to delete for good with Escape alone, and
  deletes nothing while the bin is switched off. A file that is only in OneDrive is left, since Windows does not put it in the bin. On Linux nothing stops a
  click on a menu's "Delete permanently"; the assistant is told not to.
- **It does not use** what stands in `off-limits.json` (below), nor, on Windows, a window that runs as administrator, where the
  person's Escape cannot be heard.
- **The speaking bubble** stands at the lower right of the monitor while it has a task, when no app shows it
  (`../kgsm-docs/decisions/0193-the-speaking-bubble-is-the-same-on-every-surface.md`). It is in no screenshot, and clicks pass
  through it.

## The agent's settings

The program is the agent when it is started as `tks-desktop agent`, and always on Linux. Environment variables, given by the harness in `Assistant:Agents:<id>:Environment`:

| Variable | Default | |
|---|---|---|
| `TKS_DESKTOP_HARNESS` | `http://127.0.0.1:8082` | where the harness listens |
| `TKS_DESKTOP_AGENT` | `desktop` | the id the harness knows this agent by |
| `TKS_DESKTOP_PICTURE` | `3840x2160` | the size a screenshot is made to fit; the harness scales it to the size its model reads |
| `TKS_DESKTOP_ACCENT` | `#40A0C0` | the bubble's colour |
| `TKS_DESKTOP_BUBBLE` | `on` | `off` where the app shows the bubble |

The harness offers every agent its `monitor`, which has no use here: the harness beside this agent switches it off
(`Harness__Tools__Defaults__monitor=false`).

## What is off limits

`off-limits.json`, beside the program, lists the programs and windows the agent does not use and the tools it goes without; it
says itself what each part means. As it comes, it holds terminals and the page the person talks to the assistant on. To change
it, copy it to `%APPDATA%\tks-desktop\` on Windows or `~/.config/tks-desktop/` on Linux and edit the copy, which is then read in
its place. A change takes a restart of the assistant and no new build. A list that does not read keeps the agent from
starting, and the harness's log names what is wrong with it.

What the person chooses under *Programs* in the app's settings stands in `choices.json` in that same folder: the programs they added, and
whether terminals stay off limits. The agent reads it as each request begins, so it needs no restart. While it does not read, what was chosen
before still holds, and a start is refused as with the list. The app's settings window is off limits always.

## Where it runs

- **Windows 10** from version 2004, never as administrator.
- **Linux in an X11 session**, with a window manager that keeps the common hints (`_NET_ACTIVE_WINDOW`, `_NET_CLIENT_LIST`), as
  i3 does. Under a compositor the bubble is see-through; without one it is cut to its outline. X keeps no window out of
  a picture of the screen, so the bubble goes clear for the moment one is taken.
- **Not under Wayland**, where it says so and ends: each compositor has its own way to be seen, worked and listened to.
- **Not on macOS**, for which it has no `Platform`.
