# Changelog

## 0.48.0

- **On Windows it updates itself.** Under *About* in the settings one button checks for a newer version, gets it, and restarts into it. It checks by itself as the app opens and every hour, which can be switched off, and never restarts by itself. An update that is ready when the app is closed is installed as it opens the next time, and one that was cut off, by a power cut for one, is done again.
- **Only what we signed is taken.** Each version carries a signature made with a key that is not on GitHub.
- **The setup program is 38 MB, where it was 284.** What hears and speaks is a download of the first start, as the models are, and an update gets it again only when it has changed.
- What a newer version needs is got by itself when it opens, also while another company's agent answers. There the page of the first start came up, and its button did nothing.
- Settings that do not read are kept beside the new ones, in place of being written over.

## 0.47.0

- **It writes back.** "Tell Jake I'll be on after dinner" opens the chat Jake's notification came from, writes and sends, and says what was sent and to whom.
- **It sends only in the right chat:** known by the name in the window's title or in the field, and by the message that stands there. Where it is not sure it sends nothing and says so, and where two people fit it asks.
- **The window from before comes back,** so that the next message brings a notification. So it is after an answer that was not sent, too.
- **On Linux, what a page of Chromium's tells comes without the page's address** before it.
- A new tool, `reply`. A person's own `off-limits.json` can switch it off by that name.

## 0.46.0

- **It shows that it thinks.** After two seconds the word stands beside the bubble, also between two steps, where the step before stood until the next one.
- **What it thinks can be read:** pointing at the bubble shows the last lines as they are written, and how long it has thought. Afterwards one line above the answer opens all of it, also after a stop, and *Copy* takes it. None of it is read aloud.
- **Claude Code tells its thoughts too,** in Anthropic's summary. A service that keeps them to itself has the word and the seconds.
- **The card below the bubble is not cut off.** Of what is waited for it has as many rows as fit, and the rest behind *All*. A captured picture is smaller beside them.

## 0.45.2

- **It is called TKS Desktop,** in its menu, its settings, its shortcuts and its setup program. An installation is updated in place, with its settings and models as they are.

## 0.45.1

- **A folder with a long path is watched and no other.** The path was cut at 80 characters, and a folder of a similar name could be taken for it.

## 0.45.0

- **It waits for what comes to the computer:** a new file in a folder, a USB stick or a memory card, a headset, the battery at a level the person names, the charger, the internet that is back, and the end of printing. It does then what was asked for in advance: "when the scan arrives in the Scans folder, open it".
- **A file counts once it is there whole.** One that a program is still writing, and a download of a browser, is waited for to its end. Several that come together are told as one.
- **A printer that stands still says why,** such as that it is out of paper, and is waited for on. A document that was cancelled is told as that, and what was to follow is not done.
- **What comes is a click away:** *Show in folder* for a file, *Open* for a drive.
- **Whatever stands still can be ended with its cross,** also where nobody knows how far it is.

## 0.44.0

- **It waits for what happens on the computer:** a program or a command in a terminal ends, a window opens or closes, a program wants attention, a song or a video ends, a call begins or ends, the person comes back. It tells of it aloud and does then what was asked for in advance, each time where that is asked for.
- **A command that ends with an error is told as that,** and what was to follow it is not done.
- **The list shows how each stands:** the build runs for four minutes, the video has twelve left, with a bar where the end is known.
- **What cannot be waited for is said at once,** with what there is: the open windows, the commands in the terminals, what plays.
- **A wait goes on when another model is chosen,** a download's too.

## 0.43.0

- **"Who messaged me?"** The app keeps the notifications of the programs the person switches on, for a day and in memory alone, and the assistant answers out of them: who, where, when and what. "Did Alex say anything about tonight?" finds one by a person, a program or a word.
- **It waits for a message as it does for a download,** and does then what was asked for in advance: "when Nora writes, open the calculator". "Every time" is told every time.
- **Every program is off until the person switches it on,** in the settings under *Programs*. The list is the system's own of the installed programs. Switching one off erases what was kept of it, and *Erase* all of it. The assistant can open that page and cannot switch.
- **The settings say where it goes** when another company's model or another computer answers.
- It needs harness 25.12 and front 6.4.

## 0.42.0

