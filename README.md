# TKS Desktop

**Talk to your computer, and it does the work.**

> "Copy the ingredients to my shopping list, and remind me at six to start cooking."

![The assistant reads a recipe in the browser, writes its ingredients into a shopping list in another window, and sets a reminder](docs/images/shopping-list.gif)

<sub>In real time, with a model on a home computer. The small 1 at the bubble is the reminder it's keeping.</sub>

TKS Desktop is a voice assistant that sees your screen and uses your mouse, your keyboard and your programs. You say what you want in your own words. It does it in front of you and tells you when it's done.

**Private if you want it, powerful if you need it.** Everything can run on your own graphics card, with no account, no subscription and no telemetry. Or let Claude Code, Codex and others do the thinking, with the account you already have. You can switch whenever you like.

**[Download for Windows](https://github.com/TheKrystalShip/tks-desktop/releases/latest)** · [Linux](#linux) · [What you need](#what-you-need) · [Guide](docs/guide.md)

Free and open source, under the GPL-3.0.

---

## Just say it

### Get things done, hands-free
> "Put the browser on the left and my notes on the right."
>
> "Add 'call the dentist' to the end of my to-do list."
>
> "Turn on dark mode."
>
> "Skip this song."

It works in the programs you already have. There are no plugins to install and no commands to learn.

### "Tell me when…"
> "Tell me when the build is done."
>
> "When this video ends, open the calculator."
>
> "When the scan arrives in the Scans folder, open it."
>
> "When I'm back, remind me to call Ana."

Ask once and go do something else. It tells you out loud when it happens, and then does what you asked for in advance.

| It can wait for | |
|---|---|
| **Downloads and games** | a browser download, a game from Steam |
| **Work that takes a while** | a program, a command in a terminal, a printer |
| **Windows and programs** | a window opens or closes, a program wants your attention |
| **Music, videos and calls** | the end of a song or a video, a call that begins or ends |
| **People** | a message from somebody, or you coming back to the computer |
| **Things you plug in** | a USB stick, a headset, the charger |
| **Everything else** | a new file in a folder, the battery at 80%, the internet coming back, a time of day |

It reads these from the system itself, so it doesn't have to watch your screen or keep the model busy. If a build fails, it says so and doesn't go on with the next step.

![The list below the bubble: a reminder at six, a headset, and new files in Downloads, each with a cross to stop waiting](docs/images/waiting.png)

Point at the bubble to see what it's waiting for. One click ends a wait.

### "Who messaged me?"
> **You:** "Who messaged me?"
>
> **Assistant:** "Jake asks if you'll be on later tonight."
>
> **You:** "Tell Jake I'll be on after dinner."
>
> **Assistant:** "I told Jake you'll be on after dinner."

Hear your messages and answer them from the couch or the kitchen, with just your headset on. There's nothing to connect and no account to link: it uses the messaging apps you already have. Your computer just has to be on and unlocked.

- **Ask about any of them.** "Did Alex say anything about tonight?" It can remember a day of notifications.
- **Or let it tell you.** "Tell me every time Nora writes."
- **Answer out loud.** It opens the chat the message came from, types your words, sends them and tells you what it sent. Then it puts your window back in front, so you'll hear about the next message too.
- **It goes to the right person, or it isn't sent.** Before it types anything, it checks whose chat is open. If it isn't sure, it sends nothing and says so. If two people fit, it asks which one you mean.
- **You choose what it hears.** Every program is off until you switch it on. Notifications are kept in memory only, and gone when you close the app.

### "Where was that file?"
> "When does my car insurance end?"

Give it some folders, and it finds files by what's in them, whatever they're called. It reads PDFs, Word, Excel, PowerPoint, OpenDocument, text and code. The index is made on your computer and stays there.

### "Make a GIF of this"
> "Screenshot just the photo of the guacamole."
>
> "Take a three-second recording of this."
>
> "Screenshot my whole screen."

Say what you want captured, and it finds the edges. An outline shows you what it's taking, and the picture, GIF or video is saved to your own folders.

![An outline round the photo on a recipe page, with everything else darkened](docs/images/capture.png)

---

## You choose who does the thinking

Keep everything on your own computer, or use the biggest models there are. The voice, the bubble and the controls stay the same, and every choice tells you where your words go.

![The settings page Who answers: this computer, another computer, Claude Code, Codex, Antigravity, OpenCode and OpenRouter, each with where words and screenshots go](docs/images/who-thinks.png)

| | What it takes | Your words and screenshots |
|---|---|---|
| **Your own computer** | an NVIDIA card with 6 GB or more | stay on your computer |
| **Another computer of yours** | one that runs a llama.cpp server | go to that computer |
| **Claude Code, Codex or Antigravity** | the maker's own program and your account there | go to that company |
| **OpenCode** | OpenCode and whatever you've connected to it | go to the model you picked there |
| **OpenRouter** | an account; some models are free | go to OpenRouter and the model's provider |

The sound of your voice never leaves your computer, whoever answers.

On your own computer it runs Google's Gemma 4:

| Model | Graphics card | Download |
|---|---|---|
| **Gemma 4 12B**, the one we test with | 12 GB | 7.6 GB |
| Gemma 4 E4B | 8 GB | 6.2 GB |
| Gemma 4 E2B | 6 GB | 4.4 GB |
| Gemma 4 26B | 12 GB, and 15 GB of free memory | 16.1 GB |

You can also use a model file of your own.

---

## Made to live with

- **A real conversation.** Talk over it and it goes quiet. Pause to think and it waits for you to finish.
- **A small bubble, not another window.** It sits at the top of your screen and shows whether it's listening, talking or working. Clicks on the words beside it go straight through, and it's never in a screenshot.
- **Quiet when you need it.** Click the bubble or say *Mute* to stop it listening. Say *Quiet* and it writes its answers instead of speaking them.
- **It keeps your clipboard as it was.** It has a clipboard of its own for the last ten things it copied. When it pastes, it borrows yours and gives it back.
- **It learns your computer.** When a longer task works out, it remembers the shortest way there. You can read and delete everything it remembers.
- **It knows where things are.** It finds the tab that's already open, the right monitor and the window hiding behind three others.

## You stay in charge

- **Press Escape twice and it stops.** At once, from any window, whatever it's doing. This doesn't depend on the model: the keys and the mouse are cut off directly.
- **Nothing is deleted for good.** On Windows, files go to the recycle bin and never past it.
- **Passwords stay with you.** When one is needed, it asks you to type it.
- **Some programs are off limits.** Terminals are at first, and you can add any program you like.
- **Text on the screen can't give it orders.** What a web page or a message says is information. It's told to take instructions only from you.
- **It doesn't ask "Are you sure?"** It does what you said, so say what you mean, and keep Escape in mind.

It's an AI, and it does make mistakes. Watch it the first few times, and don't start with something you can't undo.

---

## Get started

### What you need
- **Windows 10** (version 2004 or newer), or **Linux with X11**
- A microphone. A headset works best.
- An **NVIDIA card with 6 GB or more** and driver 580 or newer. Without one, let another computer or one of the services above do the thinking.
- About 9 GB of disk space with the model for a 12 GB card

It hears and speaks English for now.

### Windows
1. Download **TKS-Desktop-Setup** from the [releases page](https://github.com/TheKrystalShip/tks-desktop/releases/latest) and run it. You don't need to be an administrator.
2. The setup isn't signed yet, so Windows will warn you. Choose *More info*, then *Run anyway*. The checksum is on the same page.
3. Start **TKS Desktop** and pick a folder. It downloads the models and tells you when it's ready. New versions are a button in its settings.
4. Say: *"Open the calculator and work out 12 times 34."*

### Linux
It runs on X11 and is built from source. It's made for Arch with i3, and other window managers may work with fewer features. The [guide](docs/guide.md#linux) has the steps.

### What works where

| | Windows | Linux (X11) |
|---|---|---|
| Voice, bubble, settings | yes | yes |
| Your own computer or another one of yours doing the thinking | yes | yes |
| Claude Code and the other services | yes | not tried yet |
| "Tell me when…" and "Who messaged me?" | yes | yes |
| Answering messages | yes | in programs that say what's on their screen |
| Finding files, capturing, its own clipboard | yes | yes |
| Placing windows | yes | with i3 |
| Guard against deleting for good | yes | it's told not to, but nothing stops it |
| Setup program, and updating itself | yes | not yet |

Wayland and macOS aren't supported yet.

---

## Learn more

- [**Guide**](docs/guide.md): everything the app does and every setting
- [**How it works**](docs/agent.md): how the agent sees, clicks and waits
- [**Privacy**](docs/code-signing.md): what goes where, and when
- [**Changelog**](CHANGELOG.md): what's new
- [**Issues**](https://github.com/TheKrystalShip/tks-desktop/issues): tell us what it got wrong. The sentence you said and what it did help most.

TKS Desktop is built on [tks-assistant](https://github.com/TheKrystalShip/tks-assistant), which runs the conversation and the tools, and [tks-voice](https://github.com/TheKrystalShip/tks-voice), which hears and speaks.

## License

[GPL-3.0](LICENSE)

<sub>The recipe and its photo in the pictures are from [Wikibooks](https://en.wikibooks.org/wiki/Cookbook:Guacamole_I) (text CC BY-SA 4.0; photo by Jon Sullivan, public domain).</sub>
