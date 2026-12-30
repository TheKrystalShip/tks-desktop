# Every task finds an empty desktop and three files in Documents. A browser that is killed asks about it when it starts again, so it is
# asked to end.
pkill -x 'mousepad|pcmanfm|gnome-calculato|alacritty|firefox|chromium' || true
for _ in $(seq 50); do pgrep -x 'mousepad|firefox' >/dev/null || break; sleep 0.1; done
pkill -9 -x 'mousepad|firefox' || true
# A browser that was killed a few times asks about it as it starts.
for profile in ~/.mozilla/firefox/*/ ~/.config/mozilla/firefox/*/; do [ -e "$profile/prefs.js" ] && echo 'user_pref("toolkit.startup.max_resumed_crashes", -1);' > "$profile/user.js"; done
rm -rf ~/.local/share/Mousepad ~/shopping* "${docs:?}"/* # the editor offers the home folder first, so a list may be there too
printf 'Rent 640\nFood 310\n' > "$docs/budget-2026.txt"
printf 'Dear Ana,\nThe keys are under the mat.\n' > "$docs/letter to Ana.txt"
echo 'Valid until March 2031.' > "$docs/boiler warranty.txt"
mkdir -p ~/Downloads && find ~/Downloads -mindepth 1 -delete
tell reset
