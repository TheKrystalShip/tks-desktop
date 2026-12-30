// told.js — what the app tells its settings (`src/settings/appSettings.js` says what each part is). A state names only what differs from this.

const GB = 1e9;
const model = (id, name, bytes, state, more = {}) => ({ id, name, bytes, state, got: 0, recommended: false, unfit: null, failed: null, own: false, ...more });

/** The models of this computer, as they stand where the 12B answers. `more` is by their ids. */
export const locals = (/** @type {Record<string, any>} */ more = {}) => [
  model("12b", "Gemma 4 12B", 7.6 * GB, "used", { recommended: true }), model("e4b", "Gemma 4 E4B", 6.2 * GB, "here"), model("e2b", "Gemma 4 E2B", 4.4 * GB, "absent"),
  model("26b", "Gemma 4 26B", 16.1 * GB, "absent", { unfit: "Needs 15 GB of free memory" }),
].map((m) => ({ ...m, ...more[m.id] }));

const HEARING = [model("whisper-small", "Whisper small", 488e6, "used", { recommended: true }), model("whisper-base", "Whisper base", 148e6, "absent"), model("whisper-turbo", "Whisper large turbo", 574e6, "absent")];
const TURN = [model("smart-turn", "Smart Turn 3.2", 32e6, "used", { recommended: true }), model("none", "None, the pause alone", 0, "here")];
const FINDING = [model("gemma", "EmbeddingGemma 2", 310e6, "used", { recommended: true }), model("qwen-small", "Qwen3 Embedding 0.6B", 639e6, "absent"), model("bge-m3", "BGE-M3", 635e6, "absent"), model("qwen", "Qwen3 Embedding 4B", 2.5 * GB, "absent")];
export const speech = { hearing: HEARING, turn: TURN, finding: FINDING };

/** Another company's service. Its colour is what the program everybody can download shows of it. */
const service = (id, name, goes, colour, more = {}) => ({
  id, name, goes, bytes: 0, state: "here", got: 0, failed: null, standing: null, options: [], disk: 0, problem: null, installed: true, page: true, look: { colour, width: 0, height: 0 }, ...more,
});
const missing = { state: "missing", problem: "Not installed", installed: false };
const option = (id, name, category, value, choices) => ({ id, name, category, value, choices: choices?.map((c) => (typeof c === "string" ? { id: c, name: c } : c)) ?? null });
const used = (five, week) => [{ window: "PT5H", percent: five, until: "2026-12-30T17:10:00Z" }, { window: "P7D", percent: week, until: "2027-01-01T08:00:00Z" }];

export const claude = (more = {}) => service("claude-code", "Claude Code", "Anthropic", [215, 119, 87], {
  bytes: 46.2e6, disk: 125e6, standing: { state: "ready", until: null, account: "Claude Max", email: "marta@example.com", used: used(13, 68) },
  options: [option("model", "Model", "model", "Sonnet 5.6", ["Sonnet 5.6", "Opus 5.6"]), option("effort", "Effort", "thought_level", "Medium", ["Low", "Medium", "High"])], ...more,
});
export const codex = (more = {}) => service("codex", "Codex", "OpenAI", [124, 108, 246], { ...missing, ...more });
export const antigravity = (more = {}) => service("antigravity", "Antigravity", "Google", [49, 134, 255], { ...missing, ...more });
export const opencode = (more = {}) => service("opencode", "OpenCode", "OpenCode and the model's maker", [75, 75, 75], { ...missing, page: false, ...more });
export const openrouter = (more = {}) => service("openrouter", "OpenRouter", "OpenRouter and the model's maker", [200, 255, 0], more);
export const codexReady = { state: "used", problem: null, installed: true, disk: 103e6, standing: { state: "ready", until: null, account: null, email: "marta@example.com", used: used(24, 40) },
  options: [option("model", "Model", "model", "GPT-6", ["GPT-6"]), option("effort", "Reasoning effort", "thought_level", "Medium", ["Low", "Medium", "High"]), option("speed", "Speed", "speed", "Standard", ["Standard", "Fast"])] };

