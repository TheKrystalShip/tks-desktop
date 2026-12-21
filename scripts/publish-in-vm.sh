#!/usr/bin/env bash
# Publishes the Native AOT binary in the test machine, which has the .NET SDK and the C++ tools (its build-tools.ps1), from the
# last commit, and brings it back: publish-in-vm.sh <folder>. The organization's packages go along from this machine's cache, so
# the feed's token stays here.
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"; out="${1:?a folder for the binary}"; vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o BatchMode=yes -o LogLevel=ERROR)
stage="$(mktemp -d)"; trap 'rm -rf "$stage"' EXIT
mkdir -p "$out" "$stage/src" "$stage/feed"
git -C "$repo" archive HEAD | tar -x -C "$stage/src"
cp "${NUGET_PACKAGES:-$HOME/.nuget/packages}"/thekrystalship.agent.{mcp.core,contracts}/*/*.nupkg "$stage/feed/"
cat > "$stage/src/nuget.config" <<'X'
<configuration><packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /><add key="local" value="C:\build\feed" /></packageSources></configuration>
X
tar -C "$stage" -czf "$stage/all.tgz" src feed
ssh "${opts[@]}" -p 2222 tester@127.0.0.1 '(if exist C:\build rmdir /S /Q C:\build) & mkdir C:\build' </dev/null
scp -q "${opts[@]}" -P 2222 "$stage/all.tgz" tester@127.0.0.1:C:/build/
ssh "${opts[@]}" -p 2222 tester@127.0.0.1 'cd C:\build && tar -xzf all.tgz && C:\dotnet\dotnet.exe publish src\src\Desktop\tks-desktop.csproj -c Release -r win-x64 -o C:\build\out -nologo' </dev/null | tee "$stage/log" | grep -E "warning|error|->" || true
scp -q "${opts[@]}" -P 2222 tester@127.0.0.1:C:/build/out/tks-desktop.exe tester@127.0.0.1:C:/build/out/off-limits.json "$out/"
if grep -qE "warning|error" "$stage/log"; then exit 1; fi
ls -l "$out/tks-desktop.exe"
