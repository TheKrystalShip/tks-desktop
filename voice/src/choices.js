import { THEME_KEY, createStore, themeConfig, themeStore } from "@thekrystalship/krystal";

// choices.js — what the person chose that is the pages' own: the microphone, the speaker, whether the words stand beside the bubble, how long a
// pause may be, and whether the assistant thinks first. The palette is
// Krystal's (`themeStore`). They are kept in the storage the two pages of the app share, the voice and the settings, so a choice made on the one
// holds on the other at once: a browser tells a page what another page of the same address has stored.

const KEY = "tks-desktop:choices";

/**
 * @typedef {object} Choices
 * @property {string} microphone the browser's name of it, "" for the one of Windows
 * @property {string} speaker the same
 * @property {boolean} words whether the words stand beside the bubble
 * @property {number} pause how long the person may stop within a sentence before it is taken as said, in milliseconds
 * @property {boolean} quiet whether the assistant is silent: it writes, and says nothing
 * @property {import("./spokenWords.js").Said} said the person's own words for what they say to the microphone and the voice
 * @property {boolean} aloud whether it says aloud that something it waited for is over
 * @property {boolean} think whether the assistant thinks before it answers
 */
/** @type {Choices} */
const FIRST = { microphone: "", speaker: "", words: true, pause: 2000, quiet: false, said: {}, aloud: true, think: false };

const kept = () => {
  try { return { ...FIRST, ...JSON.parse(window.localStorage.getItem(KEY) || "{}") }; } catch { return FIRST; }
};

const choices = createStore(kept());

/** @param {Partial<Choices>} next */
const choose = (next) => {
  choices.setState(next);
  window.localStorage.setItem(KEY, JSON.stringify(choices.getState()));
};

/** Follows what the other page stores, for as long as this one is open. */
const followChoices = () => {
  window.addEventListener("storage", (e) => {
    if (e.key === KEY) choices.setState(kept());
    if (e.key === THEME_KEY) themeStore.set(e.newValue || themeConfig().default);
  });
};

/**
 * The microphone's session with the pause the person chose in place of the one the assistant names. One that does not cut sentences waits for none.
 * @template {{ endpointing: { stopMs: number, fallbackMs: number } | null }} Mic
 * @param {Mic} mic
 * @param {number} pause
 * @returns {Mic}
 */
const withPause = (mic, pause) => (mic.endpointing ? { ...mic, endpointing: { ...mic.endpointing, fallbackMs: pause } } : mic);

export { choices, choose, followChoices, withPause };
