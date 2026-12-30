import { createStore } from "@thekrystalship/krystal";

// exchange.js — what is shown beside the bubble: what the person said, what the assistant does and says, and the last exchange
// for whoever points at the bubble. The voice session tells it what happens (`Voice.jsx`), the sides are drawn from it (`Sides.jsx`),
// and it holds the only clocks: how long something stands once nothing more comes of it.

/** How long what was heard stands at least once it is whole, how long the end of a job does, and how long the last words stay after they were said, in milliseconds. */
const READ_MS = 1500;
const END_MS = 5000;
const SAID_MS = 1200;
/** How long the last words of an answer nobody hears stay: so long for each of them, between the two. */
const WORD_MS = 280, WRITTEN_LEAST_MS = 3500, WRITTEN_MOST_MS = 15000;
/** As much of the end of an answer as can show, in characters. */
const END_OF = 400;
/** What was heard and came to nothing that shows. */
const ALONE_MS = 6000;
/** How long the assistant thinks before the word for it shows, so that a short thought shows nothing. */
const THINK_MS = 2000;

/**
 * @typedef {object} Exchange
 * @property {string} you what the person says or has just said, "" for nothing
 * @property {boolean} open they may still go on
 * @property {number} sure how many of those words, from the first, are certain
 * @property {string} say the sentence that is being said, or the end of what is being written while the assistant is silent
 * @property {boolean} written it is the second: the end of it shows, and not the start
 * @property {{ label: string, at: string } | null} step what the assistant does now, and the window it named for it
 * @property {{ content: string, status: string }[]} parts the assistant's own list of what is to do in this job
 * @property {boolean} working a turn runs
 * @property {{ seconds: number, long: boolean, words: string } | null} thinks the assistant thinks: for how many seconds by now, whether that is long enough to be said beside the bubble, and what,
 *   "" where who answers keeps it to itself
 * @property {string[]} thoughts what it thought in the last exchange, a piece for each time it did
 * @property {number} thought how many seconds it thought in all
 * @property {{ kind: "stopped" | "failed", words: string } | null} end how a job ended that was not finished
 * @property {{ words: string, acts: { id: string, label: string }[] } | null} cannot why the assistant cannot answer, until something is done about it
 * @property {{ words: string, acts: { id: string, label: string }[] } | null} busy what keeps the assistant from answering for a while, for whoever points at the bubble
 * @property {boolean} records the screen is being recorded
 * @property {{ name: string, still: string, detail: string, plays: boolean } | null} captured what was saved of the screen in the last exchange: its file's name, a small picture of it, its length and weight, and whether it is a film
 * @property {string} asked what the last exchange began with
 * @property {boolean} over it tells of something that was waited for
 * @property {string} answer what it came to
 */

/** @returns {Exchange} */
const nothing = () => ({ you: "", open: false, sure: 0, say: "", written: false, step: null, parts: [], working: false, thinks: null, thoughts: [], thought: 0, end: null, cannot: null, busy: null, records: false, captured: null, asked: "", over: false, answer: "" });

/** The words of a text, as they are drawn. */
const wordsOf = (/** @type {string} */ text) => text.split(/\s+/).filter(Boolean);
// A capital or a full stop says how far the recogniser thinks the sentence goes, and not which word it is.
const plain = (/** @type {string} */ word) => word.toLowerCase().replace(/[^\p{L}\p{N}]/gu, "");
/** How many words two readings begin with alike. */
const alike = (/** @type {string[]} */ a, /** @type {string[]} */ b) => {
  let n = 0;
  while (n < a.length && n < b.length && plain(a[n]) === plain(b[n])) n++;
  return n;
};

/** A text without the signs that only shape it. */
const bare = (/** @type {string} */ text) => text.replace(/```[^\n]*\n?/g, "").replace(/!?\[([^\]]*)\]\([^)]*\)/g, "$1").replace(/^\s*(?:#{1,6}|[-*+]|\d+\.|>)\s+/gm, "").replace(/[*_`~|]+/g, "").replace(/\s+/g, " ").trim();

