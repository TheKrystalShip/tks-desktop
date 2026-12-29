# CLAUDE.md

No test and no check runs this folder. `tests/Desktop.Tests/AppTests.cs` covers `src/Desktop/App`, and `tools/voice-check` the page.
A change here is tried by starting the app on Windows.

- **It runs only as the native publish** (`scripts/publish-in-vm.sh`). The loader of the web view is linked in there, and no
  other build has it: the web view then fails to open.
- **The app writes nothing into its own folder,** which every update replaces. What it keeps is in `Kept`.
- **Until everything is there only the front runs** (`_first`): the settings window is then the first start, and closing it closes the app.
- **Everything the app starts ends with it.** A program it runs is in `Stack`'s job; nothing is left to a scheduled task or a
  service.
- **The taskbar button is what makes Task Manager show one app.** Without it, or with it taken away by `ITaskbarList`, every program stands alone
  among the background processes. Only what the app starts itself is grouped, and the agent, which the harness starts, because it is the same program.
- **What a program of the job starts is outside the job,** so that what the agent opened for the person stays open. A program in
  `StackPlan` that starts helpers of its own has to end them itself, or they outlive an app that is killed.
- **`Change` keeps the model server running until another company's agent has answered for itself,** and starts it before that one is given up. What did not come up is taken back without loading a model again. `Stack.Stop` is what ends a program for good; one that is only killed is
  started again.
- **What a maker's installer changed is not in this process:** its search path is the one from its start. `PersonChoices.SearchPath` reads it anew.
- **A sign-in is the vendor's own program with the person's browser** (`SignIn`). The app reads its exit code and nothing it writes, which holds the address with the code in it. One that leaves the browser to the app (`SignInPage`) has that address opened, and it goes into no log.
- **The bubble's colour is set by `Look` alone.** The palette's comes from the page at any time, and must not win while an agent answers.
- **The mouse hook does nothing slow:** Windows waits for it at every move of the mouse. `BubbleMouse` hands a press to
  `AppWindow.Do` and returns.
- **The words and the bubble are two windows, one over the other, that agree on one place:** `PageWindow` stands at the top of the work area in the middle, as `BubbleThread` does, and `voice/src/sides.css` leaves room for a bubble of 109.33 px. Move one
  and the others have to follow.
- **A window that is see-through needs a black brush.** With the white one of `STATIC` the whole window shows as a pale sheet, though every check of the page is right.
- **The page's window stands over the bubble's,** for the two buttons at its foot: `BubbleWindow.Under` keeps the bubble right below it, and raises it now and then as the bubble raised itself.
- **The stop is pulled in two programs:** the app silences the voice, and the agent cuts its hands and has the harness stop. Each hears the keys by itself, and for the button the app gives `StopSignal`.
- **No click reaches the page.** Its window lets the mouse through, so `BubbleMouse` tells the page what the person's mouse is on and takes a press on the card, which the page then does itself. The page says where its words
  stand (`shown`). The agent's own moves carry `Native.Marker` and are nobody pointing.
- **The web view, the menu and `Mute` belong to the app's own thread.** From any other thread go through `AppWindow.Do`. An
  exception there is only written to `app.log`, and the app goes on.
- **A web view is not disposed from within its own call.** `OpenVoice` waits and posts the reopening for that reason.
  Closing the settings is posted too.
- **Both web views share one profile folder,** and so the storage by which the two pages tell each other their choices
  (`voice/src/choices.js`).
- **The settings are a page of the front's,** so the menu offers them only once everything is up, or on the first start.
- **`WebView` calls WebView2 by a method's place in its table, and names each handler by its GUID,** both from `WebView2.h`. A
  wrong place calls another method. A handler goes through `Called.By`, as nothing thrown may pass into WebView2.
- **`Mute` can come from both sides.** The page mutes itself when the person says so, and it is the one that knows. Only for the
  first state of a page just opened does the app's own `_muted` win.
