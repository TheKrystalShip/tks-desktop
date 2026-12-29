#!/usr/bin/env bash
# Puts the app on a computer with Linux over ssh, for the person it signs in as, with no administrator: deploy-linux.sh <host> <folder>
#   <folder>/app is what bundle.sh <folder> linux put together. A new version takes the place of the one there; the one that runs is left alone, and refused.
#   It stands in ~/.local/lib/tks-assistant, in the menu of programs as TKS Assistant, and is started from a terminal with tks-desktop.
set -euo pipefail
host="${1:?a host}"; from="$(cd "${2:?the folder bundle.sh was given}" && pwd)/app"
[[ -x "$from/tks-desktop" && -d "$from/voice-page" && -d "$from/harness" && -d "$from/front" && -d "$from/voice" ]] || { echo "$from is not whole: bundle.sh <folder> linux" >&2; exit 1; }
ssh "$host" 'if pgrep -x tks-desktop >/dev/null; then echo "The app is open there: close it first." >&2; exit 1; fi
for one in webkit2gtk-4.1:libwebkit2gtk-4.1.so.0 pipewire:libpipewire-0.3.so.0; do ldconfig -p | grep -q "${one#*:}" || echo "It needs ${one%%:*}, which is not there." >&2; done
mkdir -p ~/.local/lib/tks-assistant ~/.local/share/applications ~/.local/bin'
# Whisper and speech for a card are large, and nothing without one loads them.
without=(); ssh "$host" 'command -v nvidia-smi >/dev/null' || without=(--exclude voice/runtimes/cuda)
rsync -a --delete "${without[@]}" "$from/" "$host:.local/lib/tks-assistant/"
ssh "$host" 'at="$HOME/.local/lib/tks-assistant"; ln -sfn "$at/tks-desktop" ~/.local/bin/tks-desktop
printf "[Desktop Entry]\nType=Application\nName=TKS Assistant\nComment=The assistant on this computer, by voice\nExec=\"%s\"\nIcon=%s\nTerminal=false\nCategories=Utility;\nStartupWMClass=tks-assistant\n" "$at/tks-desktop" "$at/app.png" > ~/.local/share/applications/tks-assistant.desktop
du -shL "$at" | cut -f1; ls ~/.local/share/applications/tks-assistant.desktop'
