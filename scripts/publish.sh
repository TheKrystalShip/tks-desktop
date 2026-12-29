#!/usr/bin/env bash
# Publishes the app's Native AOT programs for the system this runs on: publish.sh <folder>. For Windows GitHub's build uses it, and on this machine publish-in-vm.sh does it.
# All of them carry one product name and version, which the signature asks for. Each keeps its own file version.
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"; assistant="${ASSISTANT_REPO:-$repo/../tks-assistant}"; out="${1:?a folder for the programs}"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/src/Desktop/tks-desktop.csproj")"
runtime=win-x64; [[ "$(uname)" == Linux ]] && runtime=linux-x64
product=("-p:Product=TKS Assistant" "-p:InformationalVersion=$version" -p:IncludeSourceRevisionInInformationalVersion=false)
publish() { dotnet publish "$2" -c Release -r "$runtime" -o "$out/$1" -nologo -warnaserror "${product[@]}"; }
publish app "$repo/src/Desktop/tks-desktop.csproj"
publish harness "$assistant/src/Harness/TheKrystalShip.Harness.csproj"
publish front "$assistant/src/Front/TheKrystalShip.Assistant.Front.csproj"
