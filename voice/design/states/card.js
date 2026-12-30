// card.js — the card below the bubble, in every form it takes.

const ASKED = "Which of these trains is best for Saturday?";
const ANSWER = "The 11:05. It is direct and costs 34 euros. The cheapest is only 3 euros less, and you would change in Zaragoza.";
const FIRST = "They ask which train is best for Saturday. The page shows Friday, so the date has to change first.";
const SECOND = "Now it shows Saturday, with six trains. The cheapest is the 9:40 at 31 euros, with a change in Zaragoza and 52 minutes to wait there. The 11:05 is direct, takes 2 hours 40 and costs 34 euros. The 13:20 is direct too, but costs 58.\n\nThey said best and not cheapest. Three euros more for a direct train that arrives an hour and a half sooner is worth it. I should say what the cheapest one is as well, so they can choose it.\n\nIs there a seat left on the 11:05? The row says 14 left, so yes.";
const LIST = [{ content: "Read the train times", status: "completed" }, { content: "Compare the prices", status: "in_progress" }, { content: "Write the list", status: "pending" }];

const asks = (s, words = ASKED) => { s.exchange.heard(words, false, "anew"); s.exchange.begins(); };
const answers = (s, words = ANSWER, asked = ASKED) => { asks(s, asked); s.exchange.ends(words); };

let made = 0;
/** Something that is waited for, as the harness tells it. */
const wait = (kind, name, detail, more = {}) => {
  const { percent, state = "going", place, prompt = "", ...rest } = more;
  made += 1;
  return { id: `w${made}`, conversationId: "c", description: name, prompt, source: "poll", once: true, createdAt: new Date(Date.UTC(2026, 11, 30, 14, 0, made % 60)).toISOString(), progress: { name, kind, detail, state, percent, place }, ...rest };
};
const over = (kind, name, detail, more = {}) => wait(kind, name, detail, { state: "over", endedAt: "2026-12-30T14:12:00Z", endedBecause: "woke", ...more });
const at = (name, nextAt) => ({ ...wait("", name, ""), source: "clock", progress: undefined, nextAt });

const PHOTOS = () => wait("download", "Holiday photos.zip", "Edge · 1.2 of 1.9 GB", { percent: 64, prompt: "Open the folder." });
const BUILD = () => wait("command", "npm run build ends", "Terminal · 4 minutes");
const BREAD = () => at("Take the bread out", "2026-12-30T14:45:00Z");
const only = (...all) => async (s) => { s.waitsFor(all.map((one) => one())); await s.point("bubble"); };
/** It was waited for a moment ago, and ended while nobody was there. */
const away = async (s, ...ended) => {
  s.waitsFor(ended.map((one) => ({ ...one, endedAt: undefined, endedBecause: undefined })));
  s.waitsFor(ended);
  s.waits.away(true);
  await s.point("bubble");
};