- **The assistant waits for things and says when they are over:** a download of Firefox, Chrome, Edge and their like, a game that Steam downloads, or a time. "Tell me when this download is finished" is all it takes. It says so aloud, also while the microphone is muted, or on the screen alone (the settings' page *Waiting*).
- **It does then what was asked for in advance,** such as opening the file. It says what it does, and begins once nobody has touched the mouse and the keyboard for four seconds. After the emergency stop nothing is done by itself until the person has asked for something new; what is over is still told.
- **What it waits for is seen:** a number at the bubble, the list in the card below it, and a page of the settings with what ended today. A cross ends a wait, and *Undo* takes it up again. A tick at the bubble says that something ended while nobody was there.
- **The system says when something is over,** as a browser renames its file and Steam writes its own. A look every 15 seconds at most is for how far it is, and asks no model.
- **A model the app downloads stands in the same list.** Its cross ends the download.
- **The menu says how many waits end with the app,** and leads to them.
- It needs harness 25.11.2 and front 6.4.

## 0.41.0

- **On i3 the assistant moves windows as i3 does,** by its own orders and not by the person's shortcuts: to a side of the screen with as much of it as is asked for, onto another workspace or monitor, over the whole screen, floating, out of sight and back. It shows another workspace, and knows on which one each window is.
- **On X11 it has its clipboard,** as on Windows: what it selects, copies or captures goes in, it pastes from there, and the person's own clipboard is given back.
- **On X11 it captures the screen** as pictures, GIFs and videos, with the outline round what is captured. A video needs the program `ffmpeg`.
- **On Linux "the text editor", "the browser" and the like are the ones the person has chosen,** and a folder opens in a file manager, also where the system gives folders to a terminal.
- **A program that has its window on another workspace is shown there** when it is opened again.
- **What is only selected is said not to be in the person's clipboard.** Asked to copy something for them, the assistant stopped after selecting it.

## 0.40.0

- **The app runs on Linux with X11,** by voice as on Windows: the bubble and the words beside it, the first start, the settings, the menu in the tray and at the bubble, talking over it, the emergency stop, the search of the person's folders. `scripts/bundle.sh <folder> linux` and `scripts/deploy-linux.sh` put it on a computer. There is no setup program for Linux yet, and the clipboard, arranging windows and captures are still missing there.
- **Its own voice and whatever else the computer plays are taken out of the microphone** on Linux by PipeWire's canceller, a small program that runs with the app.
- **A computer without a card gets the small build of llama.cpp for searching files,** 25 MB in place of 600.
- **The words below the bubble leave while its menu is open.** They covered the last line of it on Windows, and took clicks that were meant for it.

## 0.39.0

- **A model on another computer can answer:** *Another computer* under *Who answers* takes the address and the key of a llama.cpp server and finds the rest by itself: which model it has, whether it sees the screen, and how much a conversation may hold. What does not fit is said in the row that has to change.
- **A computer without an NVIDIA card can run the app.** The first start asks for the other computer and gets the speech models alone; what hears runs on the processor, with Whisper base recommended.
- **When that computer goes away,** the settings and the card beside the bubble say so. It is asked again by itself.

## 0.38.1

- **On Linux a click on a file or a folder says that it only selected it,** in file managers and in the dialogs to open or save, as on Windows. A click that did open something is no longer said to have selected it, on either.
- **The lines of a web page's lists are told once,** where Firefox told each link a second time with the list's mark before it. With the noise the assistant accepted cookies that it refuses without.
- **A field takes the name of the label beside it** on Linux.

## 0.38.0

- **On Linux the assistant knows what stands in a window by name,** as on Windows: buttons, menus, fields with what they hold, the dialog in front, whether a page goes on below, and the text that is selected. It clicks and writes by name, and works from the picture where a program says nothing, as some file managers do of their files. A program that was open before the assistant started may stay silent until it is opened again.
- **What plays is known and controlled on Linux,** by MPRIS: "next song", "pause".
- **The bubble keeps still on Linux** for a person who told their desktop so.

## 0.37.1

- **The desktops are kept apart in the code,** so that each one of Linux can be added without touching the others. Nothing the assistant does on Windows or on X11 is another.
- The agent writes in its log which desktop it found and what is not there on it, and a session it does not work is named with what it does work.

## 0.37.0

- **The model is told how common things are done in the window it works in,** on Windows: moving, copying and renaming a file, going back a page, the end of a document. A note of a few lines comes the first time a file manager, a browser or a text document is shown in a request. Each line was done on Windows as it says.
- **Every instruction stands on its own,** as if it were the only one the model reads.
- **A file is pasted into the folder that was clicked:** the assistant opens it for that, where the file landed beside itself. What is cut or copied and not pasted yet is said as another folder is shown.
- **A window is found by the name it is told with,** its program behind it.
- **A second click opens a file only right after the first.** One that was clicked, pasted elsewhere and clicked there was opened.

## 0.36.1

- **The assistant's instructions and the descriptions of its tools are in plain words, and shorter:** the instructions by a third.
- **A program's own Paste button pastes what the assistant put in its clipboard in the same request,** where it pasted the person's.
- **The local model is no longer offered a second assistant** (`subagent`): there is one model and one screen.

## 0.36.0

- **The assistant has a clipboard of its own,** on Windows. The last ten things it selected, copied or captured go in by themselves: texts, pictures and videos, and files that it copied or opened by their path. A new tool, `paste`, puts one of them into a field, below a line of a document, into a chat or a folder. It takes a file by its path too, and what the person copied themselves. So "record this and send it to Jake" ends in the chat, and a page goes into a letter whole.
- **It is told what is in it beside each message,** with where each thing came from and how long ago, and it is all there after a restart. It is kept in `%LOCALAPPDATA%\tks-assistant\clipboard`, and what a newer thing pushes out is erased from there.
- **The person's clipboard stays theirs.** A paste borrows it and gives it back once the program has read what was pasted, which Windows tells. What nobody took is said. The assistant is told what sort of thing stands there, a text, a picture or files, and reads it when it is asked to paste it. What the person asks to have copied for them stays on theirs.
- **Not kept:** what a password field holds, and what its program marks as not to be kept.
- **A page that goes on is scrolled more often** before the assistant says that something is not on it.
- It comes with harness 25.8.2, which remembers a way that worked without the number an entry had.

## 0.35.0

- **The assistant captures the screen for the person:** "take a 3 second recording of this", "make a gif of the windmill", "screenshot my whole screen". A new tool, `capture`, on Windows. A recording is an MP4 without sound, of 30 seconds at most, or a GIF when the person asks for one. It goes to the person's Videos, and a picture to their Pictures.
- **"This" is the page of a website,** without the tabs and the address, and the whole window of any other program. A part of a page is taken with its own edges, where the program tells of them.
- **It is seen what is captured.** A dashed outline opens round it, everything else is darker until it ends, the line is red while it records, and a red dot stands on the bubble. None of it is in the file.
- **A still of it stands under the bubble** afterwards, for whoever points there. A press opens the file, and *Show in folder* shows where it is.
- **Nothing is kept of a recording that was stopped,** by two presses of Escape or the stop on the bubble. A protected video comes out black, so the assistant says that it cannot be captured.

## 0.34.1

- **The slider for how well a file has to match keeps the keyboard** after each step, and goes on from where it was moved to.
- **A new file is found soon after the app started,** not up to two minutes later. It takes a harness from 25.8.1.

## 0.34.0

- **The assistant finds the person's files, by what is in them.** Folders are given to it in the settings, under *Files*. What fits a message stands beside it with the file's path, so "When does my car insurance end?" is answered from a PDF called `scan_0043`. PDFs, Office documents and text are read; photos and scans are found by name; what is only in OneDrive is not touched.
- **Indexing begins when the person says so** (*Start indexing*), with how long it takes. It uses the graphics card, and Gemma and the voice make room meanwhile; with another company's agent the assistant goes on. A few new files are indexed by themselves on the processor, where every search runs.
- **The model that finds files can be chosen:** EmbeddingGemma 2, Qwen3 Embedding, BGE-M3 or one of the person's own. How well a file has to match is a setting too.
- **The memory is searched by meaning** once such a model is there.
- **The settings window opens wider,** for the page.
- It takes a harness from 25.8.0.

## 0.33.0

- **What worked is remembered.** After a request that took three actions or more, whoever answered is asked in the background for the shortest way, which becomes a line of the person's memory: what it is for and the steps, never a position on the screen or a text that was typed. The next time the model goes that way. The lines are on the settings' memory page. It takes a harness from 25.7.1.
- **An address that is open in a tab is shown there** and not opened a second time, in Firefox, Edge and Chrome, whatever the tab's title says.
- **A tab of Edge is called by its title,** without the memory it takes.
- **The local model writes itself no to-do list,** which nobody saw and which cost two rounds, and reads its memory anew before the person speaks again.

## 0.32.0

- **What plays is paused, played and skipped at once,** whatever window it is in (`media`, on Windows): the program is asked through Windows, as a keyboard's keys do, and what it says then is the answer. What plays stands beside each message.
- **A menu that is open is shown and read alone,** one that a web page draws too, and what moves behind it is not waited for.
- **What moves by itself holds nothing up.** What changed while the model was reading is passed over, and a video or a stream is told apart after some six tenths of a second, where it took two seconds.
- **Windows says when a window opens, closes, comes to the front or changes its title, and when a menu does,** and what waits for that goes on at once. A window that opened and closed in between is told of.
- **A click that describes a thing in place of naming it is made,** when the box is around it and nothing else fits the words better: "Pause button in the bottom bar" is "Pause".
- What Firefox goes on naming of a menu that is closed is left out.

## 0.31.0

- **The assistant can be silenced without being stopped.** *Quiet*, or the speaker at the bubble's foot, ends the voice at once while the answer goes on being written beside the bubble, until *Speak* or another click. It stays so over a restart.
- **A stop at the bubble's foot** does what Esc Esc does. Both are there while the bubble is pointed at; the speaker stays while the assistant is silent.
- **The words for it can be changed,** with those for the microphone (*Mute*, *Unmute*), in the settings under *Speech*.
- It takes a harness from 25.6.0.

## 0.30.1

- **OpenCode shows every model it has, the free ones too.** When it refuses one, the card says that no free requests are left and offers another model.
- **An OpenCode without any model is told as that,** and whoever answered before goes on. It was told as not signed in, whatever the person did. It takes a harness from 25.5.0.

## 0.30.0

- **A model of OpenRouter can answer,** of all the person's account may use, the free ones too. Signing in happens in the browser and leaves the app a key, which Windows encrypts. The settings say how many of the day's free requests are used and what credits are left. It takes a harness from 25.4.0.
- **A long list of models is searched,** says what each costs, and why one cannot be picked.
- **When a model is overloaded or its allowance is used up,** the card offers another model, which opens the settings at the list.
- **OpenCode answers with what the person connected in their own OpenCode,** so whoever uses it already has nothing to sign in to.

## 0.29.0

- **OpenCode can answer.** It is one more entry of *Who answers*, from version 2.4.4, for an account with a plan or credits. Its free models answer in OpenCode alone, and are not offered. It takes a harness from 25.3.0.
- It has no installer for Windows, so it is told as not installed and has no *Install*. The app finds it once it is there.

## 0.28.1

- **Claude Code has to be 2.1.327 or newer,** which is what joins it to the app asks for. An older one was taken, signed in to and shown as in use, with no models to pick and no answer to anything.
- When something is to be had again is told by the hour for the next day, and not as "until Tuesday" shortly before midnight.
- One that starts and opens no conversation is not taken: the one before answers on, and the settings say so. It takes a harness from 25.2.0.

## 0.28.0

- **Claude Code, Codex and Antigravity are installed by the person, from their makers,** and keep themselves up to date. The app looks for them, and what is not there has *Install*, which opens its maker's page. Coming back to the settings looks again. A version older than the ones that were tried says so.
- The app gets only what joins Claude Code (46 MB) and Codex (42 MB) to it. Antigravity needs nothing.
- One that was taken off the computer while it was the one chosen says so, aloud and in the card.

## 0.27.0

- **Codex and Antigravity can answer too,** each on the person's own account with OpenAI or Google. They are in the list of who answers, with the models and the effort they say they have, Codex with a speed and with how much of the account is used. Each has a colour of its own.
- What they keep, the sign-in too, stands in a folder of the app's (`homes`), apart from what the person has of the same program elsewhere.
- It takes a harness from 25.1.0.

## 0.26.0

- **Claude Code can answer in place of the model on the computer.** One press in the settings gets it, signs the person in to their own account in their browser and has it answer. It works the desktop with the same tools, and nothing of its own: double Escape and what is off limits hold for it.
- **The settings have one list of who answers,** this computer among them, each with *Use* and with what it reports under it: its models and what else it lets be set, how much of the account is used and until when, the account, and what it takes of the disk. One that does not answer can be opened and set all the
  same, and begins with it.
- **The models of this computer are one choice.** One that is not there is got and then used, by itself. Deleting has a place of its own, and is offered for the agent too.
- **The bubble shows who answers.** It is orange with Claude Code, and in the palette's colour with a model of the computer. One who sits in it can be put beside what the app keeps, as `avatars\claude-code.txt`; none comes with the program.
- **When it cannot answer it says why:** nobody signed in, nothing left to use, no connection. A card under the bubble stays with what can be done about it, and nothing changes over by itself.
- It takes a harness from 25.0.0 and a front from 6.3.0.

## 0.25.0

- **The assistant has a way to handle windows.** `arrange_window` minimizes, maximizes or restores one, puts it in a half, a quarter or the middle of the screen, and moves it to another monitor. Asked to minimize a window it had none, and tried what it knew: the window's menu, `F11`, `Win+D`, which hides everything, and now and then `Alt+F4`.
- **Any number of monitors, of any size and scale.** A window that goes to another one stands in its middle. Beside each message the assistant is told how many there are and which one each window is on.
- **`Alt+F4` is never pressed.** Closing is a tool of its own, `close_window`, and an answer to `Alt+F4` names both. It asks the program to close, so what is not saved is still asked about.
- **A window is closed on Linux too,** where i3 does not know `Alt+F4`. `arrange_window` is on Windows alone, as a window manager that tiles places the windows itself.

## 0.24.3

- **The first version everybody can install.** The setup program installs the app, and the app gets a model that suits the graphics card, Whisper and Smart Turn on its first start. It needs Windows 10 from version 2004 and an NVIDIA card with 6 GB or more. The first start has only been
  tried with stand-ins for the card so far.
- **What GitHub builds is run before it is published:** the installed app has to load its speech models and say that it hears and speaks. 0.24.1 came out without its speech libraries and was taken back within minutes.

## 0.24.2

- Not published: its build stopped before it began.

## 0.24.1

- **A release is built by GitHub** and stands on the releases page: the setup program with its digest, made from public code alone. It is ready to be signed by SignPath.
- **The licences of everything the app carries** come with it, in `NOTICES.txt`.

## 0.24.0

- **The app has a setup program.** `scripts/installer.sh` makes it: the Windows wizard, for one person, with no administrator. A newer one installs over an older one and closes the app first. Removing it asks whether the models, the settings and
  the memory go too.
- **The app gets what it needs on its first start:** a model that suits the graphics card, Whisper, Smart Turn, the voice, and llama.cpp. Each file is held against its digest, and a download that was stopped goes on from where it was. It says so
  when the card or the disk will not do.
- **The settings have a tab for the model.** Four sizes of Gemma 4 to get, use and delete, or a file of the person's own. When a model does not start, the one before comes back and the page says why. The assistant can be told to think before it
  answers.
- **What hears and what tells that a sentence is over** can be changed for another model in the settings' *Speech*, and the second one switched off.
- **What the app writes stands in `%LOCALAPPDATA%\tks-assistant`** and no longer beside the program: the logs, the model server's key, and a `settings.env`, which is needed only to change something. **An app that was copied to a computer before** asks on its next start where
  the models are: the folder that holds `llama.cpp`, `models` and `voice-models`.

## 0.23.0

- **The settings have a tab for speech:** how long a pause may be before a sentence is taken as said, the processor threads that work out whether the person has finished, whether the recogniser keeps its memory on the graphics card ready, and how
  fast the assistant speaks, with a button to hear it. A change to the last three starts the speech daemon again, and it alone.
- **The recogniser gives its memory on the graphics card back between recordings,** unless the settings say otherwise: 250 MB, for 10 ms. It needs tks-voice 3.2.0 beside it.

## 0.22.0

- **A word turns white once it is certain,** while the person still speaks: two readings in a row have it. Until then it is gray, and it is gray again when a later reading does not have it. All of them are in italics until the sentence is whole.
- **What was said and what is answered is white,** as it was drawn. Both were gray.

## 0.21.0

- **What was said is understood sooner.** A sentence is read at its first quiet and not once the silence has lasted, the recogniser keeps its working memory between readings, and the words that show while the person speaks are read in about two
  thirds of the time. It needs tks-voice 3.1.0 beside it.

## 0.20.0

- **The person's words show while they speak,** from the first second on. They stand in the quiet style and may correct themselves until the sentence is heard, and the assistant acts on what it came to alone. It needs the front 6.2.0 and the
  harness 24.5.0 beside it; with older ones the words still come at the end.
- **A sentence with a pause in it stays whole.** What was said after the pause took the place of what was said before.
- **The words and the card have no edge,** as the bubble has none. A faint line stood between them and their shadow.

## 0.19.0

- **The app has a settings window.** *Settings* in the bubble's menu opens it, and what is changed there holds at once.
  - **General:** the microphone, with a meter of what it hears, the speaker, the monitor the bubble stands on, whether the words stand beside it, and whether the app starts with Windows.
  - **Theme:** every palette of the design system. The bubble, its words and the window change together.
  - **Programs:** the programs the assistant never uses. One is added from those that are open or by its file, and terminals have a switch. It holds from the next request on, with no restart.
  - **Memory:** what the assistant remembers of the person, to read, change and forget.
  - **About:** the version, the model, the logs, and a restart of the assistant.
- **The bubble's menu takes the keyboard and closes on a click elsewhere,** also when it was opened by a right click on the bubble.
- The assistant leaves its own settings alone, and says so when it is asked to change them.

## 0.18.0

- **What was heard and what is said stand beside the bubble, as text.** The person's words are on its left, quieter while they may still go on, and the assistant's on its right: the step it is at, with a bar when it keeps a list of what is to do, and
  then each sentence as it is spoken. A word heard wrong is seen before anything comes of it.
- **Pointing at the bubble brings the last exchange back,** with Copy. While the assistant works it shows the parts of the job and the two keys that stop it. After a stop the right side says how much was done.
- **It is out of the way:** a side is seen through while the mouse is on it, every click goes through it, and it is in no screenshot.
- **It is drawn in the palettes of the sites.** The bubble takes the palette's accent, and keeps it while the app starts.
- The sentence that is spoken needs the harness 24.4.0 beside it. With an older one the step and the last exchange show, and the sentence does not.

## 0.17.1

- **Talking goes to the assistant over one connection,** the Agent Client Protocol's, as messages do. The page asks for nothing else and sends no sign that it is there. It needs the harness 24.0.0 and the front
  6.0.0 beside it. Nothing sounds or looks different.

## 0.17.0

- **Task Manager shows the assistant as one app,** "TKS Assistant" under Apps, with all it runs within, and *End task* on it ends everything. Its programs were strewn over the background processes.
- **The app has a button on the taskbar,** without which Task Manager takes nothing for an app. A press on it opens the bubble's menu, and *Close window* closes the assistant. The assistant does
  not count it among the open windows.
- The programs say what they are: "TKS Assistant – harness", "– front" and "– voice" (harness 23.4.1, front 5.1.2, tks-voice 3.0.1).

## 0.16.1

- **On Linux a folder or a document opens by its path.** Every path was refused there, with "This computer has no program set to open it", though the assistant is told to open files so.
  Where the file manager or the editor is open on another workspace, its window comes to the front.
- **A scroll goes a whole page where a box with a scroll bar of its own slides under the pointer.** The box took what was left of the turn, now and then, and the page went one notch while it was said to have gone a page.
- **A page's title cannot pass for the agent's own words in an answer.** `<` and `>` in a window's or a dialog's title were told as other marks beside a message only, and now everywhere.
- **The model server's port is one setting,** `LLAMA_ARG_PORT`. With another than 8081 the app closed after four minutes. `Llm__Endpoint` in a `settings.env` is no longer read: take it out or leave it.
- **What goes wrong with the bubble or the emergency stop's listening in the app stands in `app.log`.** It was written nowhere.
- `CHECKS_ONLY` with a name that is no check's fails, where it said `ALL GOOD`, and every Linux check runs alone. `tools/grounding` asks with the tools' present descriptions.

## 0.16.0

- **The bubble goes when the harness says that the turn is over** (Linux, where no app shows it). The agent hears it on the connection its tools have, reads no event stream for it, and no longer takes a pause of
  30 seconds for the end. It needs harness 23.2.0: with an older one the bubble stays after the first task.
- **The first thing said after the harness was started again is heard.** The voice page went on listening to a session that was gone for up to 25 seconds (Krystal 32.0.3).
- **The voice page can be talked to without Windows** (`tools/voice-check/run.sh`): a question, a tool, talking over an answer, Mute and Unmute by voice, and a harness that starts again.
- **The trial talks to the harness over the Agent Client Protocol,** as every surface does.

## 0.15.0

- **An action names its window, and the agent brings it to the front.** `click`, `open_item`, `right_click`, `scroll`, `type_text` and `press_keys` take `window`, and without it are for the one in front.
  Asked to scroll what stands behind, the assistant had to think of switching first. The agent waits until the window is drawn, acts there or, when it does not come or is off limits, nowhere, and always
  shows it, as the assistant has not seen it. A box is read on a picture, so what has no name is not clicked in a window that has just come.
- **`switch_window` is gone.** While it was there the assistant called it first and named the window in the next action too. `look` takes `window` to show one. An `off-limits.json` of a person's own that names
  `switch_window` keeps the agent from starting: take the name out.
- **Edge is found by its title.** It has an invisible character in "Microsoft Edge", which the assistant leaves out when it says the title back.
- **After one window is closed, the next `Alt+F4` of the same request is held back once,** and is done when it is asked for again. Asked to "close this", the assistant went on to name the next window, and the next; told in words to leave them, it still did.
- **`Alt+F4` is not pressed where no window is in front.** Windows offers to shut the computer down there. Asked to "close this", the assistant once pressed it again after the window was gone.

## 0.14.0

- **One scroll is one page, and nothing is passed over.** `scroll` takes up or down and nothing else. The agent finds the part of the window that scrolls (what is in a dialog first, then the
  largest), turns the wheel by one notch, sees in the picture how far that went, and turns the rest of a page: 82 % of what shows, on every page of the checks. The assistant used to choose a point and a number of
  notches: it took the middle of the window 97 of 104 times, where a list at the side does not move, and ten notches, "about a page", are up to 1.4 pages on a screen of 1920 x 1080.
- **A scroll says how much is left:** "This is not the end: about 4 more pages below", or that it is the end. A message far down a list was found 3 of 6 times without it, as the assistant took
  three pages for the whole list, and 6 of 6 with it. Where a program does not tell of its parts, as on Linux, the picture alone says how far a notch goes, and what is left is not known.
- **`drag` says that it does not scroll.** The assistant dragged a long text as one does on a phone, and wrote its line in the middle: 9 of 12 right before, 10 of 10 now.
- **A window whose title says that it is not saved is told so as it comes to the front.** "Save what I was writing" reached the letter and said that it was saved: 5 of 8, and 8 of 8 now.
- **What is open on the computer stands beside every message of the person's.** The harness asks the agent for it as a message starts a turn (`what_is_open`, hidden from the
  model) and the model reads it as `<computer>`. It needs harness 22.1.0; with an older one the assistant works without it. Asking for it shows no bubble and leaves the emergency stop as it is.
