# How a version reaches people

There are two ways, and the first needs neither GitHub nor a setup program.

| For | How | Takes |
|---|---|---|
| **A computer of one's own, to try something** | `scripts/deploy.sh`: updates the app that is installed there, over ssh | seconds, after the build |
| **Everybody** | `scripts/release.sh`: GitHub builds the setup program, has it signed and publishes it | about a quarter of an hour, and two approvals |

Both change the same installation, so a computer that is updated the first way takes the next setup program as any other does.

## A computer of one's own

The app has to be installed there once, by the setup program of a release or one made here (below). From then on:

```bash
scripts/publish-in-vm.sh <folder> app            # only the program changed (src/)
scripts/deploy.sh <host> <folder>
```

or, when the page, the speech daemon, the harness or the front changed as well:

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
2. Push the `main` of `../tks-assistant` and `../tks-voice`, when the version needs something new of theirs.
3. `scripts/release.sh`. It writes the commits of those two into `deploy/windows/parts.env`, tags the version and pushes.
4. Approve the two signing requests in [SignPath](https://app.signpath.io) as they come: the programs first, then the setup program that holds them. The build waits for each for two and a half hours. While SignPath is not set up there is nothing to approve, and the release
   says that it is not signed.

`.github/workflows/release.yml` does the rest: it runs the tests, builds the programs (`scripts/publish.sh`) and puts them together (`scripts/bundle.sh`), makes the setup program, installs it, has the installed app load its speech models and say that it hears and speaks (`scripts/try-installed.ps1`), removes it, and publishes it with its digest on the
[releases page](https://github.com/TheKrystalShip/tks-desktop/releases).

**When the workflow or a script of the build has changed, try it before the release:** push `main` and start it by hand, `gh workflow run release -R TheKrystalShip/tks-desktop`. The setup program is then an artifact of the run, `setup`. It uses the commits that stand in `parts.env`.

**A release that failed** has published nothing. When the fault is GitHub's or SignPath's, `gh run rerun <run> --failed` starts it again. When it is in the code, raise the version: a tag that is pushed is not moved.

## What the build stands on

- **The organization's packages** (NuGet and npm) are read with the run's own token. A new one has to let this repository read it, on the package's page under *Manage Actions access*, when the build is told `403`.
- **.NET 10 builds it,** as here. GitHub's machine has newer ones, which leave libraries out of `tks-voice` with a warning alone, so the workflow names the version and a warning ends the build.
- **Inno Setup** is the version in `deploy/windows/tools.env`, held against its digest there and here.
- **`NOTICES.txt`** is written by `scripts/notices.py` out of the packages themselves. A new package that names no licence stops the build: read its licence, and put what it says into the script.
- **Signing** is switched on by the variable `SIGNPATH_ORGANIZATION_ID` of this repository. Without it the build is the same and nothing is signed.

## Setting up the signature, once

[SignPath Foundation](https://signpath.org) signs open source for free. It wants a project that is released already, with two-factor sign-in for everybody who has a part in it, and it decides by itself whom it takes.

1. Apply at <https://signpath.org/apply> with the address of this repository, of its [releases](https://github.com/TheKrystalShip/tks-desktop/releases) and of its [policy](code-signing.md).
2. Install [SignPath's GitHub App](https://github.com/apps/signpath) for `tks-desktop`.
3. In SignPath, the project is `tks-desktop`. It has two artifact configurations, `programs` and `setup`, whose texts are `deploy/windows/signpath/programs.xml` and `setup.xml`, and two signing policies: `test-signing`, for builds started by hand, and
   `release-signing`, for tags, with the approver of the policy.
4. Give this repository the organization's id and a token of a SignPath user who may submit to both policies:

   ```bash
   gh variable set SIGNPATH_ORGANIZATION_ID -R TheKrystalShip/tks-desktop
   gh secret set SIGNPATH_API_TOKEN -R TheKrystalShip/tks-desktop
   ```

5. Start the build by hand and see that `setup` is signed, with the test certificate. Then release a new version.

**A signature is not the end of the warning.** Windows names the publisher from then on, and stops warning once it has seen enough of what that certificate signs.
