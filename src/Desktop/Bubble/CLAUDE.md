# CLAUDE.md

## A change to the bubble

The parity tests compare with files, and the files with the version of `krystal-chat` they name as `reference`. So nothing
fails here when the reference moves, until step 3.

1. Change `../tks-krystal/packages/krystal-chat/src/chat/speakingPresence.js`.
2. Run `node scripts/presence-golden.mjs` in `../tks-pocket`, which writes the expected states from it.
3. Run `scripts/presence-golden.sh`, which copies them to `tests/Desktop.Tests/presence/`. They are never edited by hand.
4. Bring `SpeakingPresence.cs` and `BubbleShape.cs` after it until the parity tests pass.

- **The drawing has no parity test.** `BubblePainter` follows the reference's `drawBubble` (the glow's steps, the rings, the
  order of the layers), and its few tests look at single pixels. After a change to `drawBubble`, compare the two by hand.
- **`shadow.json` is copied and not tested.** The desktop has no header for the bubble's shadow to hang from. The model still
  computes `Depth`, because the reference uses it to say when the bubble is at rest.

- **The avatar is no part of the reference.** It is drawn over the bubble and moves by its own pictures, and `kgsm-docs/decisions/0237-another-companys-agent-wears-its-own-colour-in-the-bubble.md` says what it may. A mark of another company is never committed here: this repository is public.

## What looks wrong and is meant

- **`model.Mute(pose.Faded)` in `BubbleThread` also fades a bubble nobody muted.** The reference has one faded pose, and the app
  uses it while the models load. Only `Pose`'s `mark` draws the crossed microphone.
- **`IBubbleSurface` is used from the bubble's thread alone, `Open` and `Dispose` included.** On Windows a window belongs to
  the thread that made it.
- **A bubble that cannot be shown stops nothing.** `Run` writes one line and ends its thread, and the agent works on.
