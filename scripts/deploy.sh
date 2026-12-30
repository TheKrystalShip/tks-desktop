#!/usr/bin/env bash
# Updates the app that is installed on a Windows computer, over ssh and with no setup program and no GitHub: deploy.sh <host> <folder>
# <folder>/app holds the new files: the program alone, as publish-in-vm.sh leaves it in <folder>, or everything, as bundle.sh does.
# Only files that differ are sent. A part the folder has not (harness, front, voice, voice-page) stays as it is there. The app has to be closed.
# What was replaced is kept in %LOCALAPPDATA%\tks-assistant\previous until the next one.
set -euo pipefail
host="${1:?the ssh host}"; from="$(cd "${2:?the folder publish-in-vm.sh or bundle.sh filled}/app" && pwd)"
id="$(sed -n 's/^#define Id "\(.*\)"/\1/p' "$(dirname "$0")/../deploy/windows/setup.iss")"
opts=(-o BatchMode=yes); [[ -z "${DEPLOY_SSH:-}" ]] || read -ra opts <<<"$DEPLOY_SSH"
run() { ssh "${opts[@]}" "$host" "powershell -NoProfile -EncodedCommand $( (echo '$ProgressPreference="SilentlyContinue"; $ErrorActionPreference="Stop"'; cat) | iconv -t UTF-16LE | base64 -w0)" </dev/null 2>/dev/null; }
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT

# Where the setup program put it, and the digest of each file there.
run <<X >"$work/there" || { sed -n 's/^! //p' "$work/there" >&2; exit 1; }
\$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\\${id}_is1'
if (-not (Test-Path \$key)) { '! The app is not installed there. Run the setup program on that computer once (scripts/installer.sh makes it).'; exit 3 }
\$at = (Get-ItemProperty \$key).InstallLocation.TrimEnd('\\')
if (@(Get-Process | Where-Object { \$_.Path -and \$_.Path.StartsWith(\$at + '\\', 'OrdinalIgnoreCase') }).Count) { '! The app is open there. Close it first.'; exit 3 }
'@ ' + \$at
Get-ChildItem -LiteralPath \$at -Recurse -File | ForEach-Object { (Get-FileHash -Algorithm SHA256 -LiteralPath \$_.FullName).Hash.ToLower() + ' ' + \$_.FullName.Substring(\$at.Length + 1).Replace('\\', '/') }
X
tr -d '\r' <"$work/there" | grep -v '^@ ' | sort >"$work/old" || true
at="$(tr -d '\r' <"$work/there" | sed -n 's/^@ //p')"
(cd "$from" && find . -type f -printf '%P\0' | xargs -0 sha256sum | sed 's/  / /' | sort) >"$work/new"
comm -13 "$work/old" "$work/new" | cut -d' ' -f2- >"$work/send"
# Within the parts that are replaced, what the new version has not goes.
parts="$(cd "$from" && find . -mindepth 1 -maxdepth 1 -type d -printf '%P|')"
# Everything is there: a part it has not is none of the app any more.
[[ -d "$from/harness" && -d "$from/front" && -d "$from/voice-page" ]] && parts="harness|front|voice|voice-page|"
cut -d' ' -f2- "$work/old" | grep -E "^(${parts%|})/" | sort >"$work/had" || true
cut -d' ' -f2- "$work/new" | sort | comm -23 "$work/had" - >"$work/gone"
[[ -s "$work/send" || -s "$work/gone" ]] || { echo "Nothing differs on $host"; exit 0; }

tar -C "$from" -czf "$work/send.tgz" -T "$work/send"
echo "$(wc -l <"$work/send") files to send, $(du -h "$work/send.tgz" | cut -f1); $(wc -l <"$work/gone") to delete"
run <<'X'
$in = "$env:LOCALAPPDATA\tks-assistant\incoming"
if (Test-Path $in) { Remove-Item -Recurse -Force $in }
New-Item -ItemType Directory -Force "$in\files" | Out-Null
X
scp -q "${opts[@]}" "$work/send.tgz" "$work/send" "$work/gone" "$host:AppData/Local/tks-assistant/incoming/" </dev/null 2>/dev/null
run <<X
\$at = '$at'; \$kept = "\$env:LOCALAPPDATA\tks-assistant"; \$in = "\$kept\incoming"; \$previous = "\$kept\previous"
tar.exe -xzf "\$in\send.tgz" -C "\$in\files"
if (\$LASTEXITCODE) { throw 'The files did not arrive whole.' }
if (Test-Path \$previous) { Remove-Item -Recurse -Force \$previous }
foreach (\$file in @(Get-Content "\$in\send") + @(Get-Content "\$in\gone") | Where-Object { \$_ }) {
    \$to = Join-Path \$at \$file
    if (Test-Path -LiteralPath \$to) {
        \$aside = Join-Path \$previous \$file
        New-Item -ItemType Directory -Force (Split-Path \$aside) | Out-Null
        Move-Item -LiteralPath \$to \$aside
    }
    if (Test-Path -LiteralPath "\$in\files\\\$file") {
        New-Item -ItemType Directory -Force (Split-Path \$to) | Out-Null
        Move-Item -LiteralPath "\$in\files\\\$file" \$to
    }
}
Remove-Item -Recurse -Force \$in
Set-Content -NoNewline "\$at\installed" 'deployed'
\$version = (Get-Item "\$at\tks-desktop.exe").VersionInfo.ProductVersion.Split('+')[0]
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\\${id}_is1' DisplayVersion \$version
"Updated \$at to \$version"
X
