// start.js — the setup program and the first start.
import { FOUND, locals, remote, speech } from "./told.js";

const fresh = { "12b": { state: "used" }, e4b: { state: "absent" } };
const first = (more = {}) => (s) => s.told({ models: { first: true, list: locals(fresh), needed: 8.9e9, folder: "C:\\Users\\Marta\\TKS Assistant models", free: 212e9, ...speech, ...more } });
const NO_CARD = { card: null, list: locals({ "12b": { state: "absent" }, e4b: { state: "absent" } }), needed: 0.3e9 };
const parts = (/** @type {number} */ got) => [
  { id: "speech", name: "Speech", bytes: 121e6, got: 121e6, done: true }, { id: "speech-card", name: "NVIDIA support for speech", bytes: 154e6, got: 154e6, done: true },
  { id: "engine", name: "NVIDIA support", bytes: 606e6, got: 606e6, done: true }, { id: "whisper-small", name: "Whisper small", bytes: 488e6, got: 488e6, done: true }, { id: "smart-turn", name: "Smart Turn 3.2", bytes: 32e6, got: 32e6, done: true },
  { id: "voice", name: "Voice", bytes: 63e6, got: 63e6, done: true }, { id: "12b", name: "Gemma 4 12B", bytes: 7.6e9, got, done: false },
];

const PIECE = /** @type {const} */ ("piece");

/** @type {import("./index.js").Sheet[]} */
export const START = [
  {
    id: "StartSetup", page: "start", title: "Installing · The setup program", lead: "For Windows. It puts the app alone on the computer, and takes the place of the version before with its settings and models as they are.",
    code: ["deploy/windows/setup.iss", "scripts/installer.sh"],
    rules: [
      "Windows draws these windows, so they are drawn here by hand. Their words are the setup's.",
      "It is not signed: Windows warns of it first, and the way on is More info, then Run anyway.",
      "It asks for no administrator.",
      "On Linux there is no setup program: the app is built from its sources.",
    ],
    says: { "deploy/windows/setup.iss": ["Create a desktop shortcut", "Start with Windows", "Start "] },
    states: [
      { name: "Shortcuts", when: "The first page. An update does not ask.", shows: "setup", setup: { title: "Select Additional Tasks", sub: "Which additional tasks should be performed?", ticks: [["Create a desktop shortcut", true], ["Start with Windows", false]], buttons: ["Install", "Cancel"] } },
      { name: "It copies", shows: "setup", setup: { title: "Installing", sub: "Please wait while Setup installs TKS Desktop on your computer.", part: 62, buttons: ["Cancel"] } },
      { name: "Done", when: "The app starts and shows its first start.", shows: "setup", setup: { title: "Completing the TKS Desktop Setup", sub: "Setup has finished installing TKS Desktop on your computer.", ticks: [["Start TKS Desktop", true]], buttons: ["Finish"] } },
      { name: "An update the app installs itself", when: "Nothing to press. The app opens when it is done.", shows: "setup", setup: { title: "Installing", sub: "Please wait while Setup installs TKS Desktop on your computer.", part: 62, buttons: [] } },
    ],
  },
  {
    id: "StartFirst", page: "start", stage: "settings", title: "Installing · The first start", lead: "The app gets its models itself. This is all it asks, and the window closes when they are there.",
    code: ["voice/src/settings/First.jsx", "voice/src/settings/Reach.jsx", "src/Desktop/App/Downloads.cs", "src/Desktop/App/Catalog.cs"],
    says: { "src/Desktop/App/Downloads.cs": ["o connection"] },
    rules: ["What the card can run best is chosen already.", "A download that was cut goes on where it was.", "Without an NVIDIA card it needs a model on another computer."],
    states: [
      { name: "What to get", shows: "app", play: first() },
      { name: "It is downloading", shows: "app", play: first({ download: { parts: parts(3.1e9), running: true, problem: null } }) },
      { name: "The connection is lost", shows: PIECE, takes: "tab", play: first({ download: { parts: parts(3.1e9), running: false, problem: "No connection" } }) },
      { name: "The disk is too full", shows: PIECE, takes: "tab", play: first({ free: 4.2e9 }) },
      { name: "The model is on another computer", shows: PIECE, takes: "tab", play: first({ list: locals({ "12b": { state: "absent" }, e4b: { state: "absent" } }), needed: 1.4e9, remote: remote({ ...FOUND, state: "here", chosen: true }) }) },
      { name: "No NVIDIA card", shows: PIECE, takes: "tab", play: first({ ...NO_CARD, remote: remote({ chosen: true }) }) },
    ],
  },
];
