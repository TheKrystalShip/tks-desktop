#!/usr/bin/env bash
# Builds the program that hears and speaks, from ../tks-voice as it stands: speech.sh <folder>, or speech.sh <folder> linux
#   For Windows it becomes <folder>/tks-speech-<its version>-win-x64.zip, which release-speech.sh has GitHub publish and the app gets (Catalog.Speech).
#   For Linux it lands in <folder>/voice, within the app, with whisper's library for a card.
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"; voice="${VOICE_REPO:-$repo/../tks-voice}"; project="$voice/src/Daemon/tks-voice.csproj"
mkdir -p "${1:?a folder}"; at="$(cd "$1" && pwd)"; to="$at/voice"
runtime=win-x64; [[ "${2:-windows}" == linux ]] && runtime=linux-x64
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$project")"
rm -rf "$to"
dotnet publish "$project" -c Release -r "$runtime" --self-contained -o "$to" -nologo -v q -warnaserror \
    "-p:Product=TKS Desktop" "-p:InformationalVersion=$version" -p:IncludeSourceRevisionInInformationalVersion=false
# Kokoro's voices and ONNX Runtime's CUDA half serve Kokoro alone, which the app does not speak with.
rm -rf "$to/voices" "$to"/{,lib}onnxruntime_providers_{cuda,tensorrt}.{dll,so}
find "$to" \( -name '*.pdb' -o -name '*.xml' -o -name '*.lib' \) -delete
[[ "$runtime" == linux-x64 ]] && exit

# Whisper's library for an NVIDIA card is a download of its own (Catalog.SpeechCard).
rm -rf "$to/runtimes/cuda"
python="$(command -v python3 || command -v python)"
dotnet restore "$project" -r "$runtime" -v q -nologo
cp "$repo/LICENSE" "$to/"; "$python" "$repo/scripts/notices.py" "$to/NOTICES.txt" "" "$project"
zip="$at/tks-speech-$version-win-x64.zip"
# The same files make the same archive: in order, and with one time for all.
"$python" - "$to" "$zip" <<'X'
import pathlib, sys, zipfile
folder, zip = map(pathlib.Path, sys.argv[1:])
with zipfile.ZipFile(zip, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as out:
    for file in sorted(f for f in folder.rglob("*") if f.is_file()):
        entry = zipfile.ZipInfo(file.relative_to(folder).as_posix(), (2026, 1, 1, 0, 0, 0))
        entry.compress_type = zipfile.ZIP_DEFLATED
        out.writestr(entry, file.read_bytes(), compresslevel=9)
X
rm -rf "$to"
echo "$(basename "$zip") $(wc -c <"$zip") $(sha256sum "$zip" | cut -d' ' -f1)"
