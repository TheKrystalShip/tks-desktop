#!/usr/bin/env bash
# Puts the app's folder together, all but the models and llama.cpp, which are downloads: bundle.sh <folder>
#   <folder>/build holds what publish-in-vm.sh published (app, harness, front); <folder>/app is what installer.sh packs and deploy.sh copies.
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"; voice="${VOICE_REPO:-$repo/../tks-voice}"
at="$(cd "${1:?the folder publish-in-vm.sh published to, as <folder>/build}" && pwd)"; to="$at/app"
for part in app harness front; do [[ -d "$at/build/$part" ]] || { echo "$at/build/$part is missing: publish-in-vm.sh $at/build app harness front" >&2; exit 1; }; done
rm -rf "$to"; mkdir -p "$to"
cp "$at/build/app/tks-desktop.exe" "$at/build/app/off-limits.json" "$repo/LICENSE" "$to/"
cp -r "$at/build/harness" "$at/build/front" "$to/"
(cd "$repo/voice" && npm ci --silent --no-audit --no-fund && npm run -s build >/dev/null); cp -r "$repo/voice/dist" "$to/voice-page"
dotnet publish "$voice/src/Daemon/tks-voice.csproj" -c Release -r win-x64 --self-contained -o "$to/voice" -nologo -v q
# Kokoro's voices and ONNX Runtime's CUDA half serve Kokoro alone, which the app does not speak with.
rm -rf "$to/voice/voices" "$to"/voice/onnxruntime_providers_{cuda,tensorrt}.dll
find "$to" \( -name '*.pdb' -o -name '*.xml' -o -name '*.lib' \) -delete
du -sh "$to"
