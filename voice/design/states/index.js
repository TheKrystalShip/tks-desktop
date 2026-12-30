import { CARD } from "./card.js";

/**
 * Every sheet that shows the app as it is, in the order of the canvas.
 * @typedef {object} State one frame of a sheet
 * @property {string} name what it is called, in the words the docs use
 * @property {string} [when] when it is like that, and what a press does
 * @property {"card" | "window"} [shows] the card alone, or the whole window with the bubble
 * @property {"rest" | "works"} [bubble] how the bubble stands in the window
 * @property {(stage: any) => Promise<void> | void} play brings the app there
 *
 * @typedef {object} Fact a line of the sheet's list of what holds: read from the code, so that it is never older than it
 * @property {string} what
 * @property {string} from the file, from the repository's root
 * @property {string} find a pattern whose groups are $1, $2 of `is`
 * @property {string} is
 *
 * @typedef {object} Sheet
 * @property {string} id its file's name on the canvas
 * @property {string} page
 * @property {string} title
 * @property {string} lead
 * @property {string[]} code where it is made
 * @property {Fact[]} [facts]
 * @property {string[]} [rules] what holds and cannot be seen in a frame
 * @property {Record<string, string[]>} [says] words of the frames that another program writes, by its file: they have to stand there
 * @property {State[]} states
 */
/** @type {Sheet[]} */
export const SHEETS = [...CARD];
export const PAGES = [{ id: "card", name: "Card under the bubble" }];
