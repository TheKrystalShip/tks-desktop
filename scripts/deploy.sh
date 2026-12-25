#!/usr/bin/env bash
# Copies the app to a Windows computer over ssh: deploy.sh <host> <folder there, E:/tks-assistant> <folder>
# <folder>/app holds what is copied: the program alone, as publish-in-vm.sh leaves it, or everything, as bundle.sh does.
# The app has to be closed. What it replaces is kept beside it in previous\, once; the models, llama.cpp and settings.env stay as they are.
set -euo pipefail
host="${1:?the ssh host}"; there="${2:?the folder on it}"; from="$(cd "${3:?the folder bundle.sh filled}/app" && pwd)"
run() { ssh "$host" "powershell -NoProfile -EncodedCommand $( (echo '$ProgressPreference="SilentlyContinue"; $ErrorActionPreference="Stop"'; cat) | iconv -t UTF-16LE | base64 -w0)" </dev/null 2>/dev/null; }
run <<X
if (@(Get-Process | Where-Object { \$_.Path -and \$_.Path.Replace('\\','/').StartsWith('$there/', 'OrdinalIgnoreCase') }).Count) { 'The app, or a model server, is running from $there: it has to end first.'; exit 3 }
if (Test-Path '$there/incoming') { Remove-Item -Recurse -Force '$there/incoming' }
New-Item -ItemType Directory -Force '$there/incoming' | Out-Null
X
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
