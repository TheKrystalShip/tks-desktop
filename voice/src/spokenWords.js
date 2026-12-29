// spokenWords.js — what the person says for four of the commands. Each has a word of the app's own until the person chooses another. The assistant reads
// them (`words` of the voice session), as whole sentences alone.

/**
 * @typedef {"mute" | "unmute" | "quiet" | "speak"} Command
 * @typedef {Partial<Record<Command, string>>} Said the person's own words, by the command; one that is not there has the app's
 */

/** @type {{ id: Command, word: string, does: string, icon: string, also?: string[] }[]} */
const COMMANDS = [
  { id: "mute", word: "Mute", does: "Stop listening to me", icon: "mic-off" },
  { id: "unmute", word: "Unmute", does: "Listen again", icon: "mic" },
  { id: "quiet", word: "Quiet", does: "Stop speaking", icon: "volume-x", also: ["Be quiet", "Quiet please"] },
  { id: "speak", word: "Speak", does: "Speak again", icon: "volume-2", also: ["You can speak", "Speak to me"] },
];

const MOST_WORDS = 3;
const ANSWERS = ["yes", "yeah", "yep", "ok", "okay", "sure", "no", "nope", "wait"];

const plain = (/** @type {string} */ text) => text.toLowerCase().replace(/[^\p{L}\p{N}\s]/gu, "").replace(/\s+/g, " ").trim();

/** What the person says for a command now. @param {Said} said @param {Command} id */
const wordFor = (said, id) => said[id] || COMMANDS.find((c) => c.id === id).word;

/**
 * What a voice session is opened with. A word of the assistant's own goes unsaid, since the assistant has more ways to say it.
 * @param {Said} said
 * @returns {Record<string, string[]>}
 */
const phrasesOf = (said) => Object.fromEntries(COMMANDS
  .filter((c) => said[c.id] || c.also)
  .map((c) => [c.id, said[c.id] ? [said[c.id]] : [c.word, ...c.also]]));

/**
 * Why a text cannot be the word for a command; null when it can.
 * @param {Command} id
 * @param {string} text
 * @param {Said} said
 * @param {{ name: string, phrases: string[] }[]} [others] what else the assistant takes for a command
 */
const problemOf = (id, text, said, others = []) => {
  const word = plain(text);
  if (!word) return "Nothing to hear in it";
  if (word.split(" ").length > MOST_WORDS) return "Three words at most";
  const same = COMMANDS.find((c) => c.id !== id && [wordFor(said, c.id), ...(said[c.id] ? [] : c.also || [])].some((w) => plain(w) === word));
  if (same) return `Already used to ${same.does.toLowerCase()}`;
  if (ANSWERS.includes(word)) return "Already an answer to a question";
  if (others.some((c) => !COMMANDS.some((mine) => mine.id === c.name) && c.phrases.some((p) => plain(p) === word))) return "Already used for something else";
  return null;
};

export { COMMANDS, phrasesOf, plain, problemOf, wordFor };
