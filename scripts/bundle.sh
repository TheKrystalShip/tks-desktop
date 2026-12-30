#!/usr/bin/env bash
# Puts the app's folder together, all but what it gets by itself (Catalog.cs): bundle.sh <folder>, or bundle.sh <folder> linux
#   <folder>/build holds what publish-in-vm.sh published (app, harness, front), or publish.sh; <folder>/app is what installer.sh packs and deploy.sh copies.
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"; assistant="${ASSISTANT_REPO:-$repo/../tks-assistant}"; voice="${VOICE_REPO:-$repo/../tks-voice}"
system="${2:-windows}"; runtime=win-x64; exe=.exe; [[ "$system" == linux ]] && { runtime=linux-x64; exe=""; }
at="$(cd "${1:?the folder publish-in-vm.sh published to, as <folder>/build}" && pwd)"; to="$at/app"
for part in app harness front; do [[ -d "$at/build/$part" ]] || { echo "$at/build/$part is missing: publish-in-vm.sh $at/build app harness front" >&2; exit 1; }; done
rm -rf "$to"; mkdir -p "$to"
cp "$at/build/app/tks-desktop$exe" "$at/build/app/off-limits.json" "$repo/LICENSE" "$to/"
[[ "$system" == linux ]] && cp "$at/build/app/ear.conf" "$at/build/app/app.png" "$to/"
cp -r "$at/build/harness" "$at/build/front" "$to/"
(cd "$repo/voice" && npm ci --silent --no-audit --no-fund && npm run -s build >/dev/null); cp -r "$repo/voice/dist" "$to/voice-page"
projects=("$repo/src/Desktop/tks-desktop.csproj" "$assistant/src/Harness/TheKrystalShip.Harness.csproj" "$assistant/src/Front/TheKrystalShip.Assistant.Front.csproj")
# On Windows what hears and speaks is a release of its own, which the app gets (speech.sh).
[[ "$system" == linux ]] && { "$repo/scripts/speech.sh" "$to" linux; projects+=("$voice/src/Daemon/tks-voice.csproj"); }
for project in "${projects[@]}"; do dotnet restore "$project" -r "$runtime" -v q -nologo; done
"$(command -v python3 || command -v python)" "$repo/scripts/notices.py" "$to/NOTICES.txt" "$repo/voice" "${projects[@]}"
find "$to" \( -name '*.pdb' -o -name '*.dbg' -o -name '*.xml' -o -name '*.lib' \) -delete
du -sh "$to"
