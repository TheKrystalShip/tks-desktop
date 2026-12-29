# CLAUDE.md

- **The parts of one bundle come from different states of the code.** `publish-in-vm.sh` builds the app, the harness and the front
  from the last commit of this repository and of `../tks-assistant`. `bundle.sh` builds the voice page and `../tks-voice`
  from their working folders. Commit first, or a change is missing from the program with no word about it, and look
  whether `../tks-voice` holds somebody's unfinished work.
- **GitHub's build takes other states of it.** `.github/workflows/release.yml` builds `../tks-assistant` and `../tks-voice` from the commits in `deploy/windows/parts.env`, which only `release.sh` moves. What works here and fails there, or is missing in a release, is often that.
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
