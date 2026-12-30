# CLAUDE.md

- **`setup.iss` is tried by running it** in the Windows test machine: a first installation, a second one over it while the app is open, and the removal with and without the models.
- **`Id` never changes.** It is how a newer setup program finds the installation, and with another one the computer has the app twice.
- **The app's folder is replaced.** Nothing the app or a person writes may stand in it: `src/Desktop/Windows/App/CLAUDE.md`.
- **A folder that is new in the bundle** goes into `[InstallDelete]` as well, or files of an older version stay among its own.
- **The app starts it by itself** for an update, with `/SILENT` and `/STARTAPP=1`: it closes the app, and starts it again in the end. A question it asks then is answered by nobody.
- **`installed` in the app's folder is the last thing it writes.** An app without it takes itself for cut off, and starts the setup of an update that waits, again and again if it were never written.
- **The names it shares with the code:** the file `installed` (`Updates.Whole`), the argument `startapp` (`WindowsApp.Install`), the mutex and the entry of `Run` (`TKS Assistant`, which `setup.iss` calls `Kept`), the window's class (`AppWindow.Kind`), the argument `remove-models` (`StackPlan.RemoveRole`), and the folders in `%LOCALAPPDATA%` and `%APPDATA%`. When one
  is changed on one side alone, the setup no longer closes the app, or leaves something behind, and says nothing.
- **`signpath/` is a copy** of what stands in SignPath, which reads its own. Change both together: a program that is added to the workflow's `The programs to sign` and not there makes the request fail.
