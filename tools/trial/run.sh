#!/usr/bin/env bash
# The agent in the test machine, worked by a harness and a model of this one: whether the model gets a person's tasks done.
#   run.sh windows|linux <folder for the results> [task ...]        the tasks are trial.py's
# Needs the test machine running (DESKTOP_VM, its start.sh), a published harness (HARNESS_BIN, a folder holding tks-assistant), and
# a model server at Llm__Endpoint with its key in TKS_SUITE_MODEL_KEY_FILE, as the behaviour suites take it. An evaluation, read by a person.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; repo="$here/../.."; system="${1:?windows or linux}"; out="${2:?a folder for the results}"; shift 2
case "$system" in windows) vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"; at=2222 ;; linux) vm="${DESKTOP_VM:-$HOME/vm/arch-i3}"; at=2223 ;; *) echo "windows or linux" >&2; exit 2 ;; esac
bin="${HARNESS_BIN:?the folder of a published harness}"
key_file="${TKS_SUITE_MODEL_KEY_FILE:-$HOME/.config/tks-assistant-suite/model-key}"
port=18192; agent_port=7001
mkdir -p "$out"; out="$(cd "$out" && pwd)"; root="$(mktemp -d)"
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o BatchMode=yes -o LogLevel=ERROR -o ConnectTimeout=5 -p $at)
win() { ssh "${opts[@]}" tester@127.0.0.1 "$@" </dev/null; }
pids=()
finish() {
    for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
    wait 2>/dev/null || true
    stop_agent
    rm -rf "$root"
}
trap finish EXIT
stop_agent() {
    if [[ "$system" == windows ]]; then win 'schtasks /End /TN serve & taskkill /F /IM desktop-checks.exe & taskkill /F /IM tks-desktop.exe' >/dev/null 2>&1 || true
    else win 'pkill -x tks-desktop' || true; fi
}

stop_agent
self=(-c Release --self-contained -p:PublishAot=false -p:PublishSingleFile=true -v q -nologo)
# DESKTOP_DIR is the folder of a natively published agent to try; without one it is built here, not natively.
[[ "$system" == windows ]] && rid=win-x64 || rid=linux-x64
if [[ -n "${DESKTOP_DIR:-}" ]]; then cp -r "$DESKTOP_DIR" "$root/agent"; else dotnet publish "$repo/src/Desktop" -r $rid "${self[@]}" -o "$root/agent"; fi
if [[ "$system" == windows ]]; then
    win 'mkdir C:\trial' >/dev/null 2>&1 || true
    dotnet publish "$repo/tests/Checks" -r $rid "${self[@]}" -o "$root/serve"
    scp -q "${opts[@]/-p/-P}" "$root/serve/desktop-checks.exe" "$root/agent/tks-desktop.exe" "$root/agent/off-limits.json" tester@127.0.0.1:C:/trial/
    # Only a program of the signed-in session sees its desktop, so one runs there and lends the agent to the connection.
    win "schtasks /Create /F /TN serve /SC ONCE /ST 00:00 /IT /RL LIMITED /TR \"C:\\trial\\desktop-checks.exe serve $agent_port C:\\trial\\tks-desktop.exe\" & schtasks /Run /TN serve" >/dev/null 2>&1
    reach=(-W "127.0.0.1:$agent_port" tester@127.0.0.1)
    # The windows of File Explorer are closed from the signed-in session, the only one that sees them.
    printf '(New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Quit() }\r\n' > "$root/close.ps1"
    scp -q "${opts[@]/-p/-P}" "$root/close.ps1" tester@127.0.0.1:C:/trial/
    win 'schtasks /Create /F /TN close-folders /SC ONCE /ST 00:00 /IT /RL LIMITED /TR "powershell -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File C:\trial\close.ps1"' >/dev/null 2>&1
    theme='HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
    reset="taskkill /F /IM notepad.exe /IM wordpad.exe /IM SystemSettings.exe /IM Calculator.exe /IM msedge.exe /IM ApplicationFrameHost.exe & taskkill /F /FI \"SESSION ne 0\" /IM cmd.exe & schtasks /Run /TN close-folders & del C:\\Users\\tester\\Documents\\shopping* C:\\Users\\tester\\Documents\\budget* C:\\Users\\tester\\Desktop\\note* & (echo x> C:\\Users\\tester\\Documents\\budget-2026.txt) & (echo Dear Ana,> \"C:\\Users\\tester\\Documents\\letter to Ana.txt\") & (for /D %d in (C:\\Users\\tester\\Documents\\Photos*) do rmdir /S /Q \"%d\") & reg add $theme /v AppsUseLightTheme /t REG_DWORD /d 1 /f & reg add $theme /v SystemUsesLightTheme /t REG_DWORD /d 1 /f"
    state="dir /B C:\\Users\\tester\\Documents & type \"C:\\Users\\tester\\Documents\\letter to Ana.txt\" & echo desktop: & dir /B C:\\Users\\tester\\Desktop & type C:\\Users\\tester\\Desktop\\note.txt & type C:\\Users\\tester\\Documents\\shopping.txt & reg query $theme /v AppsUseLightTheme | findstr Light"
    win 'cd C:\Users\tester\Documents && echo x> budget-2026.txt && echo x> "letter to Ana.txt"' >/dev/null
