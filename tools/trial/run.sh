#!/usr/bin/env bash
# The agent in the test machine, worked by a harness and a model of this one: whether the model gets a person's tasks done.
#   run.sh <folder for the results> [task ...]        the tasks are trial.py's
# Needs the test machine running (DESKTOP_VM, its start.sh), a published harness (HARNESS_BIN, a folder holding tks-assistant), and
# a model server at Llm__Endpoint with its key in TKS_SUITE_MODEL_KEY_FILE, as the behaviour suites take it. An evaluation, read by a person.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; repo="$here/../.."; out="${1:?a folder for the results}"; shift
vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"; bin="${HARNESS_BIN:?the folder of a published harness}"
key_file="${TKS_SUITE_MODEL_KEY_FILE:-$HOME/.config/tks-assistant-suite/model-key}"
port=18192; agent_port=7001
mkdir -p "$out"; out="$(cd "$out" && pwd)"; root="$(mktemp -d)"
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o BatchMode=yes -o LogLevel=ERROR -o ConnectTimeout=5 -p 2222)
win() { ssh "${opts[@]}" tester@127.0.0.1 "$@" </dev/null; }
pids=()
finish() {
    for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
    wait 2>/dev/null || true
    win 'schtasks /End /TN serve & taskkill /F /IM windows-checks.exe & taskkill /F /IM tks-desktop.exe' >/dev/null 2>&1 || true
    rm -rf "$root"
}
trap finish EXIT

if [[ -z "${SKIP_BUILD:-}" ]]; then
    win 'schtasks /End /TN serve & taskkill /F /IM windows-checks.exe & taskkill /F /IM tks-desktop.exe & mkdir C:\trial' >/dev/null 2>&1 || true
    self=(-c Release -r win-x64 --self-contained -p:PublishAot=false -p:PublishSingleFile=true -v q -nologo)
    dotnet publish "$repo/tests/Windows.Checks" "${self[@]}" -o "$root/a"
    # DESKTOP_EXE is a published binary to try, scripts/publish-in-vm.sh's; without one it is built here, not natively.
    mkdir -p "$root/b"
    if [[ -n "${DESKTOP_EXE:-}" ]]; then cp "$DESKTOP_EXE" "$root/b/"; else dotnet publish "$repo/src/Desktop" "${self[@]}" -o "$root/b"; fi
    scp -q "${opts[@]/-p/-P}" "$root/a/windows-checks.exe" "$root/b/tks-desktop.exe" tester@127.0.0.1:C:/trial/
fi
win "schtasks /Create /F /TN serve /SC ONCE /ST 00:00 /IT /RL LIMITED /TR \"C:\\trial\\windows-checks.exe serve $agent_port C:\\trial\\tks-desktop.exe\" & schtasks /Run /TN serve" >/dev/null 2>&1

# The harness of this run, with state of its own and nothing of this shell's settings. The agent in the machine finds it at the
# same address, through the tunnel.
ssh "${opts[@]}" -N -R "$port:127.0.0.1:$port" tester@127.0.0.1 </dev/null & pids+=($!)
(
    key="$(<"$key_file")"; path="$PATH"; user="$USER"; endpoint="${Llm__Endpoint:-http://127.0.0.1:8081}"
    for name in $(compgen -e); do unset "$name" 2>/dev/null || true; done
    export PATH="$path" USER="$user" HOME="$root/home"; mkdir -p "$HOME"
    export Harness__Listen="http://127.0.0.1:$port" Llm__Endpoint="$endpoint" Llm__LlamaCpp__ApiKey="$key" Llm__Family=gemma4 Llm__Variant=12b
    export Assistant__Agents__desktop__Name="This computer" Assistant__Agents__desktop__Command=ssh
    i=0; for a in "${opts[@]}" -W "127.0.0.1:$agent_port" tester@127.0.0.1; do export "Assistant__Agents__desktop__Arguments__$i=$a"; i=$((i + 1)); done
    cd "$bin"; exec ./tks-assistant
) >"$out/harness.log" 2>&1 & pids+=($!)
printf -v ssh_line "%q " ssh "${opts[@]}" tester@127.0.0.1
export TRIAL_RESET="$ssh_line 'taskkill /F /IM notepad.exe /IM SystemSettings.exe /IM Calculator.exe /IM cmd.exe' </dev/null; sleep 1"
win 'cd C:\\Users\\tester\\Documents && echo x> budget-2026.txt && echo x> "letter to Ana.txt"' >/dev/null
python3 -Iu "$here/trial.py" "http://127.0.0.1:$port" "$out" "$@"
scp -q "${opts[@]/-p/-P}" tester@127.0.0.1:C:/trial/agent.log "$out/" 2>/dev/null || true
