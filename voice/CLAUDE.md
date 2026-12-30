# CLAUDE.md

There are two pages. `index.html` is the app's voice, and draws the words beside the bubble; the bubble is the app's own window, by
what the page tells the app. `settings.html` is the settings window (`src/settings`).

- **`exchange.js` holds what is shown and every clock,** `Voice.jsx` tells it what happens, and `Sides.jsx` draws it. A new thing to
  show is a field there and not a state of a component.
- **The words while the person speaks are a guess** (`onWords` of `useHandsFree`, `hearing` here): the recogniser ends an unfinished sentence its own way. They are shown and nothing is
  done with them, and a word that two readings in a row have is shown as certain (`sure`); `heard` tells what it came to, also when that is nothing.
- **Why the assistant cannot answer is the app's to say** (`cannot`): a failed request is told to it (`failed`), and it answers in every case, also when the request failed by itself. Without that answer nothing is said at all.
- **Whoever answers is one `Provider`** (`src/settings/Answers.jsx`), this computer too, and `Entry` knows no other difference between them. A new agent needs nothing here. What one reports is a row by what it is: a choice, a switch or a measure.
- **`waits.js` makes a row of what is waited for,** for the card below the bubble and for the settings alike. The harness tells how each stands (`monitors.updated`); the page asks the app only whether the person is there (`over`, answered with `away`).
- **It thinks while it neither does nor writes anything** (`does` in `exchange.js`), whether or not who answers tells the thoughts: some keep them to themselves. A turn's thoughts come as one text without a break between two steps, so
  `exchange.js` cuts it where a thought began. Their design is sheet 69 of the canvas, in `Thoughts.jsx`.
- **The window is 600 pixels high and what does not fit is cut off without an error.** Of the rows of what is waited for as many are drawn as fit (`most` in `Sides.jsx`); whatever else grows has a height of its own. No wheel reaches the page: a long text moves with buttons.
- **What is shown is only what is known.** There is no bar without the assistant's own list, no window without one that the step names, and no
  sentence without its words, which come with the sound (`onSentence`).
- **The page's own pixels are what it is laid out in,** with the bubble's box over its middle: `sides.css`. It is drawn in the tokens of the palette
  alone, on no background.

- **The messages between page and app are written in four places:** the comment of `src/appLink.js`, `src/Voice.jsx`, the
  records of `../src/Desktop/App/VoiceMessages.cs`, and `Heard` in `../src/Desktop/Windows/App/DesktopApp.cs`. A kind or a field
  one side does not know is passed over with no error.
- **The microphone's states are `useHandsFree`'s in `krystal-chat`.** `VoiceStanding.Of` in `../src/Desktop/App` lists those in which
  the person is heard. When one of those is renamed there, or another is added, the bubble stays faded while the assistant listens.
- **A choice stands where it is used.** What the pages use themselves (microphone, speaker, words) is in `src/choices.js`, and the
  palette in Krystal's `themeStore`: both are kept in the browser's storage, by which the other page hears of a change. What the app or
  the agent uses is asked of the app, which answers each time with all that holds (`src/settings/appSettings.js`,
  `../src/Desktop/App/SettingsMessages.cs`). The settings page shows that answer and never what was pressed.
- **There are two ways of being muted.** A press, or "stop listening", closes the microphone (`voice.muted === "press"`). "Mute" said
  aloud leaves it open for "unmute" alone. The bubble shows both the same. What depends on the microphone asks for
  `closed` and not for `muted`, or "unmute" is never heard.
- **`@thekrystalship/krystal` and `krystal-chat` are pinned to one exact version, together.**
- **The page and the front speak one protocol.** When a new version of `krystal-chat` needs a newer front, the program alone is not
  enough on the person's computer: build and copy the whole app (`../scripts/CLAUDE.md`).
- **The tests replace `useHandsFree`,** so no microphone, echo or sound is in them. `tools/voice-check/run.sh` tries those parts,
  short of Windows and a real microphone. It serves `dist/` as it was last built, so run `npm run build` first.
