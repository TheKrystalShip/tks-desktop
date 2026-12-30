// words.js — the words on either side of the bubble.

const LIST = [{ content: "Read the train times", status: "completed" }, { content: "Compare the prices", status: "in_progress" }, { content: "Write the list", status: "pending" }];
const ASKED = "Which of these trains is best for Saturday?";
const ANSWER = "The 11:05. It is direct and costs 34 euros.";
const begins = (s, words = ASKED) => { s.exchange.heard(words, false, "anew"); s.exchange.begins(); };
/** What was heard has given way to what is done about it. */
const alone = async (s, words) => { begins(s, words); s.exchange.does({ label: "Click Saturday", at: "" }, []); await s.pass(1600); };

/** @type {import("./index.js").Sheet[]} */
export const WORDS = [
  {
    id: "WordsYours", page: "words", title: "Words · Yours, on the left", lead: "What it hears, as you say it, so a word that was heard wrong is seen at once.",
    code: ["voice/src/exchange.js", "voice/src/Sides.jsx", "voice/src/Voice.jsx"],
    facts: [
      { what: "Whole, it stands", from: "voice/src/exchange.js", find: "READ_MS = (\\d+)", is: "at least $1 ms, and until there is something on the other side" },
      { what: "Nothing came of it", from: "voice/src/exchange.js", find: "ALONE_MS = (\\d+)", is: "it goes after $1 ms" },
      { what: "As wide", from: "voice/src/sides.css", find: "max-width: (\\d+)px", is: "as $1 px, and four lines high: of a longer one the end shows" },
    ],
    rules: ["What is said while it is muted is not shown.", "Both sides can be switched off in the settings: Words beside the bubble.", "While the card is open they are gone."],
    states: [
      { name: "You are talking", when: "In italics. A word is gray until two readings in a row have it.", shows: "strip", bubble: { talking: true }, play: (s) => { s.exchange.hearing("Which of these trains"); s.exchange.hearing("Which of these trains is best for"); } },
      { name: "You have finished", when: "As it was heard in the end. It stays while it thinks.", shows: "strip", play: (s) => { begins(s); } },
      { name: "A long one", when: "The end of it.", shows: "strip", play: (s) => { begins(s, "Look at the trains on Saturday and tell me which is best, but I would rather not change, and it should not be before ten in the morning, because we have to take the children to their grandmother first, and then put it in my calendar with the price."); } },
      { name: "A word more to what it is doing", when: "Alone, without the request it belongs to.", shows: "strip", bubble: { pose: "works" }, play: async (s) => { await alone(s); s.exchange.heard("But not before ten.", false, "more"); } },
      { name: "The mouse is on them", when: "They are seen through, and a click goes to what is behind.", shows: "strip", play: async (s) => { begins(s); await s.point("side"); } },
    ],
  },
  {
    id: "WordsIts", page: "words", title: "Words · Its, on the right", lead: "One thing at a time: what it does, then what it says.",
    code: ["voice/src/exchange.js", "voice/src/Sides.jsx", "voice/src/Voice.jsx"],
    facts: [
      { what: "Thinking", from: "voice/src/exchange.js", find: "THINK_MS = (\\d+)", is: "is told after $1 ms, so a short thought shows nothing" },
      { what: "The last sentence", from: "voice/src/exchange.js", find: "SAID_MS = (\\d+)", is: "goes $1 ms after it was said" },
      { what: "Stopped, or failed", from: "voice/src/exchange.js", find: "END_MS = (\\d+)", is: "stands $1 ms" },
      { what: "Written while it is quiet", from: "voice/src/exchange.js", find: "WORD_MS = (\\d+), WRITTEN_LEAST_MS = (\\d+), WRITTEN_MOST_MS = (\\d+)", is: "$1 ms for each word, between $2 and $3" },
    ],
    rules: [
      "Of several the first of these shows: how it ended, what it says, that it thinks, the step.",
      "The step before stands between two steps, until the thought in between is a long one.",
      "The bar has the parts of its own list, and is there only where it made one.",
      "When it cannot answer, nothing stands here: the card opens by itself.",
    ],
    states: [
      { name: "A step", when: "With the window it named for it.", shows: "strip", bubble: { pose: "works" }, play: async (s) => { await alone(s); s.exchange.does({ label: "Click Reply", at: "Inbox" }, []); } },
      { name: "A step of a longer job", when: "Green is done, blue is what it does now.", shows: "strip", bubble: { pose: "works" }, play: async (s) => { await alone(s); s.exchange.does({ label: "Click Saturday", at: "Train times" }, LIST); } },
      { name: "It thinks", when: "It breathes slowly. What you said stays beside it.", shows: "strip", bubble: { pose: "works" }, play: async (s) => { begins(s); await s.pass(2000); } },
      { name: "It thinks, between two steps", shows: "strip", bubble: { pose: "works" }, play: async (s) => { await alone(s); s.exchange.does({ label: "Click Saturday", at: "" }, LIST); s.exchange.does(null, LIST); await s.pass(2000); } },
      { name: "It says something", when: "Each sentence as it is spoken.", shows: "strip", bubble: { level: 0.5 }, play: async (s) => { await alone(s); s.exchange.says(ANSWER); } },
      { name: "Something it waited for is over", when: "With a tick.", shows: "strip", bubble: { level: 0.5 }, play: (s) => { s.exchange.begins("Holiday photos.zip"); s.exchange.says("Holiday photos is downloaded. I am opening the folder."); } },
      { name: "It is quiet, and writes", when: "The end of what is written, four lines of it.", shows: "strip", play: async (s) => { await s.voice({ quiet: true }); await alone(s); s.exchange.writes(`${ANSWER} The cheapest is the 9:40 at 31 euros, but you would change in Zaragoza and wait there for 52 minutes. The 13:20 is direct too and costs 58 euros, and it arrives at a quarter past four.`); } },
      { name: "It records the screen", when: "The red dot is on the bubble as well.", shows: "strip", bubble: { records: true }, play: async (s) => { await alone(s); s.exchange.records(true); s.exchange.does({ label: "Capture", at: "" }, []); } },
      { name: "It was stopped", when: "With how much was done, where it had a list.", shows: "strip", play: async (s) => { await alone(s); s.exchange.does({ label: "Click Saturday", at: "" }, LIST); s.exchange.stopped(); } },
      { name: "It went wrong", shows: "strip", play: async (s) => { await alone(s); s.exchange.ends("", "Sorry, something went wrong with that. Please ask me again."); } },
    ],
    says: { "voice/src/Voice.jsx": ["Sorry, something went wrong with that. Please ask me again."] },
  },
  {
    id: "WordsPalettes", page: "words", title: "Words · In other palettes", lead: "The words, the card and the bubble take whatever palette is chosen in the settings. These are four of them.",
    code: ["voice/src/sides.css", "../tks-krystal/packages/krystal/theme-contract.json"],
    rules: ["Everything is drawn in the palette's tokens alone, with no colour of its own but the red of a recording."],
    states: [["Krystal Blue Light", "light"], ["Nord", "nord"], ["Gruvbox Dark", "gruvbox"], ["Windows 95", "win95"]].map(([name, theme]) => ({
      name, theme, shows: /** @type {const} */ ("strip"), bubble: { pose: "works" }, play: async (s) => { s.exchange.heard("But not before ten.", false, "anew"); s.exchange.begins(); s.exchange.does({ label: "Click Saturday", at: "Train times" }, LIST); },
    })),
  },
];
