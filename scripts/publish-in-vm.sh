#!/usr/bin/env bash
# Publishes the app's Native AOT programs in the test machine, which has the .NET SDK and the C++ tools (its build-tools.ps1), each from
# its repository's last commit, and brings them back.
#   publish-in-vm.sh <folder> [app] [harness] [front]      app alone when nothing is named; each lands in <folder>/<name>
# The organization's packages go along from this machine's cache, so the feed's token stays here.
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"; assistant="${ASSISTANT_REPO:-$repo/../tks-assistant}"; vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"
out="${1:?a folder for the programs}"; shift; [[ $# -gt 0 ]] || set -- app
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o BatchMode=yes -o LogLevel=ERROR)
on() { ssh "${opts[@]}" -p 2222 tester@127.0.0.1 "$@" </dev/null; }
packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
stage="$(mktemp -d)"; trap 'rm -rf "$stage"' EXIT
mkdir -p "$out" "$stage/feed" "$stage/app" "$stage/assistant"; out="$(cd "$out" && pwd)"

cp "$packages"/thekrystalship.{agent.mcp.core,agent.contracts,auth.sessions,embedding,embedding.contracts,embedding.llamacpp,gpu.client,notifications,vision,voice,webpush}/*/*.nupkg "$stage/feed/"
git -C "$repo" archive HEAD | tar -x -C "$stage/app"
git -C "$assistant" archive HEAD src | tar -x -C "$stage/assistant"
for tree in app assistant; do cat > "$stage/$tree/nuget.config" <<'X'
<configuration><packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /><add key="local" value="C:\build\feed" /></packageSources></configuration>
X
done
tar -C "$stage" -czf "$stage/all.tgz" app assistant feed
on '(if exist C:\build rmdir /S /Q C:\build) & mkdir C:\build'
scp -q "${opts[@]}" -P 2222 "$stage/all.tgz" tester@127.0.0.1:C:/build/
on 'cd C:\build && tar -xzf all.tgz'

for part in "$@"; do
    case "$part" in
        app) project='app\src\Desktop\tks-desktop.csproj' ;;
        harness) project='assistant\src\Harness\TheKrystalShip.Harness.csproj' ;;
        front) project='assistant\src\Front\TheKrystalShip.Assistant.Front.csproj' ;;
        *) echo "app, harness or front, not $part" >&2; exit 2 ;;
    esac
    on "cd C:\\build && C:\\dotnet\\dotnet.exe publish $project -c Release -r win-x64 -o C:\\build\\out\\$part -nologo" | tee "$stage/log" | grep -E "warning|error|->" || true
    if grep -qE "warning|error" "$stage/log"; then exit 1; fi
    on "del C:\\build\\out\\$part\\*.pdb C:\\build\\out\\$part\\*.xml" >/dev/null 2>&1 || true
    rm -rf "${out:?}/$part"
    scp -qr "${opts[@]}" -P 2222 "tester@127.0.0.1:C:/build/out/$part" "$out/"
    # Compilers left waiting for the next build hold memory it needs.
    on 'taskkill /F /IM dotnet.exe & taskkill /F /IM VBCSCompiler.exe' >/dev/null 2>&1 || true
done
ls -l "$out"/*/*.exe
