#!/usr/bin/env bash
# Makes the setup program people install the app with: installer.sh <folder>
#   <folder>/app is what bundle.sh put together; the setup program lands in <folder>.
# It is compiled in the test machine, with Inno Setup, which is put there the first time.
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"; vm="${DESKTOP_VM:-$HOME/vm/win10-desktop}"
at="$(cd "${1:?the folder bundle.sh filled}" && pwd)"
for part in tks-desktop.exe harness front voice voice-page; do [[ -e "$at/app/$part" ]] || { echo "$at/app/$part is missing: bundle.sh $at" >&2; exit 1; }; done
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/src/Desktop/tks-desktop.csproj")"
inno=7.1.1 inno_sum=8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0
opts=(-i "$vm/key" -o "UserKnownHostsFile=$vm/known_hosts" -o BatchMode=yes -o LogLevel=ERROR)
on() { ssh "${opts[@]}" -p 2222 tester@127.0.0.1 "$@" </dev/null; }
give() { scp -qr "${opts[@]}" -P 2222 "$1" "tester@127.0.0.1:$2" </dev/null; }
stage="$(mktemp -d)"; trap 'rm -rf "$stage"' EXIT

on 'if not exist C:\setup mkdir C:\setup'
if ! on "if exist C:\\inno\\$inno.txt echo there" | grep -q there; then
    curl -fsSL -o "$stage/inno.exe" "https://github.com/jrsoftware/issrc/releases/download/is-${inno//./_}/innosetup-$inno-x64.exe"
    echo "$inno_sum  $stage/inno.exe" | sha256sum -c --quiet
    give "$stage/inno.exe" C:/setup/inno.exe
    on "C:\\setup\\inno.exe /VERYSILENT /SUPPRESSMSGBOXES /CURRENTUSER /NOICONS /DIR=C:\\inno && echo $inno> C:\\inno\\$inno.txt"
fi

# Microsoft's own installer of the web view, for the few computers without it. It is the newest each time, so its signature stands in for a digest.
curl -fsSL -o "$stage/webview.exe" 'https://go.microsoft.com/fwlink/p/?LinkId=2124703'
tar -C "$at" -czf "$stage/app.tgz" app
cp "$repo/deploy/windows/setup.iss" "$repo/src/Desktop/app.ico" "$stage/"
on '(if exist C:\setup\app rmdir /S /Q C:\setup\app) & (if exist C:\setup\out rmdir /S /Q C:\setup\out)'
for file in webview.exe app.tgz setup.iss app.ico; do give "$stage/$file" C:/setup/; done
on 'powershell -NoProfile -Command "$s = Get-AuthenticodeSignature C:\setup\webview.exe; if ($s.Status -ne 1 -and $s.Status -ne \"Valid\" -or $s.SignerCertificate.Subject -notmatch \"O=Microsoft Corporation\") { exit 1 }"' \
    || { echo "The installer of WebView2 is not signed by Microsoft" >&2; exit 1; }
on "cd C:\\setup && tar -xzf app.tgz && C:\\inno\\ISCC.exe /Q /DVersion=$version /DFrom=C:\\setup\\app /DWebView=C:\\setup\\webview.exe /OC:\\setup\\out setup.iss"
scp -q "${opts[@]}" -P 2222 "tester@127.0.0.1:C:/setup/out/TKS-Assistant-Setup-$version.exe" "$at/" </dev/null
on 'rmdir /S /Q C:\setup\app & del C:\setup\app.tgz' >/dev/null
ls -l "$at/TKS-Assistant-Setup-$version.exe"
