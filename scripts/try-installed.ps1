# Whether the app that was just installed here is whole: its version, its files, and its harness and front with the speech program it gets, which load
# the speech models and say that they hear and speak. GitHub's build runs it before anything is published. It needs no graphics card.
#   try-installed.ps1 <version> <the update.json of this version>
param([Parameter(Mandatory)][string]$Version, [Parameter(Mandatory)][string]$Told)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$at = "$env:LOCALAPPDATA\Programs\TKS Assistant"
$has = (Get-Item "$at\tks-desktop.exe").VersionInfo.ProductVersion.Split('+')[0]
if ($has -ne $Version) { throw "It installed $has and not $Version" }
foreach ($file in 'LICENSE', 'NOTICES.txt', 'off-limits.json', 'voice-page\index.html', 'voice-page\settings.html') { if (-not (Test-Path "$at\$file")) { throw "$file is missing" } }

$work = New-Item -ItemType Directory -Force (Join-Path $env:TEMP "tks-try-$PID")
$face = 'https://huggingface.co'
$files = @{
    'whisper.bin' = "$face/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.en.bin"
    'turn.onnx'   = "$face/pipecat-ai/smart-turn-v3/resolve/f766f81d3cfdf7737ac64aad813d91bbfd56bf93/smart-turn-v3.2-gpu.onnx"
    'voice.onnx'  = "$face/mesmertech/mesm-tts/resolve/40a3b2aa25ac9f1eea64b7ecb1da39891590820e/onnx/heart/v2g.onnx"
}
# The program that hears and speaks is the one this version gets by itself, taken and held against its digest as the app does.
$speech = ((Get-Content -Raw $Told | ConvertFrom-Json).parts | Where-Object { $_.id -eq 'speech' }).files[0]
$files['speech.zip'] = $speech.address
foreach ($file in $files.GetEnumerator()) { curl.exe -fsSL --retry 3 -o "$work\$($file.Key)" $file.Value; if ($LASTEXITCODE) { throw "$($file.Key) could not be downloaded" } }
if ((Get-FileHash "$work\speech.zip").Hash -ne $speech.sha256) { throw 'The speech program is not the one that was meant' }
Expand-Archive "$work\speech.zip" "$work\speech"

$settings = @{
    LOCALAPPDATA = "$work"; Speech__SocketPath = "$work\voice.sock"; Speech__GpuSocketPath = ''; Speech__UseGpu = 'false'; Speech__IdleMinutes = '0'
    Speech__ModelPath = "$work\whisper.bin"; Speech__TurnModelPath = "$work\turn.onnx"; Speech__SpeechModelPath = "$work\voice.onnx"
    Llm__Endpoint = 'http://127.0.0.1:8081'; Llm__Family = 'gemma4'; Llm__Variant = '12b'
    Assistant__Agents__desktop__Name = 'This computer'; Assistant__Agents__desktop__Command = "$at\tks-desktop.exe"; Assistant__Agents__desktop__Arguments__0 = 'agent'
    Front__PageDirectory = "$at\voice-page"; Front__Agents__desktop__Origin = 'http://127.0.0.1:8083'
}
foreach ($one in $settings.GetEnumerator()) { Set-Item "env:$($one.Key)" $one.Value }
$running = foreach ($program in "$work\speech\tks-voice", "$at\harness\tks-assistant", "$at\front\tks-assistant-front") {
    $name = Split-Path $program -Leaf
    Start-Process "$program.exe" -WorkingDirectory (Split-Path "$program.exe") -PassThru -NoNewWindow -RedirectStandardOutput "$work\$name.log" -RedirectStandardError "$work\$name.err"
}
try {
    $said = ''
    foreach ($i in 1..90) {
        Start-Sleep 1
        curl.exe -s -o NUL -X POST -H 'Content-Length: 0' http://127.0.0.1:8083/speech/wake
        $said = curl.exe -s http://127.0.0.1:8083/speech
        if ($said -match '"loaded":true') { break }
    }
    $log = Get-Content -Raw "$work\tks-voice.log"
    if ($said -notmatch '"hear":true.*"speak":true.*"loaded":true' -or $log -notmatch 'end-of-turn model ready') { throw "Speech did not come up: $said" }
    if ((curl.exe -s http://127.0.0.1:8083/health) -notmatch '"registered":true') { throw 'The harness does not hold the agent' }
    "It hears and speaks after $i s, and the harness holds the agent"
}
catch {
    Get-ChildItem $work -Filter 'tks-*' -File | ForEach-Object { "--- $($_.Name)"; Get-Content $_.FullName -Tail 15 }
    throw
}
finally {
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
}
