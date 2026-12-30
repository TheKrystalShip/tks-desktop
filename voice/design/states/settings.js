// settings.js — the settings window, a sheet for each tab.
import { FOUND, ROUTED, SOME_ON, antigravity, claude, codex, codexReady, locals, notices, opencode, openrouter, remote, routed, speech, update } from "./told.js";

const on = (tab, more = {}, then = async (_s) => {}) => async (s) => { await s.told(more); await s.press(tab); await then(s); };
const model = (models, then) => on("Model", { models }, then);
/** This computer has a model, and somebody else answers. */
const elsewhere = { list: locals({ "12b": { state: "here" } }) };
const five = (/** @type {any[]} */ ...changed) => [claude({ state: "absent", standing: null, options: [], disk: 0 }), codex(), antigravity(), opencode(), openrouter()].map((one) => changed.find((c) => c.id === one.id) || one);

const P = "C:\\Users\\Marta\\";
const DOCUMENTS = { id: "d", name: "Documents", path: `${P}OneDrive\\Documents`, files: 1648, online: 96, problem: null }, DOWNLOADS = { id: "l", name: "Downloads", path: `${P}Downloads`, files: 492, online: 0, problem: null };
const index = (state, more = {}) => ({ state, files: 1904, done: 0, minutes: 4, byName: 0, unread: [], download: 0, got: 0, stops: false, problem: null, match: 55, matchAtFirst: 55, ...more });
const folders = (state, more = {}, all = [DOCUMENTS, DOWNLOADS]) => ({ files: { folders: all, near: ["Desktop", "Pictures"], index: index(state, more) } });
const UNREAD = [{ name: "budget 2019.xlsx", why: "Needs a password" }, { name: "thesis draft.pdf", why: "Damaged" }, { name: "export.csv", why: "Larger than 4 MB" }];

const wait = (id, kind, name, detail, more = {}) => ({ id, conversationId: "c", description: name, prompt: "", source: "poll", once: true, createdAt: "2026-12-30T14:00:00Z", progress: { name, kind, detail, state: "going", ...more.progress }, ...more.of });
const over = (id, kind, name, detail, at, place, because = "woke") => wait(id, kind, name, detail, { progress: { state: "over", place }, of: { endedAt: at, endedBecause: because } });

const MEMORIES = [
  { key: "vegetarian", summary: "Marta is vegetarian", always: true, source: "conversation", writtenAt: "2026-12-12T10:00:00Z", read: true },
  { key: "reports", summary: "Monthly reports go into the folder Reports, named by the month", always: true, source: "person", writtenAt: "2026-12-20T10:00:00Z", read: true },
  { key: "way-editor", summary: "To export in the photo editor, press Ctrl+Shift+E", always: true, source: "conversation", writtenAt: "2026-12-28T10:00:00Z", read: true },
  { key: "guest", summary: "Ana stays in the guest room", until: "2027-01-03", source: "conversation", writtenAt: "2026-12-29T10:00:00Z", read: true },
];

