#!/usr/bin/env bash
# Brings the last commit's app to a person's Windows computer, from the build to the proof that it is there:
#   install.sh <ssh host> <folder there, E:/tks-assistant> [all]
# The program alone is replaced; with all, the harness, the front and the voice too, each from its repository's last commit. The models,
# llama.cpp and settings.env stay. In order: that nothing runs from the folder; a native build in the test machine; that build worked there
# a little; the copy, which keeps what it replaces in previous\; and that the file there is the one that was built.
# A build is kept in ~/.cache/tks-desktop by its sources, so a second try after "something runs" builds nothing.
set -euo pipefail
host="${1:?the ssh host}"; there="${2:?the folder on it}"; what="${3:-app}"; [[ "$what" == app || "$what" == all ]] || { echo "app or all, not $what" >&2; exit 2; }
here="$(cd "$(dirname "$0")" && pwd)"; repo="$here/.."; assistant="${ASSISTANT_REPO:-$repo/../tks-assistant}"; vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/src/Desktop/tks-desktop.csproj")"
[[ -z "$(git -C "$repo" status --porcelain -- src voice deploy)" ]] || { echo "There are changes that are not committed, and the build takes the last commit." >&2; exit 1; }

echo "== $host"
"$here/deploy.sh" "$host" "$there" --look

parts=(app); key="$(git -C "$repo" rev-parse --short HEAD:src)"
if [[ "$what" == all ]]; then parts+=(harness front); key+="-$(git -C "$assistant" rev-parse --short HEAD:src)"; fi
at="$HOME/.cache/tks-desktop/$key"; mkdir -p "$at"

echo "== $version, built and tried in the test machine"
if ! docker ps --format '{{.Names}}' | grep -qx win10-desktop-vm; then
    # Its memory is the game servers', so it goes when this ends.
    (( $(awk '/MemAvailable/ { print int($2 / 1048576) }' /proc/meminfo) >= 8 )) || { echo "The test machine needs 8 GB of free memory." >&2; exit 1; }
    "$vm/start.sh" >/dev/null
    trap '"$vm/w.sh" "shutdown /s /t 0" >/dev/null 2>&1 || true' EXIT
    for _ in $(seq 1 30); do sleep 4; "$vm/w.sh" 'tasklist /FI "IMAGENAME eq explorer.exe"' 2>/dev/null | grep -q Console && break; done
    sleep 10
fi
[[ -e "$at/complete" ]] || { "$here/publish-in-vm.sh" "$at/build" "${parts[@]}"; touch "$at/complete"; }
DESKTOP_DIR="$at/build/app" "$repo/tools/trial/run.sh" windows --try

echo "== installing"
if [[ "$what" == app ]]; then "$here/bundle.sh" "$at" app; else "$here/bundle.sh" "$at"; fi
"$here/deploy.sh" "$host" "$there" "$at"
built="$(sha256sum "$at/app/tks-desktop.exe" | cut -d' ' -f1)"
landed="$(ssh "$host" "(Get-FileHash '$there/tks-desktop.exe').Hash" </dev/null 2>/dev/null | tr -d '\r\n' | tr '[:upper:]' '[:lower:]')"
[[ "$built" == "$landed" ]] || { echo "The program there is not the one that was built: $landed, not $built." >&2; exit 1; }
echo "$host has $version, the file that was built and tried."
