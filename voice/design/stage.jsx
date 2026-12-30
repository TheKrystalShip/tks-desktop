import "@thekrystalship/krystal/styles.css";
import "@thekrystalship/krystal-chat/styles.css";
import { createStore, useStore } from "@thekrystalship/krystal";
import { createRoot } from "react-dom/client";
import { Sides } from "../src/Sides.jsx";
import { createExchange } from "../src/exchange.js";
import { createWaits } from "../src/waits.js";
import { hands, settled, show } from "./hands.js";

// stage.jsx — the words beside the bubble and the card below it, as the app draws them, brought into one state after another. `draw.mjs` opens this page and
// takes what stands in it. Nothing is drawn here: a state only says what the app would be told.

const heard = [];
const app = { tell() {}, listen: (/** @type {(m: any) => void} */ hears) => { heard.push(hears); return () => {}; } };
const client = { monitors: () => Promise.resolve([]), stopMonitor: () => Promise.resolve(null), resumeMonitor: () => Promise.resolve(null) };
const exchange = createExchange();
const waits = createWaits({ client: /** @type {any} */ (client), app: /** @type {any} */ (app), conversationId: "c" });
/** How the voice stands (`Voice.jsx`). */
const voice = createStore({ muted: false, quiet: false, saying: false });

const stage = {
  ...hands,
  exchange,
  waits,
  voice: async (/** @type {any} */ next) => { voice.setState(next); await settled(); },
  /** The mouse is on something of the app's; `row` is the cross it is on. */
  point: async (/** @type {string} */ over, row = -1) => { heard.forEach((hears) => hears({ kind: "point", over, row })); await settled(); },
  waitsFor: (/** @type {any[]} */ monitors) => { waits.handles({ type: "monitors.updated", conversationId: "c", monitors }); },
};

const Shown = () => <Sides exchange={exchange} waits={waits} app={/** @type {any} */ (app)} {...useStore(voice, (s) => s)} />;
createRoot(/** @type {HTMLElement} */ (document.getElementById("root"))).render(<Shown />);
show(stage);
