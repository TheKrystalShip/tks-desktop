#!/usr/bin/env bash
# Runs the Windows checks in the test machine (a Windows 10 with a signed-in session and ssh; its folder holds start.sh,
# key and the QEMU monitor), and brings their report and pictures back.
#   run.sh <folder for the results>
# DESKTOP_VM is the machine's folder. Escape is pressed on the machine's own keyboard, as a person presses it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="${1:?a folder for the results}"; vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"
rm -rf "$out"; mkdir -p "$out"
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o BatchMode=yes -o LogLevel=ERROR -o ConnectTimeout=5)
win() { ssh "${opts[@]}" -p 2222 tester@127.0.0.1 "$@" </dev/null; }
monitor() { printf '%s\n' "$@" | docker exec -i win10-desktop-vm socat - unix-connect:/vm/monitor.sock >/dev/null; }

dotnet publish "$here" -c Release -r win-x64 --self-contained -p:PublishAot=false -p:PublishSingleFile=true -o "$out/build" -v q -nologo
win 'schtasks /End /TN checks & taskkill /F /IM windows-checks.exe & rmdir /S /Q C:\checks & mkdir C:\checks' >/dev/null 2>&1 || true
scp -q "${opts[@]}" -P 2222 "$out/build/windows-checks.exe" tester@127.0.0.1:C:/checks/
# A task of the signed-in session, without the administrator's rights a person's programs do not have.
win "schtasks /Create /F /TN checks /SC ONCE /ST 00:00 /IT /RL LIMITED /TR \"C:\\checks\\windows-checks.exe C:\\checks\\out\" && schtasks /Run /TN checks" >/dev/null 2>&1
seen=""
for _ in $(seq 1 "${CHECKS_TRIES:-45}"); do
    files="$(win 'dir /B C:\checks\out' 2>/dev/null || true)"
    if [[ "$files" == *bubble.txt* && "$seen" != *bubble* ]]; then seen+=bubble; "$vm/screen.sh" "$out/bubble.png"; fi
    if [[ "$files" == *press.txt* && "$seen" != *press* ]]; then seen+=press; monitor 'sendkey esc 40'; sleep 0.12; monitor 'sendkey esc 40'; fi
    [[ "$files" == *done.txt* ]] && break
    sleep 1
done
scp -q "${opts[@]}" -P 2222 'tester@127.0.0.1:C:/checks/out/*' "$out/" || true
rm -rf "$out/build"
cat "$out/checks.txt"
grep -q "ALL GOOD" "$out/checks.txt"
