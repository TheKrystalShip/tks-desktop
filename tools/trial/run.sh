#!/usr/bin/env bash
# The agent in the test machine, worked by a harness and a model of this one: whether the model gets a person's tasks done.
#   TRIED="what this run is to tell" run.sh windows|linux <folder for the results> [--repeat 3] [task ...]      every task three times, and the table of what came of them
#   run.sh windows|linux --prove [task ...]                                    whether the tasks' checks can be believed; asks no model
# README.md says what a task is and what a run leaves. Both need the test machine running (DESKTOP_VM, its start.sh). A run also needs a
# published harness (HARNESS_BIN, a folder holding tks-assistant), and a model server at Llm__Endpoint with its key in
# TKS_SUITE_MODEL_KEY_FILE, as the behaviour suites take it.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; repo="$here/../.."; assistant="${ASSISTANT_REPO:-$repo/../tks-assistant}"; system="${1:?windows or linux}"; shift
case "$system" in
    windows) vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"; at=2222; rid=win-x64; port=18192 ;;
    linux) vm="${DESKTOP_VM:-$HOME/vm/arch-i3}"; at=2223; rid=linux-x64; port=18194 ;;
    *) echo "windows or linux" >&2; exit 2 ;;
esac
prove=""; [[ "${1:-}" == --prove ]] && prove=yes
root="$(mktemp -d)"
if [[ -n "$prove" ]]; then out="$root"; else out="${1:?a folder for the results}"; shift; bin="${HARNESS_BIN:?the folder of a published harness}"
    tried="${TRIED:?what this run is to tell, in a sentence: it stands in RESULTS.md, where to look first whether the numbers are there already}"
    if [[ -n "${DESKTOP_DIR:-}" ]]; then version="${DESKTOP_VERSION:?the version of the agent in DESKTOP_DIR}"
    else
        version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/src/Desktop/tks-desktop.csproj") ($(git -C "$repo" rev-parse --short HEAD)$([[ -z "$(git -C "$repo" status --porcelain src)" ]] || echo " and changes"))"
    fi
fi
[[ -n "$prove" || ! -e "$out/results.json" ]] || { echo "$out holds a run already." >&2; exit 2; }
mkdir -p "$out"; out="$(cd "$out" && pwd)"
key_file="${TKS_SUITE_MODEL_KEY_FILE:-$HOME/.config/tks-assistant-suite/model-key}"
# port is the harness's here, and the one after it the web site's.
agent_port=7001
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o BatchMode=yes -o LogLevel=ERROR -o ConnectTimeout=5 -p "$at")
# shellcheck disable=SC2029 # expanded here on purpose
there() { ssh "${opts[@]}" tester@127.0.0.1 "$@" </dev/null; }
pids=()
finish() {
    for pid in "${pids[@]}"; do kill "$pid" 2>/dev/null || true; done
    wait 2>/dev/null || true
    stop_agent
    rm -rf "$root"
}
trap finish EXIT
stop_agent() {
    if [[ "$system" == windows ]]; then there 'schtasks /End /TN serve & taskkill /F /IM desktop-checks.exe & taskkill /F /IM tks-desktop.exe' >/dev/null 2>&1 || true
    else there 'pkill -x tks-desktop' || true; fi
}

# ---- the machine ----------------------------------------------------------------------------
stop_agent
self=(-c Release -r "$rid" --self-contained -p:PublishAot=false -p:PublishSingleFile=true -v q -nologo)
files=()
if [[ -z "$prove" ]]; then
    # DESKTOP_DIR is the folder of a natively published agent to try; without one it is built here, not natively.
    if [[ -n "${DESKTOP_DIR:-}" ]]; then cp -r "$DESKTOP_DIR" "$root/agent"; else dotnet publish "$repo/src/Desktop" "${self[@]}" -o "$root/agent"; fi
    files+=("$root/agent/tks-desktop$([[ "$system" == windows ]] && echo .exe || true)" "$root/agent/off-limits.json")
fi
if [[ "$system" == windows ]]; then
    dotnet publish "$repo/tests/Checks" "${self[@]}" -o "$root/serve"
    there 'mkdir C:\trial' >/dev/null 2>&1 || true
    scp -q "${opts[@]/-p/-P}" "$root/serve/desktop-checks.exe" "${files[@]}" tester@127.0.0.1:C:/trial/
    # Windows looks through a program that is new to it as it first starts, which can take longer than the harness waits for the agent.
    [[ -n "$prove" ]] || there 'C:\trial\tks-desktop.exe agent <NUL' >/dev/null 2>&1 || true
    # The browser shows the page it is asked for and nothing of its own: no welcome, no tab of news, no question about its last end.
    edge='HKLM\SOFTWARE\Policies\Microsoft\Edge'
    there "reg add $edge /f /v HideFirstRunExperience /t REG_DWORD /d 1 & reg add $edge /f /v PromotionalTabsEnabled /t REG_DWORD /d 0 & reg add $edge /f /v HideRestoreDialogEnabled /t REG_DWORD /d 1 & reg add $edge /f /v ShowRecommendationsEnabled /t REG_DWORD /d 0 & reg add $edge /f /v RestoreOnStartup /t REG_DWORD /d 5" >/dev/null
    # While a notification waits for an answer, Windows brings no window forward. This holds from the machine's next start.
    there 'reg add HKCU\Software\Microsoft\Windows\CurrentVersion\PushNotifications /f /v ToastEnabled /t REG_DWORD /d 0' >/dev/null
    # Only a program of the signed-in session sees its desktop, so one runs there: it lends the agent to a connection, and runs scripts.
    there "schtasks /Create /F /TN serve /SC ONCE /ST 00:00 /IT /RL LIMITED /TR \"C:\\trial\\desktop-checks.exe serve $agent_port C:\\trial\\tks-desktop.exe\" & schtasks /Run /TN serve" >/dev/null 2>&1
    reach=(-W "127.0.0.1:$agent_port" tester@127.0.0.1)
    session=(-W "127.0.0.1:$((agent_port + 1))" tester@127.0.0.1)