- **`list_windows` is gone**, as the model knows what it told. An `off-limits.json` of a person's own that names it keeps the agent from starting: take the name out. Naming `what_is_open` there
  keeps the titles of the open windows from the assistant's messages.
- **A window's title cannot end the block it is told in.** A web page writes its own title, so `<` and `>` are told as other marks, and such a title still names its window.
- **A stop pulled while the agent looks again after a refusal is answered as one.** Everything was cut then too, but the call failed and did not say that the person had stopped it.

## 0.13.0

- **The agent knows what is open on the computer** (`ComputerState`): the windows, the one in front, and which stand behind others or are out of sight. It is read around every action,
  in a few milliseconds, and an action's answer says which windows it closed and which opened behind the one in front. An action whose only effect is there is no longer said to
  have done nothing.
- **Closing a window closes that one.** Asked to "close this", the assistant could close the window behind it too, as that came to the front: right 0 of 3, and 17 of 17 since the answer says that
  it was behind the closed one. A window that `Alt+F4` did not close is said to be still open; some programs on Linux do not know the chord.
- **What it knows can stand beside a person's message** as `<computer>`, which a harness has to ask for and none does yet. Put there by the trial, "Save what I was writing" with a
  browser in front is right 7 of 8, and 0 of 4 without: the assistant copied the web page. The words around it matter: a question that needs no screen sent the
  assistant to a search page in 6 of 10, until the list said that a question with nothing to do with it needs no computer. A picture of the window beside it did the same, took longer, and is not given.
