import { BUBBLE } from "./bubble.js";
import { CARD } from "./card.js";
import { SCREEN } from "./screen.js";
import { SETTINGS } from "./settings.js";
import { START } from "./start.js";
import { WORDS } from "./words.js";

/**
 * Every sheet that shows the app as it is, in the order of the canvas.
 * @typedef {object} State one frame of a sheet
 * @property {string} name what it is called, in the words the docs use
 * @property {string} [when] when it is like that, and what a press does
 * @property {"card" | "window" | "strip" | "around" | "bubble" | "app" | "piece" | "menu" | "outline" | "setup" | "menuOf"} [shows] what is taken of the screen. At the bubble: the card alone (as without it), the whole
 *   window, the words on both sides, what stands around the bubble, or the bubble alone. Of the settings: the window, a piece of it, or as much of it as an open list needs. The last three are drawn from what the state says
 * @property {{ pose?: string, who?: string, bare?: boolean, faded?: boolean, mark?: boolean, talking?: boolean, level?: number, records?: boolean }} [bubble] how the bubble stands; `who` answers, with their picture but for `bare`
 * @property {string} [theme] the palette, the first of the app without it
 * @property {string} [takes] the piece: "tab" for all the open tab holds, "part 2" for the second of its parts, "row" for its first row, "entry Codex" for the one of that name
 * @property {number} [crop] how much of the window an open list needs, in pixels
 * @property {"denied" | "missing"} [mic] what comes of asking for the microphone
 * @property {{ area: string, room: string, opened: number, red?: boolean, opacity?: number }} [outline]
 * @property {{ title: string, sub: string, ticks?: [string, boolean][], part?: number, buttons: string[] }} [setup]
 * @property {string[]} [items] a menu's lines, "" for the line between two groups
 * @property {(stage: any) => Promise<void> | void} [play] brings the app there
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
 * @property {"settings"} [stage] the page of the app it is played on: the settings, or without it the one at the bubble
 * @property {string} title
 * @property {string} lead
 * @property {string[]} code where it is made
 * @property {Fact[]} [facts]
 * @property {string[]} [rules] what holds and cannot be seen in a frame
 * @property {Record<string, string[]>} [says] words of the frames that another program writes, by its file: they have to stand there
 * @property {number} [columns]
 * @property {State[]} states
 */
/** @type {Sheet[]} */
export const SHEETS = [...BUBBLE, ...WORDS, ...CARD, ...SETTINGS, ...START, ...SCREEN];

/** The pages that are drawn from the app, by the place on the screen. */
export const PAGES = [
  { id: "bubble", name: "Bubble" }, { id: "words", name: "Words beside it" }, { id: "card", name: "Card under it" },
  { id: "settings", name: "Settings" }, { id: "start", name: "Installing" }, { id: "screen", name: "On the screen" },
];

/** What a person would call a part of the app: where it is to be seen now, on which sheets of History it was decided, and the plan. A new one is entered here. */
export const FEATURES = [
  { name: "Talking to it", now: ["BubbleSays", "WordsYours", "WordsIts", "CardLast", "SetSpeech"], then: [49, 50], plan: "desktop-agent.md" },
  { name: "What it is doing", now: ["WordsIts", "CardWorks"], then: [51], plan: "desktop-agent.md" },
  { name: "What it thinks", now: ["WordsIts", "CardWorks", "CardLast"], then: [69] },
  { name: "Quiet, Stop and Mute", now: ["BubbleSays", "BubbleAround", "WordsIts", "SetSpeech"], then: [62] },
  { name: "Who answers", now: ["BubbleWho", "SetThis", "SetOther", "SetServices", "CardCannot"], then: [57, 58, 59, 60, 61, 65], plan: "outside-agents.md, desktop-remote-model.md" },
  { name: "Waiting for things", now: ["BubbleAround", "CardWaits", "WordsIts", "SetWaiting", "ScreenMenu"], then: [66, 67], plan: "desktop-agent-waits.md" },
  { name: "Notifications", now: ["SetPrograms", "CardWaits"], then: [68], plan: "desktop-agent-waits.md" },
  { name: "Finding files", now: ["SetFiles", "CardCannot"], then: [63], plan: "desktop-agent-improvements.md, phase 21" },
  { name: "Pictures and films of the screen", now: ["ScreenOutline", "BubbleSays", "CardLast", "WordsIts"], then: [64], plan: "desktop-agent-improvements.md, phase 30" },
  { name: "What it never uses, and what it remembers", now: ["SetPrograms", "SetMemory"], then: [54] },
  { name: "Palettes", now: ["WordsPalettes", "SetTheme"], then: [52, 53] },
  { name: "Updates", now: ["SetAbout", "ScreenMenu", "StartSetup"], then: [70], plan: "desktop-updates.md" },
  { name: "Installing and the first start", now: ["StartSetup", "StartFirst"], then: [55, 56], plan: "desktop-distribution.md" },
];

/** What is decided or drawn and not built, on the page Proposals. */
export const OPEN = [{ name: "A question as a card", text: "When it needs to know something, the choices stand in a card at the bubble. Approved on 28 December, not built: a question is said and shown on the right.", then: [52] }];
