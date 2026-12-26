set -euo pipefail
docs=~/Documents site=http://localhost:18193
# What a file holds, or that there is none.
held() { if [[ -e "$1" ]]; then printf 'holds: %s\n' "$(<"$1")"; else echo 'no such file'; fi; }
tell() { curl -fsS --data-binary "$1" "$site/told"; }
told() { printf 'told: %s\n' "$(curl -fsS "$site/told")"; }
# The programs whose windows are open, by their class; the bar is always there.
windows() { printf 'windows: %s\n' "$(i3-msg -t get_tree | { grep -o '"class":"[^"]*"' || true; } | cut -d'"' -f4 | { grep -vx i3bar || true; } | sort -u | paste -sd' ')"; }
# Waits until a program's window is open.
open_window() { for _ in $(seq 100); do [[ "$(windows)" == *"$1"* ]] && return; sleep 0.1; done; echo "No window of $1 within 10 s" >&2; return 1; }
# Gives keys to a program's window, or types into it.
keys() { i3-msg -q "[class=\"$1\"] focus"; sleep 0.3; xdotool key "$2"; sleep 0.2; }
typed() { i3-msg -q "[class=\"$1\"] focus"; sleep 0.3; xdotool type --delay 20 "$2"; sleep 0.2; }