- **A web page that goes on below what shows says so.** Asked about something further down, the assistant said that the page has nothing of it: right 1 of 8 before, 11 of 14 now. On Windows.
- **The instructions name the system and its version.**

## 0.12.0

- **Files go to the recycle bin and never past it.** `Shift+Delete` is not pressed. Where Windows asks whether to delete for good (a file too large for the bin, a network
  folder, a file that is only in OneDrive, emptying the bin), nothing but Escape is pressed, and the answer tells the assistant to leave it and say so. The question is
  known by Windows' own words in the person's language, read from Windows. With the bin switched off Windows does not ask at all, so there `Delete`, `Ctrl+D` and a menu's
  "Delete" are refused.
- **On Linux** `Shift+Delete` is refused too. A menu's "Delete permanently" is only seen in the picture there, so the assistant is told not to use it and nothing stops it.

## 0.11.0

- **A web page is shown once it is loaded.** A page whose picture was still for a moment was taken for finished: on nine of ten sites it went on afterwards. The
  browser says when its page is loading, and the agent waits for it, for five seconds at most.
- **A dialog comes first.** What stands in a cookie notice, or in any dialog within a window, is listed first and named as in front; on two of twelve sites its buttons
  were past the last name the model is given. A dialog that opened after the model's picture is shown before anything behind it is clicked.
