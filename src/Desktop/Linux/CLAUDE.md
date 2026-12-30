# CLAUDE.md

**One file says what a desktop is made of** (`X11/X11Desktop.cs`): which part it has, and from which folder. What is null there the model is not offered.

A desktop with the app too has a second one (`X11/X11App.cs`), and `App` in its line of `LinuxDesktops.cs`.

`dotnet test` runs only the parts of this folder that ask nothing of an X server. The rest is tried by
`tests/Checks/run.sh linux <new folder>` in the test machine.

## `Common`

- **AT-SPI is asked over D-Bus itself (`Bus`), many questions at once.** One at a time, a page of a few hundred things takes seconds. A question that fails is answered by `Bus.Or` with a default, so a wrong name of a method or a wrong signature shows as a thing that says nothing.
- **Where a thing stands is counted in one of two ways** (`CountedAsync`): from the desktop, or from the corner of its window (`WindowInfo.Inside`). GTK 4 answers the first with 0, 0 for everything and no error, and under Wayland nobody knows it.
- **A program is found by its process and a window by its title.** A desktop whose `WindowInfo` has no `Process` gets no names.
- **Many programs look once, as they start, whether anybody listens** (`org.a11y.Status`). One that was open before stays silent, Chromium among them.
- **Firefox tells nothing of what is behind a modal dialog of a page,** and gives no place for the page itself: it fills what it stands in.
- **AT-SPI knows no parts that scroll,** so `Scrolling` is empty and the picture says how far a page went.

- **CUPS says what holds up a document only of its printer,** so `CupsJobs` asks both. A document that is over is remembered with how it ended.
- **A drive need not be opened by anybody:** where no program does it, as with a plain i3, it is told without a folder.

- **i3 is spoken to over its socket** (`I3`, <https://i3wm.org/docs/ipc.html>), by the X number of a window. A manager that lays windows out itself is an `ITiles`, and one that lets them be put anywhere an `IArranger`: a desktop has one of the two, and the model gets `move_window` or `arrange_window`. An order i3 refuses comes back with its words.
- **`xdg-open` gives a folder to whatever is registered for it,** which on some computers is a terminal. `MenuPrograms` opens folders itself.

## `Common/Gtk`, the app's windows

- **WebKit says that it takes the echo out of the microphone, and does not.** `ear.conf` is a program of PipeWire's that does, and `link.js` has the pages open that one. Where it does not run, `link.js` tells them that the echo stays. Believe no other `echoCancellation` here.
- **`link.js` is what makes a page find the app** (`window.chrome.webview`, as Edge's view has it), so the pages in `voice/` know no difference.
- **Nothing thrown may pass into GTK:** a signal's handler goes through `GtkApp.Try`. A handler gets one pointer, which is a `GCHandle` that lives as long as the window.
- **An object of WebKit's that takes something only as it is made** is made with `G.New`, with the exact type of each property.
- **A menu has a loop within the loop** (`GtkApp.Choose`), so the app goes on while it is open, and `Quit` leaves it first.
- **The kernel ends a program when the thread that started it ends** (`Tether`), not when the process does: they are all started on one thread that lasts.

## `X11`

- **The person's mouse is told from the agent's by its device** (`XMouse`). `xdotool` is the agent's to it. To try a press at the bubble, make a mouse of the kernel's (`/dev/uinput`).
- **The app's windows are left out of the agent's pictures by a mark on them** (`XProperties.IsTheAssistants`): `XScreen` puts together what lies below from the windows' own content, which only a compositor keeps. Shadows are the compositor's, and are not in it.
- **Without a compositor nothing is see-through:** the words stand off the screen then, and the bubble is cut to its outline.
- **Nothing is stored on X11's clipboard** (`XClipboard`): the program that copied gives it to each that asks. So what is pasted, and what was the person's before, stands there for as long as the agent runs. A program that asks is known by its connection, and one that keeps a history is not taken for the paste.
- **The outline's windows are marked as the assistant's too,** and stand under the lowest marked window there is, which is the bubble of the app.
- **A bar need not be in the window manager's list,** as in i3: `XProperties.Room` looks at every window for a strut.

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
