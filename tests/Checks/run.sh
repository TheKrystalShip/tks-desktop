#!/usr/bin/env bash
# Runs the checks in a test machine with a signed-in session and ssh, and brings their report and pictures back.
#   run.sh windows|linux <folder for the results>          CHECKS_ONLY names the checks to run, joined by commas
# DESKTOP_VM is the machine's folder (its key, screen.sh and QEMU monitor). Escape is pressed on the machine's own keyboard, as a
# person presses it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; system="${1:?windows or linux}"; out="${2:?a folder for the results}"
case "$system" in
    windows) vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"; container=win10-desktop-vm; port=2222; rid=win-x64; exe=desktop-checks.exe; there=C:/checks ;;
    linux) vm="${DESKTOP_VM:-$HOME/vm/arch-i3}"; container=arch-i3-vm; port=2223; rid=linux-x64; exe=desktop-checks; there=/home/tester/checks ;;
    *) echo "windows or linux" >&2; exit 2 ;;
esac
rm -rf "$out"; mkdir -p "$out"
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o StrictHostKeyChecking=accept-new -o BatchMode=yes -o LogLevel=ERROR -o ConnectTimeout=5)
on() { ssh "${opts[@]}" -p "$port" tester@127.0.0.1 "$@" </dev/null; }
monitor() { printf '%s\n' "$@" | docker exec -i "$container" socat - unix-connect:/vm/monitor.sock >/dev/null; }

dotnet publish "$here" -c Release -r "$rid" --self-contained -p:PublishAot=false -p:PublishSingleFile=true -o "$out/build" -v q -nologo
if [[ "$system" == windows ]]; then
    on 'schtasks /End /TN checks & taskkill /F /IM desktop-checks.exe & rmdir /S /Q C:\checks & mkdir C:\checks' >/dev/null 2>&1 || true
else
    on 'pkill -x desktop-checks; rm -rf ~/checks; mkdir ~/checks' || true
fi
scp -q "${opts[@]}" -P "$port" "$out/build/$exe" "$out/build/off-limits.json" "tester@127.0.0.1:$there/"
if [[ "$system" == windows ]]; then
    # A task of the signed-in session, without the administrator's rights a person's programs do not have.
    on 'schtasks /Create /F /TN checks /SC ONCE /ST 00:00 /IT /RL LIMITED /TR "C:\checks\desktop-checks.exe C:\checks\out '"${CHECKS_ONLY:-}"'" && schtasks /Run /TN checks' >/dev/null 2>&1
    list='dir /B C:\checks\out'
else
    on "DISPLAY=:0 setsid --fork ~/checks/desktop-checks ~/checks/out ${CHECKS_ONLY:-} </dev/null >~/checks/run.log 2>&1"
    list='ls ~/checks/out'
fi
seen=""
for _ in $(seq 1 "${CHECKS_TRIES:-300}"); do
    files="$(on "$list" 2>/dev/null || true)"
    if [[ "$files" == *bubble.txt* && "$seen" != *bubble* ]]; then seen+=bubble; "$vm/screen.sh" "$out/bubble.png"; fi
    if [[ "$files" == *press.txt* && "$seen" != *press* ]]; then seen+=press; monitor 'sendkey esc 40'; sleep 0.12; monitor 'sendkey esc 40'; fi
    for screen in $(grep -oE 'screen-[a-z]+' <<<"$files" || true); do [[ "$seen" == *"$screen"* ]] || { seen+=" $screen"; "$vm/screen.sh" "$out/$screen.png"; }; done
    # What is done to the machine itself, as a hand does it: a check writes QEMU's own commands, with "sleep" between them.
    for hand in $(grep -oE 'machine-[a-z-]+' <<<"$files" || true); do
        [[ "$seen" == *"$hand."* ]] && continue
        seen+=" $hand."
        orders="$(on "$([[ "$system" == windows ]] && echo "type C:\\checks\\out\\$hand.txt" || echo "cat ~/checks/out/$hand.txt")" | tr -d '\r')"
        (while read -r order; do if [[ "$order" == sleep\ * ]]; then sleep "${order#sleep }"; elif [[ -n "$order" ]]; then monitor "$order"; fi; done <<<"$orders") &
    done
    [[ "$files" == *done.txt* ]] && break
    sleep 1
done
scp -qr "${opts[@]}" -P "$port" "tester@127.0.0.1:$there/out/*" "$out/" || true
rm -rf "$out/build"
cat "$out/checks.txt"
grep -q "ALL GOOD" "$out/checks.txt"
