#!/usr/bin/env bash
# The app's voice page, talked to: the page in a browser with a harness, a front and the speech daemon of this machine, and a microphone that
# hears what the check says. It asks aloud, has it think first, talks over an answer, mutes and unmutes by voice, and starts the harness again under the page.
#   run.sh        needs a model server (Llm__Endpoint, its key in TKS_SUITE_MODEL_KEY_FILE), the speech daemon (Speech__SocketPath) and the page built (voice/)
# CHECKS_ONLY=<words of a step's name> tries that one alone.
# What it does not try is Windows: the web view, the bubble and a real microphone.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; repo="$here/../.."; assistant="${ASSISTANT_REPO:-$repo/../tks-assistant}"
key_file="${TKS_SUITE_MODEL_KEY_FILE:-$HOME/.config/tks-assistant-suite/model-key}"
playwright="${PLAYWRIGHT_DIR:-$repo/../scripts/visual-harness/node_modules/playwright}"
harness=http://127.0.0.1:18172 front=http://127.0.0.1:18173
[[ -f "$repo/voice/dist/index.html" ]] || { echo "The voice page is not built: npm run build in voice/" >&2; exit 2; }
root="$(mktemp -d)"; pids=()
finish() { status=$?; for pid in "${pids[@]}" $(cat "$root/harness.pid" 2>/dev/null); do kill "$pid" 2>/dev/null || true; done; wait 2>/dev/null || true
    if [[ $status == 0 ]]; then rm -rf "$root"; else echo "Logs in $root"; fi; }
trap finish EXIT
for part in Harness Front; do dotnet build "$assistant/src/$part" -c Release -v q -nologo -o "$root/$part" >"$root/build-$part.log" || { tail -5 "$root/build-$part.log"; exit 1; }; done
dotnet build "$assistant/tests/Agent.Mcp.Core.Sample" -c Release -v q -nologo -o "$root/agent" >"$root/build-agent.log"

# Starts a program with nothing of this shell's settings, so that what it runs with is what stands here.
start() {
    local name="$1" program="$2"; shift 2
    (cd "$(dirname "$program")"; exec env -i PATH="$PATH" HOME="$root" USER="$USER" DOTNET_ROOT="${DOTNET_ROOT:-/usr/share/dotnet}" "$@" "$program" >>"$root/$name.log" 2>&1) &
    echo $! >"$root/$name.pid"
}
# The key is read by the harness's own shell and is on no command line.
cat >"$root/harness.sh" <<X
#!/usr/bin/env bash
export Llm__LlamaCpp__ApiKey="\$(<"$key_file")"
cd "$root/Harness"; exec ./tks-assistant
X
chmod +x "$root/harness.sh"
harness_settings=(Harness__Listen="$harness" Llm__Endpoint="${Llm__Endpoint:-http://127.0.0.1:8081}" Llm__Family=gemma4 Llm__Variant=12b
    Speech__SocketPath="${Speech__SocketPath:-/run/tks-voice/voice.sock}" Harness__Tools__Defaults__monitor=false
    Assistant__Agents__desktop__Name="This computer" Assistant__Agents__desktop__Command="$root/agent/agent-mcp-core-sample")
start harness "$root/harness.sh" "${harness_settings[@]}"
start front "$root/Front/tks-assistant-front" Front__Listen="$front" Front__Harness__Address="$harness" Front__Agents__desktop__Origin="$front" Front__PageDirectory="$repo/voice/dist"
pids+=("$(cat "$root/front.pid")")
for _ in $(seq 60); do curl -sf "$front/health" 2>/dev/null | grep -q '"registered":true' && break; sleep 0.5; done

# The check has the harness started again by making the file restart, which is gone once the harness answers.
(while sleep 0.2; do [[ -e "$root/restart" ]] || continue; kill "$(cat "$root/harness.pid")"; while curl -s -o /dev/null "$harness"; do sleep 0.2; done; start harness "$root/harness.sh" "${harness_settings[@]}"
    until curl -s -o /dev/null "$harness"; do sleep 0.2; done; rm "$root/restart"; done) & pids+=($!)
node "$here/talk.mjs" "$playwright" "$front" "$root/restart"