- **Cookies are refused.** How a cookie notice is answered stands beside the dialog now and not in the instructions alone: 5 of 5 in the trial, 0 of 4 before. A notice that is refused
  only by subscribing still gets a click on "subscribe", which opens the page that asks for a card and pays nothing.
- **Pages have one place for their signals** (`PageSignals`), so that a browser can tell of them itself one day.

## 0.10.0

- **A line goes where it was asked for: at the end of a text, or below one of its lines.** Asked to add a line at the end of a letter, the assistant pressed `End`, which is
  the end of the first line, and wrote in the middle. `type_text` takes `below`: the words of the line the new one goes under, or "the last line". The agent finds
  the place itself, starts the new line, and says where the text stands. Where a window does not say what lines stand in it, as on Linux, only "the last line" works, and
  the line break is the assistant's to type.
- **Nothing is written at a cursor that is out of sight.** Scrolling leaves the cursor where it was, so a line written after scrolling to the end of a long text stood at its
  top. Typing and `Enter` are refused there until the place is said or clicked.

## 0.9.1

- **On Linux, one click on a file or a folder says how it is opened.** The answer said what one click does not do, and after a second click that the folder was "probably open",
  so the assistant took it for empty. Both name `open_item` now.

## 0.9.0

- **A typed text is read back.** The answer says when the field holds something else than was typed, and what; and a text the field holds already from the last action is
  not typed a second time. A password, and a field whose program gives no value, are not doubted.
