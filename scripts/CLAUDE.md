# CLAUDE.md

- **The parts of one bundle come from different states of the code.** `publish-in-vm.sh` builds the app, the harness and the front
  from the last commit of this repository and of `../tks-assistant`. `bundle.sh` builds the voice page, and for Linux
  `../tks-voice`, from their working folders. Commit first, or a change is missing from the program with no word about it, and look
  whether `../tks-voice` holds somebody's unfinished work.
- **GitHub's build takes other states of it.** `.github/workflows/release.yml` builds `../tks-assistant` from the commit in `deploy/windows/parts.env`, which only `release.sh` moves, and `speech.yml` builds `../tks-voice` from the one `release-speech.sh` wrote there. What works here and fails there, or is missing in a release, is often that.
- **What hears and speaks is a release of its own on Windows** (`speech.sh`, `release-speech.sh`), and `Catalog.Speech` names the one the app gets. A change in `../tks-voice` reaches nobody before its daemon has a new version, `release-speech.sh` has published it, and the app has a version that names it. For Linux `bundle.sh` builds it from the working
  folder.
- **To try one that is not published,** put its archive as `speech.zip` into the models' folder, with its size and digest in `Catalog.Speech`: the app unpacks what is there whole and downloads nothing.
- **`bundle.sh` is shared by both.** It runs in Git's bash on Windows as well, so it uses nothing Windows' own bash has not.
- **The program alone is not always enough.** `publish-in-vm.sh <folder> app` and `deploy.sh` leave the harness, the front and the
  voice page on the computer as they were. When the change needs a newer harness, or touches `voice/`, build all three
  parts and run `bundle.sh`.
- **`publish-in-vm.sh` has no access to the organization's package feed.** It takes the packages it lists from this machine's
  cache. A new `TheKrystalShip.*` package of the app, the harness or the front has to be added to that list, and a new
  version restored here once.
- **`previous` on the computer holds what the last deploy replaced,** and no more. After two in a row the version that worked is gone.
- **`installer.sh` packs `<folder>/app` as it finds it.** Build all parts anew before it, or the setup program holds an older one.
- **For Linux everything is built here:** `publish.sh <folder>/build`, `bundle.sh <folder> linux`, `deploy-linux.sh <host> <folder>`. `publish.sh` builds from the working folders, and not from the last commit. A program built here needs a C library as new as this machine's.
