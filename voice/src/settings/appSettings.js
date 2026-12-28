import { createStore } from "@thekrystalship/krystal";

// appSettings.js — what the app holds of its settings, and what the page may ask of it (`src/Desktop/App/SettingsMessages.cs` declares both on the app's
// side). The app answers each with the whole of what holds now, so the page shows what is and never what was asked for.
//
//   app → page   { kind: "settings", version, model, monitors, monitor, startsWithWindows, terminals, programs, open, speech, restarting }
//   page → app   { kind: "open" }                          the page is there
//                { kind: "dark", on }                      the palette is a dark one: the title bar's
//                { kind: "monitor", number }               the monitor the bubble stands on
//                { kind: "startWithWindows" | "terminals", on }
//                { kind: "speechMemory", on } | { kind: "speechThreads" | "speechRate", number }   the speech daemon starts again with it
//                { kind: "addProgram", program? }          one that is open, by its file's name; without it the person picks a file
//                { kind: "removeProgram", program }
//                { kind: "openLogs" | "openMicrophone" | "restart" }

/** @typedef {{ name: string, program: string }} Program */
/**
 * @typedef {object} AppSettings
 * @property {string} version
 * @property {string} model
 * @property {{ number: number, width: number, height: number }[]} monitors
 * @property {number} monitor
 * @property {boolean} startsWithWindows
 * @property {boolean | null} terminals whether terminals are kept off limits; null where the person's own list has none
 * @property {Program[]} programs those the person keeps the assistant out of
 * @property {Program[]} open those that are open and not among them
 * @property {{ keepMemory: boolean, threads: number, rate: number }} speech what the speech daemon runs with
 * @property {boolean} restarting
 */

/** @param {ReturnType<typeof import("../appLink.js").appLink>} app */
export function createAppSettings(app) {
  const store = createStore({ told: /** @type {AppSettings | null} */ (null) });
  app.listen((message) => { if (message.kind === "settings") store.setState({ told: message }); });
  return Object.assign(store, { ask: (/** @type {string} */ kind, more = {}) => { app.tell({ kind, ...more }); } });
}