- **A new folder can be named, and a file renamed.** The box its name is changed in was kept from the assistant, which was told that it "is no field". It is found by the
  file's name and by the title of its column.
- **Where nothing on the screen has a name, as on Linux, a field is typed into once it was clicked.** The refusal asked for a `box_2d` that `type_text` does not take, and the
  assistant went in circles. One click there says that it opens no file and no folder.
- **A key the person holds turns nothing into a shortcut.** While Ctrl, Alt, Shift or the Windows key is held, clicks, keys and typing wait up to two seconds, and then say so.
- A window that is still filling is told by a third of its names being left, or its page being gone, and is given 2.5 seconds: on a busy computer Settings was shown empty.
- `press_keys` knows `Left Arrow`, `Page Down` and `{Enter}`.

## 0.8.0

- **The picture and the names are of the screen as it is after the action.** After a click in Windows' Settings the assistant was shown the page before it, beside the
  names of the page after it: the button lights up at once, and the page comes up to a second later. A click that only lit its button is now waited past, a window that
  suddenly names next to nothing is given time to fill, and a screen that changed while its names were read is taken anew.
- **A page just opened comes with its names.** A browser answers the first question about a page with its own buttons alone, so a window met for the first time is asked twice.
- **A video no longer holds every action up.** What never comes to rest is waited for once, for two seconds, and passed over from then on: an action beside it takes no longer
  than elsewhere, and one that did nothing is said so and not done again. What an action itself set in motion is always shown, and so is a click on the video.
