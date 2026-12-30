import "@thekrystalship/krystal/styles.css";
import "@thekrystalship/krystal-chat/styles.css";
import { createRoot } from "react-dom/client";
import { choose } from "../src/choices.js";
import { createAppSettings } from "../src/settings/appSettings.js";
import { Settings } from "../src/settings/Settings.jsx";
import { hands, settled, show } from "./hands.js";
import { settings } from "./states/told.js";

// settings.jsx — the settings window and the first start, as the app draws them. `stage.jsx` is the same for what stands at the bubble.

const heard = [];
const app = { tell() {}, listen: (/** @type {(m: any) => void} */ hears) => { heard.push(hears); return () => {}; } };
const holds = { monitors: [], memories: [], past: null };
const client = {
  monitors: () => Promise.resolve(holds.monitors), stopMonitor: () => Promise.resolve(null), resumeMonitor: () => Promise.resolve(null),
  // Nothing is told meanwhile.
  events: () => new Promise(() => {}),
  voice: () => Promise.resolve({ commands: [] }),
  memories: () => Promise.resolve(holds.memories), memoryLimits: () => Promise.resolve({ summary: 200, body: 4000 }),
  pastConversations: () => (holds.past ? Promise.resolve(holds.past) : Promise.reject(Object.assign(new Error("none"), { status: 404 }))),
};

const stage = {
  ...hands,
  choose,
  /** What the assistant holds, before the page asks for it. */
  holds: (/** @type {Partial<typeof holds>} */ next) => { Object.assign(holds, next); },
  /** The app says how its settings stand; what is left out stands as in `states/told.js`. */
  told: async (/** @type {any} */ more = {}) => { heard.forEach((hears) => hears(settings(more))); await settled(); },
};

createRoot(/** @type {HTMLElement} */ (document.getElementById("root"))).render(<Settings app={createAppSettings(/** @type {any} */ (app))} client={/** @type {any} */ (client)} />);
show(stage);
