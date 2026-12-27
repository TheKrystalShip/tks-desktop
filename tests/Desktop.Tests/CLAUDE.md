# CLAUDE.md

- **`JumpingClock` never waits: it jumps to whatever is waited for.** A time limit made with it, such as
  `new CancellationTokenSource(limit, clock)`, therefore moves the clock by the whole limit and runs out at once. A test of
  such a limit uses `FakeTimeProvider`, the clock of `WorkTests`.
- **Do not measure time on `Bench.Clock` after `Stop.Pull()`.** `Work` then tells the harness in the background, with limits on
  the same clock, which move it at any moment.
- **Call `bench.Reads()` between two calls of one turn.** Without it they count as one step of the model, which has not read the
  picture in between, and a box in the second is refused.
- **A call that points comes after `bench.LookedAsync()`.** Before the first look of a turn every click is refused.
- **`FakeDesktop.HasKey` knows a short list of keys.** A key that is missing there is answered with "There is no key", which looks
  like a fault of `Operator`.
- **`presence/` is generated:** `src/Desktop/Bubble/CLAUDE.md`.
- `Windows/` and most of `Linux/` are only compiled here. What they do is for `tests/Checks`.
