# CLAUDE.md

The page is the app's voice and draws nothing: `Voice` returns `null`. What the person sees of it is the bubble, by what the
page tells the app.

- **The messages between page and app are written in four places:** the comment of `src/appLink.js`, `src/Voice.jsx`, the
  records of `../src/Desktop/App/VoiceMessages.cs`, and `Heard` in `../src/Desktop/Windows/App/DesktopApp.cs`. A kind or a field
  one side does not know is passed over with no error.
- **The microphone's states are `useHandsFree`'s in `krystal-chat`.** `VoiceStanding.Of` in `../src/Desktop/App` lists those in which
  the person is heard. When one of those is renamed there, or another is added, the bubble stays faded while the assistant listens.
- **There are two ways of being muted.** A press, or "stop listening", closes the microphone (`voice.muted === "press"`). "Mute" said
  aloud leaves it open for "unmute" alone. The bubble shows both the same. What depends on the microphone asks for
  `closed` and not for `muted`, or "unmute" is never heard.
- **`@thekrystalship/krystal` and `krystal-chat` are pinned to one exact version, together.**
- **The page and the front speak one protocol.** When a new version of `krystal-chat` needs a newer front, the program alone is not
  enough on the person's computer: build and copy the whole app (`../scripts/CLAUDE.md`).
- **The tests replace `useHandsFree`,** so no microphone, echo or sound is in them. `tools/voice-check/run.sh` tries those parts,
  short of Windows and a real microphone. It serves `dist/` as it was last built, so run `npm run build` first.
