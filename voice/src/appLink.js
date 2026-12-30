// appLink.js — what the page and the app that holds it tell each other, each message a JSON object with a `kind`
// (`src/Desktop/App/VoiceMessages.cs` declares them on the app's side).
//
//   page → app   { kind: "state", state, muted, talking, working, saying, stuck }   what the microphone does, whether the person is talking, whether a
//                                                         request is at work and the assistant is heard, and whether it stands why it cannot answer
//                { kind: "level", level }                   the loudness of the assistant's voice, 0..1
//                { kind: "log", text }                      a line for the app's log
//                { kind: "theme", accent }                  the palette's accent, [red, green, blue], which the bubble takes
//                { kind: "shown", sides, card, voice, stop, crosses }   where words stand on the page, each { x, y, width, height }; the card and the two at the
//                                                         bubble's foot, the speaker and the stop, or null; and the crosses in the card that end a wait
//                { kind: "waits", count }                   how many things are waited for, for the menu
//                { kind: "over" }                           something that was waited for is over: the app answers with `away`
//                { kind: "copy", text }                     something for the clipboard, which a page without the focus may not write
//                { kind: "failed" }                         a request failed: the app answers with `cannot`
//                { kind: "act", text, place }               what the person pressed in the card, by its id: "showFile", "playGame" and "stopGetting" are about `place`
//   app → page   { kind: "cannot", words, acts, failed }    why it cannot, with what there is to press, each { id, label }; without words the
//                                                         request failed by itself, or something was done about it when `failed` is false
//                { kind: "busy", words, acts }              what keeps it from answering for a while, shown to whoever points at the bubble; without words it is over
//                { kind: "records", on }                    the screen is being recorded, or is no longer
//                { kind: "captured", words, still, detail, on }   what was saved of the screen: the file's name, a small picture as a data address, its length and
//                                                         weight, and whether it is a film; pressed, the page answers with `act`: "openCapture" or "showCapture"
//                { kind: "mute", muted }                    the person muted or unmuted
//                { kind: "hush" }                           the person pulled the emergency stop
//                { kind: "point", over, row }               what the person's mouse is on: "bubble", "side", "card", "voice", "stop" or "", and which of `crosses`
//                { kind: "away", on }                       whether the person was at the computer as something ended
//                { kind: "gets", things }                   what the app gets itself, each { id, name, how, percent }
//                { kind: "press", x, y }                    they pressed the card or the speaker there; a press on the stop comes back as `hush`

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