const PIECE = /** @type {const} */ ("piece");
/** @type {import("./index.js").Sheet[]} */
export const SETTINGS = [
  {
    id: "SetGeneral", page: "settings", stage: "settings", title: "Settings · The window, and General", lead: "A window of its own. What is changed holds at once, and there is nothing to save.",
    code: ["voice/src/settings/Settings.jsx", "voice/src/settings/settings.css", "voice/src/settings/useDevices.js", "src/Desktop/App/SettingsMessages.cs"],
    facts: [{ what: "The window", from: "src/Desktop/Windows/App/SettingsWindow.cs", find: "Width = (\\d+), Height = (\\d+)", is: "$1 by $2 px at first. The tabs stay at its top, and the rest scrolls" }],
    rules: ["The ways in: the menu of a right click on the bubble, the icon beside the clock, and by asking for it.", "The page shows what the app says holds, and never what was pressed.", "Start with Windows is there only where the system starts programs by itself."],
    states: [
      { name: "General", shows: "app", play: (s) => s.told() },
      { name: "The microphone is blocked", when: "With the way to the system's own settings.", shows: PIECE, takes: "part 1", mic: "denied", play: (s) => s.told() },
      { name: "No microphone is connected", shows: PIECE, takes: "part 1", mic: "missing", play: (s) => s.told() },
    ],
    says: { "voice/src/settings/Settings.jsx": ["Open Windows settings", "None is connected"] },
  },
  {
    id: "SetThis", page: "settings", stage: "settings", title: "Settings · Model: this computer", lead: "Whoever may answer is one kind of entry: who it is, where your words go, and Use or In use. The arrow opens what it reports.",
    code: ["voice/src/settings/Answers.jsx", "voice/src/settings/Models.jsx", "src/Desktop/App/Catalog.cs", "src/Desktop/App/DesktopApp.Models.cs"],
    rules: ["The one in use stands open until another is opened.", "Changing over is one press: what is missing is downloaded, and it changes when that is there.", "When a model does not start, the one before comes back, and the entry says why."],
    states: [
      { name: "This computer answers", shows: "app", play: model({ list: locals() }) },
      { name: "Another of its models is being downloaded", when: "This one answers meanwhile.", shows: PIECE, takes: "entry This computer", play: model({ list: locals({ e2b: { state: "getting", got: 2.4e9 } }), download: { parts: [], running: true, problem: null } }) },
      { name: "The download stopped", shows: PIECE, takes: "entry This computer", play: model({ list: locals({ e2b: { state: "getting", got: 2.4e9 } }), download: { parts: [], running: false, problem: "No connection" } }) },
      { name: "Changing over", shows: PIECE, takes: "entry This computer", play: model({ list: locals({ "12b": { state: "here" }, e4b: { state: "loading" } }), model: "e4b" }) },
      { name: "It did not start", shows: PIECE, takes: "entry This computer", play: model({ list: locals({ e4b: { failed: "Did not start: not enough graphics memory" } }) }) },
      { name: "A model is deleted", when: "The one in use cannot be.", shows: "menu", crop: 560, play: model({ list: locals() }, (s) => s.press("Delete")) },
      { name: "A computer without an NVIDIA card", shows: PIECE, takes: "entry This computer", play: model({ card: null, list: locals({ "12b": { state: "absent" }, e4b: { state: "absent" } }) }) },
    ],
    says: { "voice/src/settings/Answers.jsx": ["Your words and screenshots stay here", "Needs an NVIDIA card"], "src/Desktop/App/DesktopApp.Models.cs": ["id not start: "] },
  },
  {
    id: "SetOther", page: "settings", stage: "settings", title: "Settings · Model: another computer", lead: "A model that runs on another computer of yours: an address, a key where it asks for one, and Use. The voice stays on this computer.",
    code: ["voice/src/settings/Reach.jsx", "voice/src/settings/Answers.jsx", "src/Desktop/App/OtherComputer.cs"],
    rules: ["What is typed or pasted is tried by itself. There is no button for it.", "What does not fit is said in the row that has to change, and Use waits.", "The key is kept encrypted, and the page is only told that there is one."],
    states: [
      { name: "It answers", shows: "app", play: model({ ...elsewhere, remote: remote({ ...FOUND, state: "used" }) }) },
      { name: "Nothing is set up", shows: PIECE, takes: "entry Another computer", play: model({ list: locals() }, (s) => s.press("Set up Another computer")) },
      { name: "It is being looked for", shows: PIECE, takes: "entry Another computer", play: model({ remote: remote({ ...FOUND, state: "absent", asking: true, models: [], model: null }) }, (s) => s.press("Set up Another computer")) },
      { name: "It was found", shows: PIECE, takes: "entry Another computer", play: model({ remote: remote({ ...FOUND, state: "here" }) }, (s) => s.press("Another computer")) },
      { name: "Nobody is there", shows: PIECE, takes: "entry Another computer", play: model({ remote: remote({ ...FOUND, state: "absent", keyed: false, models: [], model: null, addressProblem: "Nobody answers at this address" }) }, (s) => s.press("Set up Another computer")) },
      { name: "The key is wrong", shows: PIECE, takes: "entry Another computer", play: model({ remote: remote({ ...FOUND, state: "absent", models: [], model: null, keyProblem: "This key is not accepted" }) }, (s) => s.press("Set up Another computer")) },
      { name: "Its model does not do", when: "It has to see the screen and hold enough.", shows: PIECE, takes: "entry Another computer", play: model({ remote: remote({ ...FOUND, state: "absent", model: "llama-3-8b", models: [{ id: "llama-3-8b", loaded: true }], modelProblem: "Cannot see the screen" }) }, (s) => s.press("Set up Another computer")) },
      { name: "It went away", when: "It is tried again by itself.", shows: PIECE, takes: "entry Another computer", play: model({ ...elsewhere, remote: remote({ ...FOUND, state: "used", away: true }) }) },
    ],
    says: { "src/Desktop/App/OtherComputer.cs": ["Nobody answers at this address", "This key is not accepted", "Cannot see the screen"] },
  },
  {
    id: "SetServices", page: "settings", stage: "settings", title: "Settings · Model: other companies' services", lead: "Claude Code, Codex, Antigravity, OpenCode and OpenRouter, each with the account you have there.",
    code: ["voice/src/settings/Answers.jsx", "src/Desktop/App/Catalog.cs", "src/Desktop/App/DesktopApp.Online.cs", "src/Desktop/App/Installed.cs"],
    rules: [
      "What stands under a service is what it reports, by what it is: a choice, a switch or a measure. Nothing of it is written for one of them.",
      "Its program is installed by you, from its maker. The app gets only what joins it.",
      "A list of more than twelve choices is searched. What cannot be used here stands at its end, with the reason.",
      "What your words and pictures go with is said in full once folders or notifications are switched on.",
    ],
    facts: [{ what: "Searched", from: "voice/src/settings/Answers.jsx", find: "const PLAIN = (\\d+)", is: "from more than $1 choices on" }],
    states: [
      { name: "Claude Code answers", shows: "app", play: model({ ...elsewhere, online: five(claude({ state: "used" })) }) },
      { name: "It is being joined", shows: PIECE, takes: "entry Claude Code", play: model({ online: five(claude({ state: "getting", got: 18e6, standing: null, options: [], disk: 0 })), download: { parts: [], running: true, problem: null } }) },
      { name: "You sign in", when: "In your own browser.", shows: PIECE, takes: "entry Claude Code", play: model({ online: five(claude({ state: "signing", standing: null, options: [], disk: 0 })) }) },
      { name: "It cannot answer", when: "The entry says why, as the card at the bubble does.", shows: PIECE, takes: "entry Claude Code", play: model({ ...elsewhere, online: five(claude({ state: "used", standing: { state: "spent", until: "2026-12-30T17:00:00Z", account: "Claude Max", email: "marta@example.com", used: [{ window: "PT5H", percent: 100, until: "2026-12-30T17:00:00Z" }, { window: "P7D", percent: 68, until: "2027-01-01T08:00:00Z" }] } })) }) },
      { name: "Its program is too old", shows: PIECE, takes: "entry Codex", play: model({ ...elsewhere, online: five(codex({ ...codexReady, problem: "Version 0.150.0 is too old, 0.180.0 is needed" })) }) },
      { name: "OpenRouter answers", when: "A measure and a sum of its own.", shows: PIECE, takes: "entry OpenRouter", play: model({ ...elsewhere, online: five(openrouter(routed())) }) },
      { name: "A long list of models", when: "Free ones first. Type to search.", shows: "menu", crop: 900, play: model({ ...elsewhere, online: five(openrouter(routed(ROUTED[2].name))) }, (s) => s.open("Model of OpenRouter")) },
      { name: "It is given more than screenshots", when: "With folders to search and notifications switched on.", shows: PIECE, takes: "entry Claude Code", play: on("Model", { ...folders("done"), notices: notices(SOME_ON), models: { ...elsewhere, online: five(claude({ state: "used" })) } }) },
    ],
    says: { "src/Desktop/App/Installed.cs": ["Not installed", " is too old, "] },
  },
  {
    id: "SetSpeech", page: "settings", stage: "settings", title: "Settings · Speech", lead: "How it listens and speaks, the four words you say to it, and the models that do it.",
    code: ["voice/src/settings/Settings.jsx", "voice/src/settings/Models.jsx", "voice/src/spokenWords.js", "src/Desktop/App/SpeechTuning.cs"],
    rules: ["A word of your own holds at once. One that is too like another, or is something people say all the time, is not taken.", "The speech program starts again with a new speed or number of threads, which takes a moment."],
    states: [
      { name: "Speech", shows: "app", play: on("Speech") },
      { name: "Words of your own", when: "The arrow brings the first one back.", shows: PIECE, takes: "part 3", play: on("Speech", {}, async (s) => { await s.write("Stop listening to me", "Ears off"); }) },
      { name: "A word it cannot be", shows: PIECE, takes: "part 3", play: on("Speech", {}, async (s) => { await s.write("Stop listening to me", "no"); }) },
      { name: "Another model that hears", shows: "menu", crop: 700, play: on("Speech", {}, (s) => s.press("Change: Understands what I say")) },
      { name: "It is being downloaded", shows: PIECE, takes: "part 4", play: on("Speech", { models: { hearing: speech.hearing.map((m) => (m.id === "whisper-turbo" ? { ...m, state: "getting", got: 240e6 } : m)), download: { parts: [], running: true, problem: null } } }) },
    ],
  },
  {
    id: "SetTheme", page: "settings", stage: "settings", title: "Settings · Theme", lead: "The palettes of the organization's sites. The bubble, its words and the card take the one that is chosen.",
    code: ["../tks-krystal/packages/krystal/src/components/ThemePicker.jsx", "../tks-krystal/packages/krystal/src/lib/theme.js"],
    states: [{ name: "Theme", shows: "app", play: on("Theme") }],
  },
  {
    id: "SetPrograms", page: "settings", stage: "settings", title: "Settings · Programs", lead: "What the assistant never uses, and whose notifications it may see.",
    code: ["voice/src/settings/Settings.jsx", "voice/src/settings/Notifications.jsx", "src/Desktop/Notices", "src/Desktop/Tools/OffLimits.cs"],
    rules: [
      "Every program's notifications are off at first, and only you switch them on. The assistant cannot.",
      "The list is the system's own of the installed programs. None is written into the app.",
      "Those that are on come first, then those the system knows to send some, and the rest is folded.",
      "They are kept for a day, in memory alone, and are gone when the app is closed.",
    ],
    states: [
      { name: "Some are on", shows: "app", play: on("Programs", { notices: notices(SOME_ON) }) },
      { name: "None is on", when: "As it is at first.", shows: PIECE, takes: "part 2", play: on("Programs") },
      { name: "You look for one", shows: PIECE, takes: "part 2", play: on("Programs", {}, (s) => s.write("Find a program", "st", true)) },
      { name: "Another company's model answers", when: "Where what it looks up goes.", shows: PIECE, takes: "part 2", play: on("Programs", { notices: notices(SOME_ON, { goes: "Anthropic" }) }) },
      { name: "The system shows none", shows: PIECE, takes: "part 2", play: on("Programs", { notices: notices(SOME_ON, { shown: false }) }) },
      { name: "A program is added to the ones it never uses", when: "Those that are open, or any file.", shows: "menu", crop: 420, play: on("Programs", {}, (s) => s.press("Add a program")) },
    ],
  },
  {
    id: "SetFiles", page: "settings", stage: "settings", title: "Settings · Files", lead: "The folders it searches by what is in the files. Nothing is searched until you add one.",
    code: ["voice/src/settings/Files.jsx", "src/Desktop/App/PersonFolders.cs", "src/Desktop/App/DesktopApp.Files.cs"],
    rules: [
      "Names and words are read by themselves. The rest waits for Start indexing.",
      "While everything is indexed the model of this computer is off, and the bubble says so. With somebody else answering nothing is off.",
      "A few new files are indexed by themselves.",
      "What is only in a cloud is not downloaded.",
    ],
    states: [
      { name: "Done", shows: "app", play: on("Files", folders("done", { files: 1901, byName: 239, unread: UNREAD })) },
      { name: "No folder yet", shows: PIECE, takes: "tab", play: on("Files") },
      { name: "A folder is added", shows: "menu", crop: 330, play: on("Files", {}, (s) => s.press("Add a folder")) },
      { name: "The files are read", shows: PIECE, takes: "row", play: on("Files", folders("reading", { files: 2140, done: 812 })) },
      { name: "It can be indexed", when: "With how long it takes.", shows: PIECE, takes: "row", play: on("Files", folders("waiting", { download: 310, stops: true })) },
      { name: "Somebody else answers", when: "Then it stays on meanwhile.", shows: PIECE, takes: "row", play: on("Files", folders("waiting", { files: 694, minutes: 2 })) },
      { name: "The model that finds files is downloaded", shows: PIECE, takes: "row", play: on("Files", folders("getting", { download: 310, got: 120 })) },
      { name: "It is indexing", shows: PIECE, takes: "row", play: on("Files", folders("running", { done: 1210, minutes: 2 })) },
      { name: "A few new files", shows: PIECE, takes: "row", play: on("Files", folders("few", { files: 3 })) },
      { name: "Something is wrong", shows: PIECE, takes: "row", play: on("Files", folders("waiting", { problem: "Not enough graphics memory. Close a game or a video program" })) },
      { name: "What could not be read", shows: PIECE, takes: "part 1", play: on("Files", folders("done", { files: 1901, byName: 239, unread: UNREAD }), (s) => s.open("3 files could not be read")) },
      { name: "A drive is not there", shows: PIECE, takes: "part 2", play: on("Files", folders("done", {}, [DOCUMENTS, { id: "a", name: "Archive", path: "E:\\Archive", files: 210, online: 0, problem: "E:\\Archive is not there now" }])) },
      { name: "A folder is removed", shows: "menu", crop: 480, play: on("Files", folders("done"), (s) => s.press("Remove Documents")) },
      { name: "Another model is chosen", when: "Only once something is indexed.", shows: "menu", crop: 480, play: on("Files", folders("done"), async (s) => { await s.press("Change: Model"); await s.press("BGE-M3"); }) },
    ],
    says: { "src/Desktop/App/PersonFolders.cs": ["Needs a password", "Damaged", "Larger than 4 MB", " is not there now"], "src/Desktop/App/DesktopApp.Files.cs": ["Not enough graphics memory. Close a game or a video program"] },
  },
  {
    id: "SetWaiting", page: "settings", stage: "settings", title: "Settings · Waiting", lead: "All it waits for, what ended today, and how it tells of it. The card at the bubble has the first three.",
    code: ["voice/src/settings/Waiting.jsx", "voice/src/waits.js"],
    states: [
      { name: "It waits for things", shows: "app", play: async (s) => {
        s.holds({ monitors: [
          { ...wait("1", "", "Take the bread out", ""), source: "clock", progress: undefined, nextAt: "2026-12-30T14:45:00Z" }, wait("2", "download", "Holiday photos.zip", "Edge · 1.2 of 1.9 GB", { progress: { percent: 64 }, of: { prompt: "Open the folder." } }),
          wait("3", "command", "npm run build ends", "Terminal · 4 minutes"), wait("4", "message", "Nora writes", "Discord · Nothing yet", { of: { once: false } }),
          over("5", "download", "Recipes.pdf", "Finished, in Downloads", "2026-12-30T12:58:00Z", "C:/x/Recipes.pdf"), over("6", "window", "Setup closes", "", "2026-12-30T12:10:00Z", undefined, "stopped by the person"),
        ] });
        await s.told(); await s.press("Waiting"); await s.pass(50);
      } },
      { name: "Nothing", when: "With a sentence to try.", shows: PIECE, takes: "tab", play: on("Waiting") },
    ],
  },
  {
    id: "SetMemory", page: "settings", stage: "settings", title: "Settings · Memory", lead: "What it keeps about you, with the ways it found to do things on this computer. The page is the chat's own.",
    code: ["../tks-krystal/packages/krystal-chat/src/assistant/AssistantMemory.jsx"],
    states: [
      { name: "Some entries", shows: "app", play: async (s) => { s.holds({ memories: MEMORIES, past: { on: true, conversations: 14, since: "2026-12-12T10:00:00Z" } }); await s.told(); await s.press("Memory"); await s.pass(50); } },
      { name: "Nothing yet", shows: PIECE, takes: "tab", play: async (s) => { await s.told(); await s.press("Memory"); await s.pass(50); } },
    ],
  },
  {
    id: "SetAbout", page: "settings", stage: "settings", title: "Settings · About, and updates", lead: "A newer version with one button: Check for updates, then Update, then Restart. Below it the version, the logs, and the way to start all of it again.",
    code: ["voice/src/settings/Settings.jsx", "src/Desktop/App/Updates.cs", "src/Desktop/App/DesktopApp.Updates.cs"],
    facts: [{ what: "It checks", from: "src/Desktop/App/DesktopApp.Updates.cs", find: "CheckEvery = TimeSpan.FromHours\\((\\d+)\\), CheckAgain = TimeSpan.FromMinutes\\((\\d+)\\)", is: "as the app opens, then every $1 h, and after $2 min where nobody answered" }],
    rules: [
      "Nothing is downloaded before Update is pressed.",
      "The app never restarts by itself. When it is closed instead, the update is installed as it opens the next time.",
      "Everything the new version needs is there before Restart is offered. Settings, memory and models stay.",
      "Only a version signed with our own key is taken.",
      "Nothing is said aloud and no window opens. The 1 beside About and the first line of the menu are the only signs.",
      "On Linux the part Updates is not there.",
    ],
    says: { "src/Desktop/App/Updates.cs": ["No connection", "The download was not genuine and was deleted", "It could not be installed"] },
    states: [
      { name: "Up to date", shows: "app", play: on("About") },
      { name: "A newer version is there", when: "What's new opens its page in the browser.", shows: "app", play: on("About", { update: update({ state: "available" }) }) },
      { name: "It checks", shows: PIECE, takes: "part 1", play: on("About", { update: update({ state: "checking" }) }) },
      { name: "It downloads", when: "What came stays when it is stopped.", shows: PIECE, takes: "part 1", play: on("About", { update: update({ state: "getting", got: 17e6 }) }) },
      { name: "Ready, and it waits for things", when: "They end with the app. Restart the assistant is not shown meanwhile.", shows: PIECE, takes: "tab", play: on("About", { update: update({ state: "ready", waits: 2 }) }) },
      { name: "It is starting again", shows: PIECE, takes: "tab", play: on("About", { restarting: true }) },
      { name: "No connection", when: "Only after a press.", shows: PIECE, takes: "part 1", play: on("About", { update: update({ problem: "No connection" }) }) },
      { name: "The download is not ours", when: "Nothing of it is run.", shows: PIECE, takes: "part 1", play: on("About", { update: update({ state: "available", problem: "The download was not genuine and was deleted" }) }) },
      { name: "The setup did not finish", when: "It is not tried again by itself.", shows: PIECE, takes: "part 1", play: on("About", { update: update({ state: "ready", problem: "It could not be installed" }) }) },
    ],
  },
];
