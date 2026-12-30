// bubble.js — the bubble: what it says without words, who sits in it, and what stands around it.

const works = (s) => { s.exchange.heard("Which train is best?", false, "anew"); s.exchange.begins(); };
const waiting = (more = {}) => ({ id: `w${Math.random()}`, conversationId: "c", description: "x", prompt: "", source: "poll", once: true, createdAt: "2026-12-30T14:00:00Z", progress: { name: "x", kind: "file", detail: "Nothing yet", state: "going" }, ...more });
const WHO = [["claude-code", "Claude Code"], ["codex", "Codex"], ["antigravity", "Antigravity"], ["opencode", "OpenCode"], ["openrouter", "OpenRouter"]];
const POSES = [["Rests", {}], ["Hears", { talking: true }], ["Talks", { level: 0.5 }], ["Works", {}], ["Sleeps", { faded: true }]];

/** @type {import("./index.js").Sheet[]} */
export const BUBBLE = [
  {
    id: "BubbleSays", page: "bubble", title: "Bubble · What it says without words", lead: "It stands at the top of the monitor, in the middle, the whole time. Its colour is the accent of the palette while a model of yours answers.",
    code: ["src/Desktop/App/VoiceStanding.cs", "src/Desktop/Bubble/BubblePainter.cs", "src/Desktop/Bubble/BubbleThread.cs", "../tks-krystal/packages/krystal-chat/src/chat/speakingPresence.js"],
    facts: [
      { what: "Its box", from: "voice/src/sides.css", find: "its box is ([\\d.]+) px square", is: "$1 px square, from the top edge" },
      { what: "Muted", from: "../tks-krystal/packages/krystal-chat/src/chat/speakingPresence.js", find: "const MUTED_OPACITY = ([\\d.]+)", is: "$1 of its opacity" },
    ],
    rules: [
      "A click on it closes the microphone or opens it. A right click opens the menu. Every other click goes through it.",
      "It is in no screenshot, and leaves for a moment as Esc Esc is pressed.",
      "It is changed in the reference first, and then here: the site's and this one are the same to the pixel.",
    ],
    columns: 5,
    states: [
      { name: "It listens", when: "Breathing.", shows: "bubble", bubble: {} },
      { name: "You talk", when: "It draws back a little.", shows: "bubble", bubble: { talking: true } },
      { name: "It talks", when: "It moves with the voice.", shows: "bubble", bubble: { level: 0.5 } },
      { name: "Muted", when: "By a click, or by saying Mute.", shows: "bubble", bubble: { faded: true, mark: true } },
      { name: "It does not hear", when: "The models are loading, or it lost its session.", shows: "bubble", bubble: { faded: true } },
      { name: "It records the screen", when: "A red dot, in every pose.", shows: "bubble", bubble: { records: true } },
    ],
  },
  {
    id: "BubbleWho", page: "bubble", title: "Bubble · Who answers", lead: "While another company's service answers, the bubble has its colour. Where there is a picture of it, that sits in the middle and does what the assistant does.",
    code: ["src/Desktop/App/Catalog.cs", "src/Desktop/Bubble/Avatar.cs", "src/Desktop/App/DesktopApp.Online.cs"],
    rules: [
      "The pictures are files beside the app, a text file for each service, and are not in the program that everybody can download: there it is the colour alone.",
      "This computer and another one of yours have the plain bubble in the palette's accent.",
      "Muted, the crossed microphone takes the picture's place.",
    ],
    columns: 5,
    states: WHO.flatMap(([who, name]) => POSES.map(([pose, more], i) => ({ name: i ? pose : `${name}: rests`, shows: /** @type {const} */ ("bubble"), bubble: { who, pose: pose.toLowerCase(), ...more } })))
      .concat(WHO.map(([who, name]) => ({ name: `${name}, as downloaded`, shows: /** @type {const} */ ("bubble"), bubble: { who, bare: true } }))),
  },
  {
    id: "BubbleAround", page: "bubble", title: "Bubble · What stands around it", lead: "A number or a tick at its upper left, and two small buttons at its foot.",
    code: ["voice/src/Sides.jsx", "voice/src/sides.css", "voice/src/waits.css"],
    rules: ["The two at the foot are there while the bubble or the card is pointed at. The crossed speaker stays for as long as it is quiet.", "The stop does what Esc Esc does."],
    columns: 5,
    states: [
      { name: "It waits for things", when: "How many.", shows: "around", play: (s) => { s.waitsFor([waiting(), waiting(), waiting()]); } },
      { name: "Something ended", when: "While you were away, until you point at it.", shows: "around", play: (s) => { const one = waiting(); s.waitsFor([one]); s.waitsFor([{ ...one, endedAt: "2026-12-30T14:12:00Z", endedBecause: "woke", progress: { ...one.progress, state: "over" } }]); s.waits.away(true); } },
      { name: "Pointed at, at rest", when: "The speaker: a press takes the voice away.", shows: "around", play: (s) => s.point("bubble") },
      { name: "Pointed at, at work", when: "And the stop.", shows: "around", play: async (s) => { works(s); await s.point("bubble"); } },
      { name: "The mouse is on the stop", shows: "around", play: async (s) => { works(s); await s.point("stop"); } },
      { name: "Quiet", when: "It writes, and says nothing.", shows: "around", play: (s) => s.voice({ quiet: true }) },
      { name: "Quiet, and it waits", shows: "around", play: async (s) => { s.waitsFor([waiting()]); await s.voice({ quiet: true }); } },
    ],
  },
];
