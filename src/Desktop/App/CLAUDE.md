# CLAUDE.md

These are the app's parts that can be tested on any system. What runs them is in `src/Desktop/Windows/App`.

## Settings

- **A setting that is a path within the app's folder is named in `SettingsFile.Paths`.** One that is not is handed on as it is
  written, and each program then looks for it from its own folder, where `Stack` starts it.
- **What `StackPlan.For` sets wins over `settings.env`,** without a word. It is for what joins the programs together. What a
  person may choose belongs in `deploy/windows/settings.env.example`.
- **The ports are not all settings.** `DesktopApp` waits for the model server at 8081 and `StackPlan.Front` is 8083, both
  written out. With another `LLAMA_ARG_PORT` in `settings.env` the assistant starts and the app closes it after some
  minutes, saying that it has not come up.

## The programs it starts

- **`ModelFlags` is a copy** of the flags in `../tks-assistant/deploy/model-server/tks-model-server.service`, where each is
  explained. Change them together.
- **The model server gets one model by `LLAMA_ARG_MODEL`, and not a file of presets as on a server.** With presets it is a router
  that starts each model as a process of its own, and those would be outside the job that ends everything with the app
  (`src/Desktop/Windows/App/CLAUDE.md`).
- **A new program** is added to `StackPlan.For`, to what `DesktopApp.OpenWhenReadyAsync` waits for, to `scripts/bundle.sh` (and
  `scripts/publish-in-vm.sh` when it is built there) and to the table in `README.md`. `Stack` does not start at all while
  one of its files is missing.

`VoiceMessages.cs` and `VoiceStanding.cs` are one half of an agreement with the voice page: `voice/CLAUDE.md`.
