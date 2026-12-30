# How a version reaches people

There are two ways, and the first needs neither GitHub nor a setup program.

| For | How | Takes |
|---|---|---|
| **A computer of one's own, to try something** | `scripts/deploy.sh`: updates the app that is installed there, over ssh | seconds, after the build |
| **Everybody** | `scripts/release.sh`: GitHub builds the setup program and publishes it | about a quarter of an hour |

Both change the same installation, so a computer that is updated the first way takes the next setup program as any other does.

## A computer of one's own

The app has to be installed there once, by the setup program of a release or one made here (below). From then on:

```bash
scripts/publish-in-vm.sh <folder> app            # only the program changed (src/)
scripts/deploy.sh <host> <folder>
```

or, when the page, the harness or the front changed as well:

```bash
scripts/publish-in-vm.sh <folder>/build app harness front
scripts/bundle.sh <folder>
scripts/deploy.sh <host> <folder>
```

`<host>` is a name of `~/.ssh/config`, signed in as the person whose app it is. The app has to be closed: the script says so when it is not. It sends only the files that differ, and keeps those it replaced in
`%LOCALAPPDATA%\tks-assistant\previous` until the next time. The models, the settings and the memory are not touched.

A setup program without GitHub is `scripts/installer.sh <folder>` after `bundle.sh`. It is not signed.

## Everybody

1. Raise `<Version>` in `src/Desktop/tks-desktop.csproj`, write the version's entry in `CHANGELOG.md` and commit. The entry is the text of the release.
2. Push the `main` of `../tks-assistant`, when the version needs something new of it. When it needs a new speech program, that one goes first (below).
3. `scripts/release.sh`. It writes that commit into `deploy/windows/parts.env`, tags the version and pushes, waits for GitHub, signs what came of it and publishes. When it is interrupted while it waits, `scripts/publish-release.sh` does the rest.

`.github/workflows/release.yml` does the rest: it runs the tests, builds the programs (`scripts/publish.sh`) and puts them together (`scripts/bundle.sh`), makes the setup program, installs it, has the installed app load its speech models and say that it hears and speaks (`scripts/try-installed.ps1`), removes it, and leaves it with its digest and with `update.json`, which says what the version is and gets by itself, as a draft of the
[releases page](https://github.com/TheKrystalShip/tks-desktop/releases).

**The apps see it within the hour.** They ask for `update.json` of the newest release and hold it against `update.json.sig`. A release that is wrong is followed by a newer one: no app goes back.

**When the workflow or a script of the build has changed, try it before the release:** push `main` and start it by hand, `gh workflow run release -R TheKrystalShip/tks-desktop`. The setup program is then an artifact of the run, `setup`. It uses the commits that stand in `parts.env`.

**A release that failed** has published nothing. When the fault is GitHub's or SignPath's, `gh run rerun <run> --failed` starts it again. When it is in the code, raise the version: a tag that is pushed is not moved.

## The speech program

What hears and speaks, `tks-voice` with all it needs, is most of the app and changes seldom. So it is a release of its own, `speech-v<version of the daemon>`, which is never the newest on the page, and the app gets it on its first start and again when `Catalog.Speech` names another one.

1. In `../tks-voice`: raise the daemon's version, commit, push `main`.
2. `scripts/release-speech.sh`. GitHub builds it (`.github/workflows/speech.yml`), and its size and digest are written into `Catalog.cs`.
3. Try it, and release a version of the app with it.

Whisper's library for an NVIDIA card is Whisper.net's own package on nuget.org. With another version of it in tks-voice, `Catalog.WhisperRelease` and the size and digest below it change as well.

## The key

An update is taken only with a signature by the key in `~/.config/tks-desktop-release/key.pem` (0600), whose public half is `Updates.Key`. It is on one computer, never on GitHub, and never printed. The owner has a copy in their password manager.

- **It is lost and there is no copy:** a new key goes into the next version, and everybody installs that one by hand.
- **Somebody else has it:** a new key goes into the next version, which is signed with the old one.

## What the build stands on

- **The organization's packages** (NuGet and npm) are read with the run's own token. A new one has to let this repository read it, on the package's page under *Manage Actions access*, when the build is told `403`.
- **.NET 10 builds it,** as here. GitHub's machine has newer ones, which leave libraries out of `tks-voice` with a warning alone, so the workflow names the version and a warning ends the build.
- **Inno Setup** is the version in `deploy/windows/tools.env`, held against its digest there and here.
- **`NOTICES.txt`** is written by `scripts/notices.py` out of the packages themselves. A new package that names no licence stops the build: read its licence, and put what it says into the script.
- **Signing** is switched on by the variable `SIGNPATH_ORGANIZATION_ID` of this repository. It is not set: the build is the same without it, nothing is signed, and the release says so.

## Signing, when the project is known well enough

[SignPath Foundation](https://signpath.org) signs open source for free. It wants a project that people know and that is released already, and two-factor sign-in for everybody who has a part in it, and it decides by itself whom it takes.

1. Write the page SignPath's [terms](https://signpath.org/terms) ask for into `docs/code-signing.md`: the heading *Code signing policy*, its sentence on who signs, and who commits, reviews and approves. The README and the text of a release name it too. Then apply at <https://signpath.org/apply>.
2. Install [SignPath's GitHub App](https://github.com/apps/signpath) for `tks-desktop`.
3. In SignPath, the project is `tks-desktop`. It has two artifact configurations, `programs` and `setup`, whose texts are `deploy/windows/signpath/programs.xml` and `setup.xml`, and two signing policies: `test-signing`, for builds started by hand, and
   `release-signing`, for tags, with its approver.
4. Give this repository the organization's id and a token of a SignPath user who may submit to both policies:

   ```bash
   gh variable set SIGNPATH_ORGANIZATION_ID -R TheKrystalShip/tks-desktop
   gh secret set SIGNPATH_API_TOKEN -R TheKrystalShip/tks-desktop
   ```

   The speech program is built apart from it (`speech.yml`) and is not signed by these steps: it needs the same ones there.
5. Start the build by hand and see that `setup` is signed, with the test certificate. Then release a new version. Each release then waits for two approvals in SignPath, for two and a half hours at most: the programs first, then the setup program that holds them.

**A signature is not the end of the warning.** Windows names the publisher from then on, and stops warning once it has seen enough of what that certificate signs.
