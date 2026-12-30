import { SHEETS } from "./states/index.js";

// hands.js — what both stages have: the clock, the presses, and the way `draw.mjs` plays a state.

/** Until what was told is drawn. */
export const settled = () => new Promise((done) => { requestAnimationFrame(() => requestAnimationFrame(() => done(undefined))); });

const called = (/** @type {Element} */ e) => (e.getAttribute("aria-label") || e.textContent || "").trim();
const find = (/** @type {string} */ what, /** @type {string} */ name) => {
  const all = [...document.querySelectorAll(what)];
  const found = all.find((e) => called(e) === name) || all.find((e) => called(e).startsWith(name));
  if (!found) throw new Error(`nothing is called "${name}"`);
  return /** @type {HTMLElement} */ (found);
};

export const hands = {
  /** Time goes by, by the page's own clock. */
  pass: (/** @type {number} */ ms) => /** @type {any} */ (window).passTime(ms),
  /** A press on what is called so, or begins so. */
  press: async (/** @type {string} */ name) => { find("button, [role=tab]", name).click(); await settled(); },
  /** Opens a list or a row that is called so. */
  open: async (/** @type {string} */ name) => { const it = find("[role=combobox], select, button", name); it.focus(); it.click(); await settled(); },
  /** Writes into a field, and leaves it. With `stays` it is still in it. */
  write: async (/** @type {string} */ name, /** @type {string} */ text, stays = false) => {
    const field = /** @type {HTMLInputElement} */ (find("input", name));
    field.focus();
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")?.set?.call(field, text);
    field.dispatchEvent(new Event("input", { bubbles: true }));
    await settled();
    if (!stays) field.blur();
    await settled();
  },
};

/** Hands a stage to `draw.mjs`. */
export const show = (/** @type {any} */ stage) => Object.assign(window, {
  sheets: SHEETS.map(({ states, ...sheet }) => ({ ...sheet, states: states.map(({ play: _, ...state }) => state) })),
  play: async (/** @type {number} */ sheet, /** @type {number} */ state) => { await settled(); await SHEETS[sheet].states[state].play?.(stage); await settled(); },
});