- **A change too small to see is known by its name.** A button that turns 1 into 2 was said to have done nothing, and a second press was refused.
- `desktop-checks moments` writes down when the screen moves after an action and when its names do.

## 0.7.0

- **"Mute" and "Unmute", said aloud.** *Mute* leaves the microphone open for *unmute* alone, and nothing else that is said reaches the assistant. The bubble shows
  it as it shows a click's. A click still closes the microphone, and opens it however it was muted. It needs Harness 19.11 and Front 4.4.

## 0.6.0

- **The program is an app.** Started by a person on Windows, `tks-desktop.exe` starts the model server, the harness, the front and the speech daemon,
  listens, and answers aloud. There is no chat and no other window. Closing it ends everything it started, and so does its being killed; what the agent opened
  for the person stays open. The harness starts the same program as `tks-desktop.exe agent`.
- **The bubble is there all the time**, at the top of the first monitor, in the middle. A click mutes the microphone and unmutes it; a right click, or the icon
  beside the clock, opens a menu with Close. It is faded while nothing is heard: plain while the models load, with the crossed microphone when muted.
- **Talking over the assistant lowers its voice**, as on the sites: the voice is the sites' own session, in an Edge web view nobody sees.
- **A picture of a busy 4K screen reaches the model.** One over 8 MB was shown to it as nothing; it is made smaller until it fits.
- The emergency stop silences the voice too, and the bubble leaves for a moment to say it was heard.
- `TKS_DESKTOP_BUBBLE=off` for an agent whose app shows the bubble. `scripts/bundle.sh` and `scripts/deploy.sh` put the app together and install it.

