#!/usr/bin/env bash
# Releases the version this repository is at: release.sh. GitHub builds it, and publish-release.sh signs it and puts it on the releases page (docs/releasing.md).
# It pins the last commit of ../tks-assistant, which has to be on GitHub already, tags the version and pushes.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ -r "${TKS_RELEASE_KEY:-$HOME/.config/tks-desktop-release/key.pem}" ]] || { echo "The key that signs a release is not on this computer." >&2; exit 1; }
stop() { echo "$1" >&2; exit 1; }
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Desktop/tks-desktop.csproj)"; tag="v$version"
[[ "$(git branch --show-current)" == main ]] || stop "A release is made from main."
[[ -z "$(git status --porcelain)" ]] || stop "There are changes that are not committed."
grep -qx "## $version" CHANGELOG.md || stop "CHANGELOG.md has no entry for $version: it is the text of the release."
git fetch -q origin --tags
[[ -z "$(git ls-remote --tags origin "refs/tags/$tag")" ]] || stop "$tag is on GitHub already: raise <Version> in src/Desktop/tks-desktop.csproj."

commit() {
    local repo="../$1" head; head="$(git -C "$repo" rev-parse HEAD)"
    git -C "$repo" fetch -q origin
    git -C "$repo" merge-base --is-ancestor "$head" origin/main || stop "$1's last commit is not on GitHub: push its main first."
    echo "$head"
}
assistant="$(commit tks-assistant)"
sed -i "s/^ASSISTANT=.*/ASSISTANT=$assistant/" deploy/windows/parts.env
if [[ -n "$(git status --porcelain)" ]]; then
    git tag -d "$tag" >/dev/null 2>&1 || true
    git commit -qm "Release $version: the parts it is built from" -- deploy/windows/parts.env
fi
[[ "$(git rev-parse -q --verify "$tag^{commit}" || true)" == "$(git rev-parse HEAD)" ]] || { git tag -d "$tag" >/dev/null 2>&1 || true; git tag -a "$tag" -m "tks-desktop $tag"; }
git push -q origin main "$tag"
echo "$tag is pushed. GitHub builds it, which takes about a quarter of an hour."
exec scripts/publish-release.sh
