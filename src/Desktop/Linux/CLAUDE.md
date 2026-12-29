# CLAUDE.md

**One file says what a desktop is made of** (`X11/X11Desktop.cs`): which part it has, and from which folder. What is null there the model is not offered.

`dotnet test` runs only the parts of this folder that ask nothing of an X server. The rest is tried by
`tests/Checks/run.sh linux <new folder>` in the test machine.

## `Common`

- **AT-SPI is asked over D-Bus itself (`Bus`), many questions at once.** One at a time, a page of a few hundred things takes seconds. A question that fails is answered by `Bus.Or` with a default, so a wrong name of a method or a wrong signature shows as a thing that says nothing.
- **Where a thing stands is counted in one of two ways** (`CountedAsync`): from the desktop, or from the corner of its window (`WindowInfo.Inside`). GTK 4 answers the first with 0, 0 for everything and no error, and under Wayland nobody knows it.
- **A program is found by its process and a window by its title.** A desktop whose `WindowInfo` has no `Process` gets no names.
- **Many programs look once, as they start, whether anybody listens** (`org.a11y.Status`). One that was open before stays silent, Chromium among them.
- **Firefox tells nothing of what is behind a modal dialog of a page,** and gives no place for the page itself: it fills what it stands in.
- **AT-SPI knows no parts that scroll,** so `Scrolling` is empty and the picture says how far a page went.

## `X11`

- **There are two connections, each with a lock:** `XEyes` for reading, and the one in `XHands` for input. An
  input sent over the first waits for a picture being taken, and the emergency stop with it.
- **An error of the X server is ignored,** because a window may close between being listed and being asked about, and Xlib would
  end the program for it. So a wrong call fails with no message. Look at what it returns.
- **Every function of Xlib is declared in `X`.** Its static constructor sets up threads and the error handler before the first
  call. A declaration elsewhere could run before that.
- **The structures in `X` are laid out by hand,** for 64-bit alone and with only the fields that are read. For another field take
  its offset from the X headers. A wrong one reads other bytes with no error.
- **The watch passes over the X server's test keyboard, which is what the agent presses.** `xdotool` presses the same one, so its
  Escape never pulls the stop. The stop is tried on the machine's own keyboard, as `tests/Checks/run.sh` does.
- **The bubble's window is drawn, moved and hidden only through `Cover.Put`.** X has no way to keep a window out of a picture, and
  `Cover` is what keeps the two apart. Drawing past it puts the bubble into the model's pictures.
- **A character the keyboard lacks is lent a spare key, which changes the keyboard map of the whole session.** `Dispose` puts it
  back. A program that is killed does not.