const free = { priceIn: 0, priceOut: 0 };
/** A list that is long enough to be searched. */
export const ROUTED = [
  ["Particle AI: Particle 1", free], ["Google: Gemma 4 31B", free], ["Anthropic: Claude Sonnet 5.6", { priceIn: 3, priceOut: 15 }], ["Anthropic: Claude Haiku 5.5", { priceIn: 1, priceOut: 5 }], ["OpenAI: GPT-6", { priceIn: 2.5, priceOut: 12 }],
  ["Google: Gemini 3.8 Flash", { priceIn: 0.3, priceOut: 2.5 }], ["Z.AI: GLM 5.3", { priceIn: 0.6, priceOut: 2.2 }], ["MoonshotAI: Kimi K3.2", { priceIn: 0.55, priceOut: 2.5 }], ["Qwen: Qwen4 Max", { priceIn: 1.2, priceOut: 6 }],
  ["MiniMax: MiniMax M3.1", { priceIn: 0.3, priceOut: 1.2 }], ["Mistral: Mistral Large 4", { priceIn: 2, priceOut: 6 }], ["DeepSeek: DeepSeek V4.1", { priceIn: 0.27, priceOut: 1.1, unfit: "blind" }], ["Meta: Llama 4 Scout", { priceIn: 0.08, priceOut: 0.3, unfit: "no-tools" }],
  ["OpenAI: GPT-6 (batch)", { priceIn: 1.25, priceOut: 6, unfit: "later" }],
].map(([name, more]) => ({ id: name, name, ...more }));
export const routed = (model_ = ROUTED[0].name, more = {}) => ({
  state: "used", options: [option("model", "Model", "model", model_, ROUTED), option("effort", "Effort", "thought_level", "Medium", ["Low", "Medium", "High"])],
  standing: { state: "ready", until: null, account: null, email: null, used: [{ window: "P1D", what: "free-requests", percent: 24, count: 12, most: 50, until: "2026-12-31T00:00:00Z" }], credits: 0 }, ...more,
});

const REMOTE = { address: "", host: "", keyed: false, state: "absent", model: null, models: [], asking: false, plain: false, addressProblem: null, keyProblem: null, modelProblem: null, away: false, failed: null, chosen: false };
export const remote = (more = {}) => ({ ...REMOTE, ...more });
/** One that was found and can answer. */
export const FOUND = { address: "http://192.168.1.20:8080", host: "192.168.1.20", keyed: true, plain: true, model: "gemma-4-12b", models: [{ id: "gemma-4-12b", loaded: true }] };

const CARD = { name: "NVIDIA GeForce RTX 3080 Ti", gigabytes: 12, problem: null };
export const models = (more = {}) => ({
  first: false, card: CARD, folder: "D:\\TKS Assistant models", free: 812 * GB, needed: 0, model: "12b", list: locals(), ...speech,
  online: [claude({ state: "absent", standing: null, options: [], disk: 0 }), codex(), antigravity(), opencode(), openrouter()], remote: remote(), download: { parts: [], running: false, problem: null }, ...more,
});

const program = (name, more = {}) => ({ id: name, name, on: false, sends: false, kept: 0, last: null, ...more });
/** The installed programs, as the system lists them. */
export const notices = (/** @type {Record<string, any>} */ on = {}, more = {}) => ({
  shown: true, goes: null, ...more,
  programs: [
    ...["Discord", "Mail", "Phone Link", "OneDrive"].map((name) => program(name, { sends: true })), ...["7-Zip", "Blender", "Calculator", "Firefox", "Notepad", "Steam"].map((name) => program(name)),
  ].map((p) => ({ ...p, ...on[p.name] })),
});
export const SOME_ON = { Discord: { on: true, kept: 9, last: "2026-12-30T13:32:00Z" }, Mail: { on: true, kept: 3, last: "2026-12-30T13:05:00Z" } };

/** All of it. */
/** How the app stands to its newest version. */
export const update = (more = {}) => ({ state: "current", version: "0.49.0", bytes: 40e6, got: 0, checked: "2026-12-30T14:05:00Z", problem: null, waits: 0, alone: true, ...more });

export const settings = (/** @type {any} */ more = {}) => ({
  kind: "settings", version: "VERSION", model: "Gemma 4 12B", monitors: [{ number: 1, width: 3840, height: 2160 }, { number: 2, width: 1920, height: 1080 }], monitor: 1, system: "Windows", startsAtSignIn: true, terminals: true,
  programs: [{ name: "KeePassXC", program: "keepassxc" }], open: [{ name: "Blender", program: "blender" }, { name: "Discord", program: "discord" }], speech: { keepMemory: false, threads: 2, rate: 115 }, restarting: false,
  files: { folders: [], near: ["Documents", "Downloads", "Desktop", "Pictures"], index: null }, notices: notices(), update: update(), ...more, models: models(more.models),
});
