#!/usr/bin/env bash
# Installs a bundle on a Windows computer over ssh: deploy.sh <host> <folder there, E:/tks-assistant> <bundle.sh's folder>
#   deploy.sh <host> <folder there> --look      says what is installed and whether something runs from there, and changes nothing
# The app has to be closed. What it replaces is kept beside it in previous\, once; the models, llama.cpp and settings.env stay as they are.
set -euo pipefail
host="${1:?the ssh host}"; there="${2:?the folder on it}"; [[ "${3:?the folder bundle.sh filled, or --look}" == --look ]] || from="$(cd "$3/app" && pwd)"
run() { ssh "$host" "powershell -NoProfile -EncodedCommand $( (echo '$ProgressPreference="SilentlyContinue"; $ErrorActionPreference="Stop"'; cat) | iconv -t UTF-16LE | base64 -w0)" </dev/null 2>/dev/null; }
run <<X
\$running = @(Get-Process | Where-Object { \$_.Path -and \$_.Path.Replace('\\','/').StartsWith('$there/', 'OrdinalIgnoreCase') })
if (\$running.Count) { 'Something runs from $there, so nothing was installed:'; \$running | ForEach-Object { "  \$(\$_.Path), process \$(\$_.Id), since \$(\$_.StartTime)" }; exit 3 }
if ('${3:-}' -eq '--look') { 'Nothing runs there. Installed now: ' + \$(if (Test-Path '$there/tks-desktop.exe') { (Get-Item '$there/tks-desktop.exe').VersionInfo.ProductVersion } else { 'nothing' }); exit 0 }
if (Test-Path '$there/incoming') { Remove-Item -Recurse -Force '$there/incoming' }
New-Item -ItemType Directory -Force '$there/incoming' | Out-Null
X
[[ "$3" != --look ]] || exit 0
scp -qr "$from"/* "$host:$there/incoming/" </dev/null 2>/dev/null
run <<X
\$at = '$there'
if (Test-Path "\$at/previous") { Remove-Item -Recurse -Force "\$at/previous" }
New-Item -ItemType Directory "\$at/previous" | Out-Null
foreach (\$new in Get-ChildItem "\$at/incoming") {
    if (Test-Path "\$at/\$(\$new.Name)") { Move-Item "\$at/\$(\$new.Name)" "\$at/previous/" }
    Move-Item \$new.FullName "\$at/"
}
Remove-Item "\$at/incoming"
if (-not (Test-Path "\$at/settings.env")) { Copy-Item "\$at/settings.env.example" "\$at/settings.env" }
\$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'TKS Assistant.lnk'))
\$link.TargetPath = (Resolve-Path "\$at/tks-desktop.exe").Path; \$link.Arguments = ''; \$link.WorkingDirectory = (Resolve-Path \$at).Path
\$link.Description = 'Talk to this computer'; \$link.IconLocation = \$link.TargetPath + ',0'; \$link.Save()
'Installed ' + (Get-Item "\$at/tks-desktop.exe").VersionInfo.ProductVersion
X
