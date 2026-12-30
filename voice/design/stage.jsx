import "@thekrystalship/krystal/styles.css";
import "@thekrystalship/krystal-chat/styles.css";
import { createRoot } from "react-dom/client";
import { Sides } from "../src/Sides.jsx";
import { createExchange } from "../src/exchange.js";
import { createWaits } from "../src/waits.js";
import { SHEETS } from "./states/index.js";

// stage.jsx — the words beside the bubble and the card below it, as the app draws them, brought into one state after another. `draw.mjs` opens this page and
// takes what stands in it. Nothing is drawn here: a state only says what the app would be told.

const heard = [];
const app = { tell() {}, listen: (/** @type {(m: any) => void} */ hears) => { heard.push(hears); return () => {}; } };
const client = { monitors: () => Promise.resolve([]), stopMonitor: () => Promise.resolve(null), resumeMonitor: () => Promise.resolve(null) };
const exchange = createExchange();
const waits = createWaits({ client: /** @type {any} */ (client), app: /** @type {any} */ (app), conversationId: "c" });

const settled = () => new Promise((done) => { requestAnimationFrame(() => requestAnimationFrame(() => done(undefined))); });

/** What a state is played with. */
const stage = {
  exchange,
  waits,
  /** Time goes by, by the page's own clock. */
  pass: (/** @type {number} */ ms) => /** @type {any} */ (window).passTime(ms),
  /** The mouse is on something of the app's; `row` is the cross it is on. */
  point: async (/** @type {string} */ over, row = -1) => { heard.forEach((hears) => hears({ kind: "point", over, row })); await settled(); },
  /** A press on what is called so. */
  press: async (/** @type {string} */ name) => {
    const button = [...document.querySelectorAll("button")].find((b) => (b.getAttribute("aria-label") || b.textContent || "").startsWith(name));
    if (!button) throw new Error(`nothing is called "${name}"`);
    button.click();
    await settled();
  },
  waitsFor: (/** @type {any[]} */ monitors) => { waits.handles({ type: "monitors.updated", conversationId: "c", monitors }); },
};

createRoot(/** @type {HTMLElement} */ (document.getElementById("root"))).render(<Sides exchange={exchange} waits={waits} app={/** @type {any} */ (app)} muted={false} />);

Object.assign(window, {
  sheets: SHEETS.map(({ states, ...sheet }) => ({ ...sheet, states: states.map(({ play: _, ...state }) => state) })),
  play: async (/** @type {number} */ sheet, /** @type {number} */ state) => { await settled(); await SHEETS[sheet].states[state].play(stage); await settled(); },
});
