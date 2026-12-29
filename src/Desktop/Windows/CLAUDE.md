# CLAUDE.md

`dotnet test` only compiles this folder. What it does is tried by `tests/Checks/run.sh windows <new folder>` in the test
machine.

- **Every input carries `Native.Marker` in its `Extra`, and `Keyboard.Send` does not add it.** An unmarked Escape counts as the
  person's and can pull the stop. An unmarked click on the bubble mutes the microphone (`App/BubbleMouse.cs`).
- **What has to come to the front goes through `ToFront`, or calls `MayComeForward` first.** Without that Windows refuses with no error, and the new window
  stays behind.
- **A window is closed by `WM_SYSCOMMAND` and never by `WM_CLOSE`.** With a question open before it a window takes no notice of the first, and the second ends it
  under the question.
- **A window's rectangle has an invisible border, and `WindowInfo.Bounds` is without it.** `Put` adds it back.
- **`RecycleBin` knows Windows' questions by the numbers of their texts in `shell32.dll`.** Add a question by its number and
  never by its words, which change with the language. The plain question is refused unless its text is known to mean the bin.

## `Automation`

- **A property is read only when it is in the list in `Prepare`.** The elements hold what that one question brought and have no
  way back to the program. A property left out of the list reads as unknown on every element, with no error.
- **`Number` and `Percent` answer -1 for unknown,** and each comparison chooses what that means. `!= 0` counts it as yes, so
  a control that does not say is enabled, and a field that does not say is a password. `== 1` counts it as no. Keep the
  safe side when you change one.
- **It answers one question at a time.** A second one asked meanwhile gets an empty list at once, and so does every question
  while a program that hangs still holds the last. Never ask two in parallel.
- **A method is called by its place in the interface,** counted from the first of `IUnknown`, as `UIAutomationClient.h` has them.
  A wrong place calls another method: it ends the process or gives nonsense. Take the place from the header.

## `Media` and `WindowWatch`

- **The places of `Media`'s methods come from `C:\Windows\System32\WinMetadata\Windows.Media.winmd`,** in the order that file has them, from 6 on. No header has them.
- **A program that is asked for something says yes before it has done it.** What it did is read from `Media.Now`.
- **Firefox tells Windows only of what is heard,** so on a computer without a sound card it plays nothing as far as this knows. The test machine has one that plays to nobody.
- **`WindowWatch` does not ask for `EVENT_OBJECT_LOCATIONCHANGE`:** it comes for every move of the pointer. What waits for a window to be moved looks for it.
- **A browser says that a menu of its page opened by the same event as a menu of Windows',** and one that stands in a page all the time says so once, as the page loads. Hence `Operator.OpenMenus`.