/** @type {import("./index.js").Sheet[]} */
export const CARD = [
  {
    id: "CardPlace", page: "card", title: "Card · Where it stands, and when", lead: "One card, below the bubble, for as long as the mouse is there. Whatever it shows, it is this card.",
    code: ["voice/src/Sides.jsx", "voice/src/sides.css", "voice/src/exchange.js"],
    facts: [
      { what: "It closes", from: "voice/src/Sides.jsx", find: "CLOSING_MS = (\\d+)", is: "$1 ms after the mouse has left both the bubble and the card" },
      { what: "Its width", from: "voice/src/sides.css", find: "\\.exchange \\{[^}]*?width: (\\d+)px", is: "$1 px" },
      { what: "Its top", from: "voice/src/sides.css", find: "\\.exchange \\{[^}]*?top: (\\d+)px", is: "$1 px below the top of the window, which is the top of the monitor" },
      { what: "The window", from: "src/Desktop/Windows/App/PageWindow.cs", find: "Width = (\\d+), Height = (\\d+)", is: "$1 by $2 px. What does not fit is cut off" },
      { what: "The answer", from: "voice/src/sides.css", find: "\\.exchange__answer \\{\\s*max-height: (\\d+)px", is: "at most $1 px high. Copy takes all of it" },
      { what: "Waits", from: "voice/src/waits.js", find: "const MOST = (\\d+)", is: "at most $1 rows, and as many of them as fit" },
    ],
    rules: [
      "It never opens by itself, but for one case: the assistant cannot answer.",
      "Of several things the first of these shows: it cannot answer, it is busy, what ended while you were away, the last exchange.",
      "What is waited for stands below the last exchange or below what ended.",
      "No wheel reaches it, and it is in no screenshot.",
      "While it is open, the words on either side of the bubble are gone.",
    ],
    states: [
      { name: "The bubble is pointed at", shows: "window", bubble: "rest", play: async (s) => { answers(s); s.waitsFor([BUILD()]); await s.point("bubble"); } },
    ],
  },
  {
    id: "CardWorks", page: "card", title: "Card · While it works", lead: "What was asked, what is being done about it, and how to stop it.",
    code: ["voice/src/Sides.jsx", "voice/src/Thoughts.jsx", "voice/src/exchange.js"],
    facts: [
      { what: "A thought", from: "voice/src/exchange.js", find: "THINK_MS = (\\d+)", is: "takes the place of the last step as soon as there is a word of it, or after $1 ms" },
      { what: "Its last lines", from: "voice/src/thoughts.css", find: "\\.thoughts__live \\{[^}]*?max-height: (\\d+)px", is: "$1 px of them, five lines" },
    ],
    states: [
      { name: "One step", when: "The step that runs, or the last one.", play: async (s) => { asks(s); s.exchange.does({ label: "Opening the train times", at: "" }, []); await s.point("bubble"); } },
      { name: "It thinks", when: "The last lines, as they are written.", play: async (s) => { asks(s); await s.point("bubble"); s.exchange.does(null, [], "", SECOND.slice(0, 236)); await s.pass(12_000); } },
      { name: "It thinks, and keeps it to itself", when: "A service that sends no thoughts, such as Codex.", play: async (s) => { asks(s); await s.point("bubble"); await s.pass(8000); } },
      { name: "A job of several parts", when: "The assistant's own list. There is none without one.", play: async (s) => { asks(s, "Put the three cheapest trains in a list for me"); s.exchange.does({ label: "Click Saturday", at: "" }, LIST); await s.point("bubble"); } },
      { name: "A job of several parts, and it thinks", play: async (s) => { asks(s, "Put the three cheapest trains in a list for me"); s.exchange.does({ label: "Click Saturday", at: "" }, LIST); s.exchange.does(null, LIST); await s.point("bubble"); s.exchange.does(null, LIST, "", "Two trains cost 34 euros. The direct one goes first, since it is"); await s.pass(5000); } },
      { name: "It answers", when: "No step ran, and the answer is on its way.", play: async (s) => { asks(s); s.exchange.does(null, [], "The 11:05."); await s.point("bubble"); } },
    ],
  },
  {
    id: "CardLast", page: "card", title: "Card · The last exchange", lead: "What was asked last and what came of it, until the next request.",
    code: ["voice/src/Sides.jsx", "voice/src/Thoughts.jsx", "src/Desktop/App/VoiceMessages.cs"],
    facts: [
      { what: "Opened thoughts", from: "voice/src/thoughts.css", find: "\\.thoughts__all \\{[^}]*?max-height: (\\d+)px", is: "$1 px high, and the two arrows move them" },
      { what: "A picture", from: "voice/src/sides.css", find: "\\.exchange__still \\{[^}]*?height: (\\d+)px", is: "$1 px high" },
      { what: "A picture above waits", from: "voice/src/sides.css", find: "\\.exchange__still--small \\{ height: (\\d+)px", is: "$1 px high" },
    ],
    states: [
      { name: "An answer", when: "Copy says Copied once it was pressed.", play: async (s) => { answers(s); await s.point("bubble"); } },
      { name: "A long answer", when: "The start of it. Copy has the rest.", play: async (s) => { answers(s, `${ANSWER}\n\nThe others on Saturday:\n\n- 7:15, one change, 33 euros\n- 9:40, one change, 31 euros\n- 13:20, direct, 58 euros\n- 15:50, one change, 36 euros\n- 18:30, direct, 61 euros\n- 20:10, one change, 35 euros`); await s.point("bubble"); } },
      { name: "It thought first", when: "A press on the line opens the thoughts. No line where none were sent.", play: async (s) => { asks(s); s.exchange.does(null, [], "", FIRST); await s.pass(21_000); s.exchange.ends(ANSWER); await s.point("bubble"); } },
      { name: "Its thoughts, opened", when: "In place of the answer. Copy takes the thoughts. What is waited for steps aside.", play: async (s) => {
        asks(s); s.exchange.does(null, [], "", FIRST); await s.pass(6000);
        s.exchange.does({ label: "Click Saturday", at: "" }, [], "", FIRST); s.exchange.does(null, [], "", FIRST); s.exchange.does(null, [], "", FIRST + SECOND);
        await s.pass(15_000); s.exchange.ends(ANSWER); await s.point("bubble"); await s.press("Thought for");
      } },
      { name: "It was stopped", when: "With Esc Esc, or the stop at the bubble. What it thought by then is still there.", play: async (s) => { asks(s, "Put the three cheapest trains in a list for me"); s.exchange.does(null, LIST, "", "The list goes into a new note."); await s.pass(9000); s.exchange.stopped(); await s.point("bubble"); } },
      { name: "It took a picture", when: "A press on the picture opens it.", play: async (s) => { asks(s, "Take a picture of this table"); s.exchange.captured({ name: "Train times.png", still: "still:table", detail: "41 KB", plays: false }); s.exchange.ends("Done, it is in your Pictures."); await s.point("bubble"); } },
      { name: "It took a video or a GIF", when: "A press plays it.", play: async (s) => { asks(s, "Record this for ten seconds"); s.exchange.captured({ name: "Kitchen tour.mp4", still: "still:film", detail: "10 s, 3.4 MB", plays: true }); s.exchange.ends("Done, it is in your Videos."); await s.point("bubble"); } },
    ],
  },
  {
    id: "CardWaits", page: "card", title: "Card · What it waits for", lead: "A row for each thing: what it is, how it stands, and what follows once it is over.",
    code: ["voice/src/Waits.jsx", "voice/src/waits.js", "src/Desktop/Waiting", "src/Desktop/Notices/Messages.cs"],
    rules: [
      "The soonest first: times by when they come, then what is furthest along.",
      "What follows stands in a row only where something was asked for in advance.",
      "The cross ends the waiting. It ends a download only where the app itself is getting something.",
      "A bar stands only where the end is known.",
    ],
    says: {
      "src/Desktop/Waiting/UnderWay.cs": [" so far", "Finished, in ", "Ready to play", "Cancelled, or it failed"],
      "src/Desktop/Waiting/Happenings.cs": [" ends", " opens", "Not open yet", "wants you", "Nothing yet", "The call ends", "Going on", "You are back", "Away now", " left"],
      "src/Desktop/Waiting/Happenings.Devices.cs": ["A USB drive was plugged in", "None plugged in", "Battery at ", "Charging", "The internet is back", "Not connected"],
      "src/Desktop/Notices/Messages.cs": [" writes", " · Nothing yet"],
    },
    states: [
      { name: "Under the last exchange", play: async (s) => { answers(s, "I will tell you when it is finished, and open the folder.", "When these photos are downloaded, open the folder"); s.waitsFor([PHOTOS(), BREAD()]); await s.point("bubble"); } },
      { name: "Below a picture", when: "The picture is smaller, and as many rows stand as fit. All has the rest.", play: async (s) => { asks(s, "Take a picture of this table"); s.exchange.does(null, [], "", "The table is the part of the page they mean."); await s.pass(4000); s.exchange.captured({ name: "Train times.png", still: "still:table", detail: "41 KB", plays: false }); s.exchange.ends("Done, it is in your Pictures."); s.waitsFor([BREAD(), PHOTOS(), BUILD()]); await s.point("bubble"); } },
      { name: "More than fit", when: "All opens the page Waiting of the settings.", play: only(BREAD, PHOTOS, BUILD, () => wait("person", "You are back", "Away now")) },
      { name: "The mouse is on a cross", when: "It says what a press ends.", play: async (s) => { s.waitsFor([BREAD(), PHOTOS(), BUILD()]); await s.point("card", 1); } },
      { name: "The cross was pressed", when: "Undo is there until the card is left.", play: async (s) => {
        const all = [BREAD(), PHOTOS(), BUILD()];
        s.waitsFor(all); await s.point("card"); await s.press("Stop waiting for Holiday");
        s.waitsFor(all.map((one) => (one.description.startsWith("Holiday") ? { ...one, endedAt: "2026-12-30T14:20:00Z", endedBecause: "stopped by the person" } : one))); await s.point("card");
      } },
      { name: "What the app gets itself", when: "Its cross stops the download.", play: async (s) => { s.waits.gets([{ id: "g", name: "Gemma 4 12B", how: "4.1 of 8.0 GB", percent: 51 }]); await s.point("card", 0); } },
      { name: "While you were away", when: "It takes the place of the last exchange until it was looked at. The bubble has a green tick meanwhile.", play: (s) => away(s, over("download", "Holiday photos.zip", "Finished, in Downloads", { place: "C:/x/Holiday photos.zip" }), over("game", "Harbour Lights", "Ready to play", { place: "steam:1" }), over("drive", "A USB drive was plugged in", "PHOTOS", { place: "E:/" })) },
      { name: "It went another way", when: "It failed, or did not come in the time it waited.", play: (s) => away(s, over("download", "Notes.pdf", "Cancelled, or it failed", { state: "lost" }), over("command", "npm run build ends", "", { endedBecause: "expired" })) },
      { name: "Downloads and games", play: only(() => wait("download", "Kitchen.mp4", "Firefox · 340 MB so far"), PHOTOS, () => wait("game", "Harbour Lights", "Steam · 18.4 of 29.6 GB", { percent: 62 })) },
      { name: "Programs and windows", play: only(() => wait("program", "Blender ends", "Blender · 12 minutes"), () => wait("window", "Report opens", "Not open yet"), () => wait("attention", "A window wants you", "Nothing yet")) },
      { name: "What plays, calls and you", play: only(() => wait("playing", "Kitchen tour ends", "Firefox · 12 minutes left", { percent: 40, prompt: "Turn the music on." }), () => wait("call", "The call ends", "Discord · Going on"), () => wait("person", "You are back", "Away now", { prompt: "Remind me to call Ana." })) },
      { name: "Messages and files", when: "Each time, where that was asked for, with how often it came.", play: only(() => wait("message", "Nora writes", "Discord · Nothing yet"), () => wait("message", "New in Mail", "Mail · Nothing yet", { once: false, runs: [{ outcome: "woke" }, { outcome: "woke" }] }), () => wait("file", "New files in Scans", "Nothing yet", { prompt: "Open it." })) },
      { name: "Devices", play: only(() => wait("drive", "A USB drive", "None plugged in"), () => wait("battery", "Battery at 80%", "Charging · 54%", { percent: 54 }), () => wait("internet", "The internet is back", "Not connected")) },
      { name: "Printing, and what stands still", when: "A printer out of paper, or a download with nothing more of it for minutes.", play: only(() => wait("headset", "A headset", "None plugged in"), () => wait("printing", "Printing ends", "2 documents left · Out of paper", { state: "still" }), () => wait("download", "Kitchen.mp4", "Edge · 1.2 of 1.9 GB", { state: "still", percent: 63 })) },
    ],
  },
  {
    id: "CardCannot", page: "card", title: "Card · When it cannot answer", lead: "Why, and what can be done about it. It comes by itself after a request that failed, and stays until something was done.",
    code: ["src/Desktop/App/Outside.cs", "src/Desktop/App/DesktopApp.Online.cs", "src/Desktop/App/VoiceMessages.cs", "voice/src/Sides.jsx"],
    rules: ["It never changes to another model by itself.", "The last button goes back to the model of this computer, or opens the settings where there is none."],
    says: {
      "src/Desktop/App/Outside.cs": ["is not signed in", "Sign in", "has nothing left to use", " until ", "Another model", "is overloaded", "is not installed", "Install", "cannot be reached", "Settings", "No free requests left", "Use "],
      "src/Desktop/App/DesktopApp.Files.cs": ["Indexing your files, about "],
      "src/Desktop/App/VoiceMessages.cs": ["Stop indexing"],
    },
    states: [
      ["Nobody is signed in", "Claude Code is not signed in", ["signIn", "Sign in"], ["local", "Use Gemma 4 12B"]],
      ["Nothing left to use", "Claude Code has nothing left to use until 18:00", ["models", "Another model"], ["local", "Use Gemma 4 12B"]],
      ["No free requests left", "No free requests left until Thursday 01:00", ["models", "Another model"], ["local", "Use Gemma 4 12B"]],
      ["The model has too much to do", "Sonnet is overloaded", ["models", "Another model"], ["local", "Use Gemma 4 12B"]],
      ["Its program is not there", "Codex is not installed", ["install", "Install"], ["local", "Use Gemma 4 12B"]],
      ["The other computer is off, and there is no model here", "192.168.1.20 cannot be reached", ["models", "Settings"]],
    ].map(([name, words, ...acts]) => ({ name: /** @type {string} */ (name), play: async (s) => { asks(s); s.exchange.cannot({ words, acts: acts.map(([id, label]) => ({ id, label })) }); } }))
      .concat([{ name: "It is busy", when: "Only while the bubble is pointed at.", play: async (s) => { s.exchange.busy({ words: "Indexing your files, about 6 min left", acts: [{ id: "stopIndexing", label: "Stop indexing" }] }); await s.point("bubble"); } }]),
  },
];
