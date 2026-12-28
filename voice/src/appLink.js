// appLink.js — what the page and the app that holds it tell each other, each message a JSON object with a `kind`
// (`src/Desktop/App/VoiceMessages.cs` declares them on the app's side).
//
//   page → app   { kind: "state", state, muted, talking }   what the microphone does, and whether the person is talking
//                { kind: "level", level }                   the loudness of the assistant's voice, 0..1
//                { kind: "log", text }                      a line for the app's log
//                { kind: "theme", accent }                  the palette's accent, [red, green, blue], which the bubble takes
//                { kind: "shown", sides, card }             where words stand on the page, each { x, y, width, height }; card or null
//                { kind: "copy", text }                     something for the clipboard, which a page without the focus may not write
//   app → page   { kind: "mute", muted }                    the person muted or unmuted
//                { kind: "hush" }                           the person pulled the emergency stop
//                { kind: "point", over }                    what the person's mouse is on: "bubble", "side", "card" or ""
//                { kind: "press", x, y }                    they pressed the card there

/**
 * The link over the web view's own messages; in a browser, where there is no app, it says nothing and hears nothing.
 * @returns {{ tell: (message: object) => void, listen: (heard: (message: any) => void) => () => void }}
 */
export function appLink() {
  const view = window.chrome && window.chrome.webview;
  if (!view) return { tell: () => {}, listen: () => () => {} };
  return {
    tell: (message) => view.postMessage(message),
    listen: (heard) => {
      const on = (e) => heard(e.data);
      view.addEventListener("message", on);
      return () => view.removeEventListener("message", on);
    },
  };
}
