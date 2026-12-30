# Guide

Everything the app does and what can be set in it. What it is for is in the [README](../README.md), and how the agent under it works in [agent.md](agent.md).

## Using it

It is seen as the speaking bubble, at the top of the first monitor in the middle, and the words beside it:

| The bubble | Means |
|---|---|
| faded | the models are loading: nothing is heard yet |
| whole, breathing | it hears |
| moving, with rings | it talks |
| smaller | it hears the person talk |
| with a crossed microphone | muted, or Windows gives it no microphone |

- **The words beside the bubble** are the person's on its left, as they are spoken, gray while they may still change, and in the end as they were heard, and the assistant's on its right: the step it is at and the window it names for it, one segment for each part of its own
  to-do list, and then the sentence it is saying. They come and go by themselves. A side is seen through while the mouse is on it, every click goes through it, and no screenshot has it.
- **Pointing at the bubble** shows the last exchange below it, with a button to copy the answer; while the assistant works, the parts of the job, what it thinks as it thinks it, and the keys that stop it.
- **It says that it thinks** once that takes more than two seconds. Afterwards *Thought for 12 s* above the answer opens what it thought; two arrows move a long one. None of it is read aloud. Gemma thinks first where that is switched on in the settings, and a service as it does by itself. One that keeps its thoughts to itself, as Codex does, has the word and the time alone.
- **The speaker at the bubble's foot**, there while it is pointed at, takes the assistant's voice away and brings it back, as *Quiet* and *Speak* do. What it answers is written beside the bubble meanwhile. It stays silent, over a restart too, and the crossed speaker stays with it.
- **The stop at the other foot**, there while something is at work or being said, does what two presses of Escape do.
- **A click on the bubble** mutes the microphone and unmutes it. Asking it aloud to stop listening mutes it too. Saying *Mute*
  leaves the microphone open for *Unmute* alone (the four words are the person's to change, in the settings under *Speech*): what else is said meanwhile goes no further than this computer's own recogniser, and is kept nowhere. **A right click**, the
  icon beside the clock, or the button on the taskbar opens a menu with *Mute microphone*, *Settings* and *Close TKS Desktop*, and with what it waits for.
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
- **It writes back.** "Tell Jake I'll be on after dinner": it opens the chat the notification came from, checks that it is that chat, writes, sends, and says what it sent and to whom. Then the window that was in front comes back, so that the next message brings a notification again.
  - **It sends only where it is sure.** The chat has to have the name of the one who wrote, or to have opened by their notification and show their message. Otherwise nothing is sent, and it says so. Where two people fit, it asks which one. What the person began to write there stays as it is.
  - **Whoever has not written in the last day** cannot be answered this way.
  - **With the screen locked** it can do nothing on the computer, this neither.
  - **On Linux** the notification cannot be clicked, so it finds the chat in the program. Discord, Chromium and other programs built on it say what stands in them only when they are started with `--force-renderer-accessibility`; without it nothing is sent.
- **Two quick presses of Escape** silence it and cut what it does. The bubble leaves for a moment to say so.
- **Task Manager** shows it as one app, *TKS Desktop*, with everything it runs within.
- **Closing it** ends the model server, the harness, the front, the speech daemon and the agent, also when the app is killed. What the
  agent opened for the person stays open.
- A conversation lasts as long as the app is open.

## What it needs

- Windows 10 from version 2004, and leave for desktop apps to use the microphone. The setup program installs Microsoft's WebView2 where it is missing.
- Or Linux with X11 and a compositor such as picom, WebKitGTK 4.1 built with the microphone (Arch builds it so), and PipeWire. Windows are arranged there on i3 alone, and videos need `ffmpeg`.
- An NVIDIA card with 6 GB or more, and a driver from version 580. Without one, a llama.cpp server on another computer that does have what a model needs.

## Installing it

### Windows

The setup program is on the [releases page](https://github.com/TheKrystalShip/tks-desktop/releases). `TKS-Desktop-Setup-<version>.exe` installs it for the person who runs it, with no administrator, and a newer one installs over an older one. **From then on the app updates itself:** it asks for a newer version as it opens and every hour, and *Settings*, *About* has the button that gets it and then restarts into it. The menu of a right click on the bubble says so as well. It never restarts by itself: when it is closed instead, the update is installed as it opens the next time. The settings, the memory and the models stay. Windows warns of a program it has not seen often: *More info*, then *Run anyway*.
On its first start the app gets the rest itself, what hears and speaks among it, about 9 GB with the model for a card of 12 GB, into a folder the person picks. A download that is stopped goes on from where it was, also after the app was closed.

### Linux

There is no setup program yet. It is built from the sources, and `deploy-linux.sh` puts it on a computer over ssh, for the person who signs in:

```bash
scripts/publish.sh <folder>/build && scripts/bundle.sh <folder> linux
scripts/deploy-linux.sh <host> <folder>
```

## Who answers

**Who answers** is picked in the settings, under *Model*: this computer, another computer, Claude Code, Codex, Antigravity, OpenCode or OpenRouter. Each is an entry of the same kind, with *Use*, and under it stands what it reports and lets be set. What is chosen for one that does not answer is what it begins with.

**Another computer** is a llama.cpp server (`llama-server`) that this one can reach. It needs its address, and its key where it was started with one. The model there has to read pictures and to give a conversation 16,384 tokens or more. Its context is shared by its slots, so a server with two needs twice that. The app uses the last slot alone. The words and the screenshots go there, and nothing encrypts them where the address begins with `http://`.

### The models of this computer

| Model | Download | Graphics card | |
|---|---|---|---|
| Gemma 4 12B | 7.6 GB | 12 GB | the one the assistant is tried with |
| Gemma 4 E4B | 6.2 GB | 8 GB | |
| Gemma 4 E2B | 4.4 GB | 6 GB | |
| Gemma 4 26B | 16.1 GB | 12 GB | and 15 GB of free memory |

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

## Finding files

The person gives the assistant folders to search, in the settings under *Files*: Documents, Downloads, the desktop, Pictures, or any other. It then finds a file by what is in it, whatever it is called. What fits a message stands beside it with the file's path, and the assistant asks for more by itself (`recall`).

- **Read:** text, Markdown, code, PDFs with text, Word, Excel, PowerPoint and OpenDocument. Photos, videos and paper that was scanned as a picture are found by their names. A file that is only in OneDrive or its like is not touched.
- **Names and words are read as a folder is added,** and again when something in it changes. **Finding by meaning needs an index,** which *Start indexing* makes on the graphics card: the page says how long it takes. The language model and the voice make room meanwhile, unless another company's agent answers. A few new files are indexed by themselves, on the
  processor, and every search runs there too, for about 1 GB of memory.
- **The model that finds them** is the person's to choose: EmbeddingGemma 2 (310 MB, recommended), Qwen3 Embedding 0.6B or 4B, BGE-M3, or an embedding model of their own as a GGUF file. Each has an index of its own, so another one means indexing again.
- **How well a file has to match** to stand beside a message is set there as well. Each model has a measure of its own; the 72% it begins with was measured with EmbeddingGemma 2.

## Where things are

| Folder | What |
|---|---|
| `%LOCALAPPDATA%\Programs\TKS Assistant` | the program: `tks-desktop.exe` (the app and the agent), `off-limits.json`, tks-assistant's `harness\` and `front\`, and `voice-page\` |
| the one picked on the first start | `llama.cpp\`, `speech\` with tks-voice, `speech-card\` with Whisper's library for an NVIDIA card, `models\`, `voice-models\`, and `outside\` with what answers online. While an update is being got, `tks-next\` has what it needs. One that has them already is used as it is |
| `%LOCALAPPDATA%\tks-assistant` | what the app and the harness keep: `app.json`, the pages' profile, the assistant's memory, `clipboard\` with the last things it selected, copied or captured, `homes\` with the sign-in of Codex and Antigravity, the settings OpenCode runs with here and the key of OpenRouter, `avatars\<id>.txt` where the person put one who sits in the bubble while that agent answers (`Avatar.cs` says how it is written), `update\` with an update until it is installed, and `logs\` (`app.log` and each program's output, the run before as `.log.1`) |

A `settings.env` in that last folder, with a `KEY=VALUE` on each line, gives every program the app starts another setting than its own (`SettingsFile.Defaults`), such as `LLAMA_ARG_CTX_SIZE`. It is read as the app starts. The models
are the settings window's to choose.

## Building and publishing it

GitHub builds the setup program from a tag and publishes it, and a computer of one's own is updated over ssh without either: [releasing.md](releasing.md). The programs are native, so they are built on Windows.