else
    there 'mkdir -p ~/trial ~/Documents'
    # A desktop has a program that shows notifications, and those of Chromium may be seen (the tasks note-*).
    there 'pgrep -x dunst >/dev/null || DISPLAY=:0 i3-msg -q "exec --no-startup-id dunst"; mkdir -p ~/.config/tks-desktop; echo "{\"notifications\":[{\"name\":\"Chromium\",\"program\":\"chromium.desktop\"}]}" > ~/.config/tks-desktop/choices.json'
    # The browser shows the page it is asked for and nothing of its own.
    there 'sudo mkdir -p /etc/firefox/policies && echo "{\"policies\": {\"OverrideFirstRunPage\": \"\", \"OverridePostUpdatePage\": \"\", \"DontCheckDefaultBrowser\": true, \"DisableTelemetry\": true, \"SkipTermsOfUse\": true, \"Permissions\": {\"Autoplay\": {\"Default\": \"allow-audio-video\"}, \"Microphone\": {\"Allow\": [\"http://localhost:18193\"]}}, \"Preferences\": {\"browser.sessionstore.resume_from_crash\": {\"Value\": false, \"Status\": \"locked\"}}}}" | sudo tee /etc/firefox/policies/policies.json >/dev/null'
    dotnet publish "$repo/tests/Checks" "${self[@]}" -o "$root/serve"
    scp -q "${opts[@]/-p/-P}" "$root/serve/desktop-checks" "${files[@]}" tester@127.0.0.1:trial/
    reach=(tester@127.0.0.1 'DISPLAY=:0 exec ~/trial/tks-desktop agent')
    session=(tester@127.0.0.1 'DISPLAY=:0 exec bash -s')
fi
# In the machine the agent finds the harness where it looks for one, and the browser the web site where the tasks say it is.
ssh "${opts[@]}" -N -R "8082:127.0.0.1:$port" -R "18193:127.0.0.1:$((port + 1))" tester@127.0.0.1 </dev/null & pids+=($!)
export TRIAL_SITE=$((port + 1))
printf -v TRIAL_SESSION '%q ' ssh "${opts[@]}" "${session[@]}"; export TRIAL_SESSION
if [[ -n "$prove" ]]; then python3 -Bu "$here/trial.py" "$system" "$out" "$@"; exit; fi

# ---- the harness, with state of its own and nothing of this shell's settings -------------------
(
    key="$(<"$key_file")"; path="$PATH"; user="$USER"; endpoint="${Llm__Endpoint:-http://127.0.0.1:8081}"
    for name in $(compgen -e); do unset "$name" 2>/dev/null || true; done
    export PATH="$path" USER="$user" HOME="$root/home"; mkdir -p "$HOME"
    export Harness__Listen="http://127.0.0.1:$port" Llm__Endpoint="$endpoint" Llm__LlamaCpp__ApiKey="$key" Llm__Family=gemma4 Llm__Variant=12b
    export Harness__Monitor__Acts=true Harness__Monitor__MaximumPoll=00:00:15 Harness__Tools__Defaults__todowrite=false Harness__Tools__Defaults__subagent=false Llm__Scheduler__WarmConversations=true # as beside the agent on a person's computer
    export Assistant__Agents__desktop__Name="This computer" Assistant__Agents__desktop__Command="$here/wire.sh"
    i=0; for a in "$out" ssh "${opts[@]}" "${reach[@]}"; do export "Assistant__Agents__desktop__Arguments__$i=$a"; i=$((i + 1)); done
    cd "$bin"; exec ./tks-assistant
) >"$out/harness.log" 2>&1 & pids+=($!)
export TRIAL_HARNESS="http://127.0.0.1:$port"
# The trial talks to the harness as a client of the Agent Client Protocol does, through this program.
dotnet publish "$assistant/src/Acp" -c Release -r linux-x64 --self-contained -p:PublishAot=false -p:PublishSingleFile=true -v q -nologo -o "$root/acp"
export TRIAL_ACP="$root/acp/tks-acp"
export TRIAL_ABOUT="tks-desktop $version on $system, $(date +%F): $tried"
# A run that breaks off is recorded too, with the tasks it did.
failed=0; python3 -Bu "$here/trial.py" "$system" "$out" "$@" || failed=$?
[[ ! -e "$out/results.json" ]] || python3 -B "$here/record.py" "$out" "$version" "$system" "$(basename "$(realpath "$bin")" | sed "s:^harness-::")" "$tried"
rm -f "$out/to-agent.jsonl" "$out/from-agent.jsonl" # what they held stands beside each task by now
[[ "$system" == linux ]] || scp -q "${opts[@]/-p/-P}" tester@127.0.0.1:C:/trial/agent.log "$out/" 2>/dev/null || true
exit "$failed"