## 0.5.2

- Built on `TheKrystalShip.Agent.Mcp.Core` 1.6.0, the one Harness 19.8 is released with. What the agent does is the same.

## 0.5.1

- A page that asks about cookies is told no, where it offers that. Where refusing is behind a settings button, the agent is told to
  go there and still accepts: nu.nl, three tries of three.

## 0.5.0

- **On Windows, what is on the screen comes with its picture by name**, as `<on_screen>`: the buttons, items, fields and words the
  program tells Windows' UI Automation of, with their state and what a field holds. A thing is clicked by its name, where it
  stands at that moment; `box_2d` is for what has no name. What is greyed out, hidden or not there is not clicked, and the answer says so.
- **An action says what came of it:** a file that one click only selected, a switch that is on now, text typed where no field is. A
  second click on what the first selected opens it.
- `type_text` takes a `field`, and types over what a field of one line held. A line break the model spells out is typed as one.
- `open_item` and `open_app` open a folder or a document by its whole path, and never what would run. The agent is told where the
  person's Documents folder and desktop are.
- A program that opens behind a notification is brought forward, and a notification is never typed into.
- The taskbar is not taken for a menu of File Explorer, whose picture is its window again and not the whole monitor.

## 0.4.0

- **"The screen did not change" is not said to be a failure:** `press_keys` says that copying and saving often show nothing,
  and `open_app` and `open_address` that nothing is shown yet, to wait, and not to open it again; the same one is not started twice.
- **A program is opened by the name the list of programs writes**, its sort in brackets included: `Mousepad (Text Editor)`.
- `scroll` and `wait` say when they did less than was asked: 20 notches and 15 seconds are the most one call does.

## 0.3.0

- **A click names a box, not a point:** `click`, `open_item` and `right_click` take `box_2d`, `[y1, x1, y2, x2]` from 0 to
  1000 on the newest picture, the form Gemma is trained to answer in, and press its middle. On 88 marked places of real
  4K screenshots a box and a point hit as often; a box that misses, misses by less than half as far.
- **A screenshot is handed over whole:** up to 3840x2160 by default (`TKS_DESKTOP_PICTURE`), so the harness does the only
  scaling, to a size the model is trained on.
- `tools/grounding` measures how well a model points at things on screenshots of a real desktop.

## 0.2.0

- Linux with X11: the agent works an X session as it works Windows, the emergency stop and the bubble included.
- What is off limits is a file, `off-limits.json`: programs, windows and tools, changed without a new build. The settings
  `TKS_DESKTOP_TERMINALS` and `TKS_DESKTOP_CHAT_TITLE` are gone; both are entries of the file.
- An action's effect is told against the picture the model has: a program that was slow to answer is seen with the next action.

## 0.1.0

- The agent: it sees the screen, points, types, switches windows and starts programs, with two presses of Escape as the
  emergency stop and the speaking bubble on the desktop while it works.
