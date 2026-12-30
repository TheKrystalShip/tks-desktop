#!/usr/bin/env bash
# Publishes the program that hears and speaks, from the last commit of ../tks-voice, and has the app get that one from now on: release-speech.sh
# It is for a new version of tks-voice's daemon alone. GitHub builds it (.github/workflows/speech.yml), and its size and digest are written into Catalog.cs, to be committed with the version of the app that uses it.
set -euo pipefail
cd "$(dirname "$0")/.."
stop() { echo "$1" >&2; exit 1; }
hub=TheKrystalShip/tks-desktop; voice=../tks-voice; catalog=src/Desktop/App/Catalog.cs
[[ -z "$(git status --porcelain)" && -z "$(git -C "$voice" status --porcelain -uno)" ]] || stop "There are changes that are not committed."
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$voice/src/Daemon/tks-voice.csproj")"; tag="speech-v$version"; head="$(git -C "$voice" rev-parse HEAD)"
git -C "$voice" fetch -q origin
git -C "$voice" merge-base --is-ancestor "$head" origin/main || stop "tks-voice's last commit is not on GitHub: push its main first."
if ! gh release view "$tag" -R "$hub" >/dev/null 2>&1; then
    # Interrupted while it waited, it goes on from there.
    if [[ -z "$(git ls-remote --tags origin "refs/tags/$tag")" ]]; then
        sed -i "s/^VOICE=.*/VOICE=$head/" deploy/windows/parts.env
        git diff --quiet || git commit -qm "Speech $version: the commit it is built from" -- deploy/windows/parts.env
        git tag -a "$tag" -m "tks-desktop $tag"; git push -q origin "$tag"
    fi
    for _ in {1..30}; do
        run="$(gh run list -R "$hub" -w speech -b "$tag" -L 1 --json databaseId -q '.[0].databaseId' 2>/dev/null || true)"; [[ -n "$run" ]] && break; sleep 2
    done
    gh run watch "${run:?GitHub has not started it}" -R "$hub" --exit-status >/dev/null || stop "It failed: gh run view $run -R $hub --log-failed"
fi
read -r bytes digest < <(gh release view "$tag" -R "$hub" --json assets -q '.assets[] | select(.name | endswith("-win-x64.zip")) | "\(.size) \(.digest | ltrimstr("sha256:"))"')
[[ "$bytes" -gt 0 && "$digest" =~ ^[0-9a-f]{64}$ ]] || stop "GitHub does not say what it holds."
sed -i -E "s/(SpeechRelease = )\"[^\"]*\"/\1\"$version\"/; /new\(\"\", \"speech\.zip\"/s/\.zip\", [0-9_]+, \"[0-9a-f]*\"\)/.zip\", $bytes, \"$digest\")/" "$catalog"
grep -q "$digest" "$catalog" || stop "$catalog does not have the line it is written to."
echo "$catalog names Speech $version: $bytes bytes. Try it, then commit it."