const done = (parts) => parts.filter((p) => p.status === "completed").length;

function createExchange() {
  const store = createStore(nothing());
  const set = (/** @type {Partial<Exchange>} */ next) => store.setState(next);
  const timers = {};
  const later = (name, ms, then) => { clearTimeout(timers[name]); timers[name] = setTimeout(then, ms); };
  const never = (...names) => names.forEach((name) => clearTimeout(timers[name]));

  let wholeAt = 0;
  // What the person had said when they went on: what is heard next follows it.
  let before = "";
  // The reading before this one, of what is being said now.
  /** @type {string[]} */
  let read = [];
  // The turn at work, as it was told last: whether a call of it ran, and what it had written and thought by then.
  let last = { runs: false, answer: "", thoughts: "" };
  // The thought at work: when it began, how long those before it took together, and where it begins in the turn's thoughts, which come as one text.
  let mind = { since: 0, earlier: 0, from: 0 };
  /** @type {string[]} */
  let pieces = [];
  const thinks = () => {
    if (store.getState().thinks) return;
    mind = { ...mind, since: Date.now(), from: last.thoughts.length };
    pieces = store.getState().thoughts;
    const count = () => {
      const ms = Date.now() - mind.since;
      set({ thinks: { seconds: Math.floor(ms / 1000), long: ms >= THINK_MS, words: store.getState().thinks?.words ?? "" } });
      later("think", 1000, count);
    };
    count();
  };
  const thought = () => {
    if (!store.getState().thinks) return;
    never("think");
    mind = { ...mind, earlier: mind.earlier + Date.now() - mind.since };
    set({ thinks: null, thought: Math.max(1, Math.round(mind.earlier / 1000)) });
  };
  // What was heard gives way once there is something on the other side, but not before it could be read.
  const giveWay = () => {
    if (!store.getState().you || store.getState().open) return;
    later("you", Math.max(0, wholeAt + READ_MS - Date.now()), () => set({ you: "" }));
  };

  return Object.assign(store, {
    /**
     * What the person said, so far or whole. With `asks` it is for the assistant: a request of its own, or a word more to the one at work.
     * @param {string} words
     * @param {boolean} open
     * @param {"anew" | "more"} [asks]
     */
    heard(words, open, asks) {
      never("you");
      // A word more to a request at work is told alone, though it goes on a sentence that stands here.
      const you = before && !words.startsWith(before) ? `${before} ${words}` : words;
      before = open ? you : "";
      read = [];
      if (!open) wholeAt = Date.now();
      const { asked } = store.getState();
      set({ you, open, sure: wordsOf(you).length, end: null, ...(asks ? { asked: asks === "anew" || words.startsWith(asked) ? words : `${asked} ${words}` } : {}) });
      if (!open) later("you", ALONE_MS, () => { if (!store.getState().working) set({ you: "" }); });
    },
    /**
     * What the person says at this moment, as far as it is read: it may still change, and `heard` tells what it came to. A word is
     * certain once two readings in a row have it, since the recogniser guesses how an unfinished sentence ends and seldom twice alike.
     * @param {string} words "" when nothing came of it
     */
    hearing(words) {
      if (!words && !store.getState().open) return;
      never("you");
      const you = [before, words].filter(Boolean).join(" ");
      const now = wordsOf(words);
      const sure = wordsOf(before).length + alike(read, now);
      read = now;
      set({ you, sure, open: !!you, ...(words ? { end: null } : {}) });
    },
    /** What stands as said is whole: nothing more comes of it. */
    settled() {
      if (store.getState().open) this.heard(store.getState().you, false);
    },
    /** It was no word for the assistant. */
    unheard() { never("you"); before = ""; read = []; set({ you: "", open: false }); },

    /**
     * The assistant begins to work on what was said last, or tells of what it waited for.
     * @param {string} [waited] what that was
     */
    begins(waited) {
      never("end", "say", "think");
      last = { runs: false, answer: "", thoughts: "" };
      mind = { since: 0, earlier: 0, from: 0 };
      set({ over: !!waited, ...(waited ? { asked: waited } : {}), working: true, answer: "", step: null, parts: [], thinks: null, thoughts: [], thought: 0, end: null, cannot: null, captured: null });
      thinks();
    },
    /**
     * What it does now; null keeps what stood there, since the next step is about to come. It thinks while it neither does nor writes anything.
     * @param {{ label: string, at: string } | null} step
     * @param {{ content: string, status: string }[]} parts
     * @param {string} [answer] what it has written of its answer so far
     * @param {string} [thoughts] what it has thought in this turn so far
     */
    does(step, parts, answer = "", thoughts = "") {
      const was = store.getState();
      const more = thoughts !== last.thoughts;
      if (step || (answer.length > last.answer.length && !more)) thought();
      else if (more || last.runs) thinks();
      last = { runs: !!step, answer, thoughts };
      if (more) {
        const words = thoughts.slice(mind.from).trim();
        const now = store.getState().thinks;
        set({ thoughts: [...pieces, words].filter(Boolean), thinks: now && { ...now, words } });
      }
      if (step && (step.label !== was.step?.label || step.at !== was.step?.at)) { never("say"); set({ step, say: "" }); giveWay(); }
      if (parts !== was.parts) set({ parts });
    },
    /** The sentence that begins to be heard. */
    says(sentence) {
      if (!sentence) return;
      never("say");
      set({ say: sentence, written: false });
      giveWay();
    },
    /** What the assistant has written so far, while it is silent. */
    writes(text) {
      const words = bare(text);
      if (!words) return;
      never("say");
      // Cut between two words.
      set({ say: words.length > END_OF ? words.slice(words.indexOf(" ", words.length - END_OF) + 1) : words, written: true });
      giveWay();
    },
    /** Nothing more is written: the last of it stays as long as it takes to read. */
    wrote() {
      const { say, written } = store.getState();
      if (say && written) later("say", Math.min(WRITTEN_MOST_MS, Math.max(WRITTEN_LEAST_MS, wordsOf(say).length * WORD_MS)), () => set({ say: "" }));
    },
    /** Nothing is being said. */
    said() { if (store.getState().say && !store.getState().written) later("say", SAID_MS, () => set({ say: "" })); },
    /** The turn is over, with what it answered. */
    ends(answer, failed = "") {
      thought();
      set({ working: false, step: null, answer });
      giveWay();
      if (!failed) return;
      set({ end: { kind: "failed", words: failed } });
      later("end", END_MS, () => set({ end: null }));
    },
    /** The assistant cannot answer, and why; null once something was done about it. */
    cannot(why) {
      if (why) { never("you", "say", "end"); thought(); }
      set({ cannot: why, ...(why ? { working: false, step: null, you: "", say: "", end: null, answer: "" } : {}) });
    },
    /** Something keeps the assistant from answering for a while; null once it is over. */
    busy(what) { set({ busy: what }); },
    /** The screen is being recorded, or is no longer. */
    records(on) { set({ records: on }); },
    /** Something of the screen was saved. */
    captured(what) { set({ captured: what }); },
    /** The person pulled the emergency stop. */
    stopped() {
      never("say");
      thought();
      set({ cannot: null });
      before = "";
      read = [];
      const { working, parts } = store.getState();
      if (!working) { set({ say: "" }); return; }
      const words = parts.length ? `Stopped, ${done(parts)} of ${parts.length} done` : "Stopped";
      set({ working: false, step: null, say: "", you: "", open: false, answer: words, end: { kind: "stopped", words } });
      later("end", END_MS, () => set({ end: null }));
    },
    close() { never("you", "say", "end", "think"); },
  });
}

/** So many seconds, as the person reads them. */
const lasting = (/** @type {number} */ s) => (s < 60 ? `${s} s` : [`${Math.floor(s / 60)} min`, s % 60 && `${s % 60} s`].filter(Boolean).join(" "));

export { createExchange, lasting, wordsOf, READ_MS, END_MS, SAID_MS, ALONE_MS, THINK_MS };