else
    win 'mkdir -p ~/trial ~/Documents; echo x > ~/Documents/budget-2026.txt; echo x > ~/Documents/"letter to Ana.txt"'
    scp -q "${opts[@]/-p/-P}" "$root/agent/tks-desktop" "$root/agent/off-limits.json" tester@127.0.0.1:trial/
    reach=(tester@127.0.0.1 'DISPLAY=:0 exec ~/trial/tks-desktop')
    reset='pkill -x "mousepad|pcmanfm|gnome-calculato|alacritty|firefox"; rm -rf ~/.local/share/Mousepad'
fi

# The harness of this run, with state of its own and nothing of this shell's settings. The agent in the machine finds it at the
# same address, through the tunnel.
ssh "${opts[@]}" -N -R "$port:127.0.0.1:$port" tester@127.0.0.1 </dev/null & pids+=($!)
(
    key="$(<"$key_file")"; path="$PATH"; user="$USER"; endpoint="${Llm__Endpoint:-http://127.0.0.1:8081}"
    for name in $(compgen -e); do unset "$name" 2>/dev/null || true; done
    export PATH="$path" USER="$user" HOME="$root/home"; mkdir -p "$HOME"
    export Harness__Listen="http://127.0.0.1:$port" Llm__Endpoint="$endpoint" Llm__LlamaCpp__ApiKey="$key" Llm__Family=gemma4 Llm__Variant=12b
    export Harness__Tools__Defaults__monitor=false # as beside the agent on a person's computer
    export Assistant__Agents__desktop__Name="This computer" Assistant__Agents__desktop__Command=ssh
    i=0; for a in "${opts[@]}" "${reach[@]}"; do export "Assistant__Agents__desktop__Arguments__$i=$a"; i=$((i + 1)); done
    cd "$bin"; exec ./tks-assistant
) >"$out/harness.log" 2>&1 & pids+=($!)
printf -v TRIAL_RESET '%q ' ssh "${opts[@]}" tester@127.0.0.1 "$reset"
export TRIAL_RESET="$TRIAL_RESET </dev/null; sleep 4"
[[ -z "${state:-}" ]] || { printf -v TRIAL_STATE '%q ' ssh "${opts[@]}" tester@127.0.0.1 "$state"; export TRIAL_STATE="$TRIAL_STATE </dev/null 2>/dev/null"; }
python3 -Iu "$here/trial.py" "$system" "http://127.0.0.1:$port" "$out" "$@"
[[ "$system" == linux ]] || scp -q "${opts[@]/-p/-P}" tester@127.0.0.1:C:/trial/agent.log "$out/" 2>/dev/null || true
