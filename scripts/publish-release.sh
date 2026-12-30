#!/usr/bin/env bash
# Signs what GitHub built of the version this repository is at, and publishes it: publish-release.sh. release.sh ends with it, and it can be started again by itself.
# The apps take a new version only with this signature, so nobody who has GitHub alone can give them one. The key is on this computer (docs/releasing.md, "The key").
set -euo pipefail
cd "$(dirname "$0")/.."
stop() { echo "$1" >&2; exit 1; }
hub=TheKrystalShip/tks-desktop; key="${TKS_RELEASE_KEY:-$HOME/.config/tks-desktop-release/key.pem}"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Desktop/tks-desktop.csproj)"; tag="v$version"
work="$(mktemp -d)"; trap 'rm -r "$work"' EXIT
public="$(openssl pkey -in "$key" -pubout -outform DER | base64 -w0)"
git show "$tag:src/Desktop/App/Updates.cs" | grep -qF "$public" || stop "This key is not the one the apps of $tag know."

for _ in {1..30}; do
    run="$(gh run list -R "$hub" -w release -b "$tag" -L 1 --json databaseId -q '.[0].databaseId' 2>/dev/null || true)"; [[ -n "$run" ]] && break; sleep 2
done
gh run watch "${run:?GitHub has not started the build}" -R "$hub" --exit-status >/dev/null || stop "It failed: gh run view $run -R $hub --log-failed"
# What GitHub says of the release has to be what the release says of itself.
gh release download "$tag" -R "$hub" -D "$work" -p update.json
read -r says file bytes digest address < <(python3 -I -c 'import json, sys; r = json.load(open(sys.argv[1])); s = r["setup"]; print(r["version"], s["name"], s["bytes"], s["sha256"], s["address"])' "$work/update.json")
[[ "$says" == "$version" && "$address" == "https://github.com/$hub/releases/download/$tag/$file" ]] || stop "It says that it is $says, at $address."
[[ "$(gh release view "$tag" -R "$hub" --json assets -q ".assets[] | select(.name == \"$file\") | \"\(.size) \(.digest)\"")" == "$bytes sha256:$digest" ]] || stop "Its setup program is another one than it says."

openssl dgst -sha256 -sign "$key" -out "$work/update.json.sig" "$work/update.json"
gh release upload "$tag" -R "$hub" --clobber "$work/update.json.sig"
gh release edit "$tag" -R "$hub" --draft=false --latest >/dev/null
echo "$tag is out. The apps see it within the hour."
