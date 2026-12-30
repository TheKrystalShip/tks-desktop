import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { choices, choose, followChoices, withPause } from "../src/choices.js";
import { createAppSettings } from "../src/settings/appSettings.js";
import { Settings } from "../src/settings/Settings.jsx";

let refused = null;
vi.mock("@thekrystalship/krystal-chat", async (original) => ({
  ...(await original()),
  openMicrophone: (_pcm, meter) => { if (refused) return Promise.reject(refused); meter(() => 0.5); return Promise.resolve(() => {}); },
}));

const model = (id, name, state, more = {}) => ({ id, name, bytes: 6.2e9, state, got: 0, recommended: false, unfit: null, failed: null, ...more });
const MODELS = {
  first: false, model: "a", card: { name: "RTX 3060", gigabytes: 12, problem: null }, folder: "D:\\models", free: 9e10, needed: 0,
  list: [model("a", "Alpha", "used", { recommended: true }), model("b", "Beta", "here"), model("c", "Gamma", "absent"), model("d", "Delta", "absent", { unfit: "Needs 24 GB of graphics memory" })],
  hearing: [model("small", "Whisper small", "used", { bytes: 4.88e8, recommended: true }), model("base", "Whisper base", "absent", { bytes: 1.48e8 })],
  turn: [model("smart", "Smart Turn", "used", { bytes: 3.2e7, recommended: true }), model("none", "None, the pause alone", "here", { bytes: 0 })],
  online: [{
    id: "claude-code", name: "Claude Code", goes: "Anthropic", bytes: 2.54e8, state: "absent", got: 0, failed: null, standing: null, options: [], disk: 0, problem: null, installed: true,
    look: { colour: [215, 119, 87], ink: [255, 244, 236], rows: ["##.#", "####"], width: 2, height: 3 },
  }],
  remote: { address: "", host: "", keyed: false, state: "absent", model: null, models: [], asking: false, plain: false, addressProblem: null, keyProblem: null, modelProblem: null, away: false, failed: null, chosen: false },
  download: { parts: [], running: false, problem: null },
  finding: [model("gemma2", "EmbeddingGemma 2", "used", { bytes: 3.1e8, recommended: true }), model("qwen", "Qwen3 Embedding", "absent", { bytes: 6.4e8 })],
};
const INDEX = { state: "done", files: 1901, done: 0, minutes: 0, byName: 239, unread: [], download: 0, got: 0, stops: false, problem: null, match: 72, matchAtFirst: 72 };
const FILES = {
  folders: [{ id: "dir-1", name: "Documents", path: "C:\\Users\\M\\Documents", files: 1648, online: 96, problem: null }], near: ["Downloads", "Pictures"], index: INDEX,
};
const TOLD = {
  kind: "settings", version: "1.2.3", model: "gemma", monitors: [{ number: 1, width: 3840, height: 2160 }, { number: 2, width: 1920, height: 1080 }], monitor: 1,
  system: "Windows", startsAtSignIn: false, terminals: true, programs: [{ name: "KeePass", program: "keepass" }], open: [{ name: "Notepad", program: "notepad" }], speech: { keepMemory: false, threads: 2, rate: 115 }, restarting: false, models: MODELS, files: { folders: [], near: ["Documents", "Downloads"], index: null }, notices: null,
};
let asked;
let tell;

const shown = async (told = TOLD) => {
  render(<Settings app={createAppSettings({ tell: (m) => asked.push(m), listen: (heard) => { tell = (m) => act(() => heard(m)); return () => {}; } })} client={{ memories: async () => [] }} />);
  expect(asked).toContainEqual({ kind: "open" });
  await tell(told);
};
const tab = (name) => fireEvent.click(screen.getByRole("tab", { name }));

beforeEach(() => {
  asked = [];
  refused = null;
  const kept = new Map();
  vi.stubGlobal("localStorage", { getItem: (k) => kept.get(k) ?? null, setItem: (k, v) => kept.set(k, v), removeItem: (k) => kept.delete(k) });
  vi.stubGlobal("navigator", Object.assign(Object.create(window.navigator), { mediaDevices: {
    addEventListener() {}, removeEventListener() {},
    enumerateDevices: async () => [
      { kind: "audioinput", deviceId: "default", label: "Default - Yeti (Blue Microphones)" }, { kind: "audioinput", deviceId: "communications", label: "Communications - Yeti" },
      { kind: "audioinput", deviceId: "a", label: "Yeti (Blue Microphones)" }, { kind: "audioinput", deviceId: "b", label: "Webcam (046d:0892)" },
      { kind: "audiooutput", deviceId: "h", label: "Headphones" }],
  } }));
});
afterEach(() => { cleanup(); choose({ microphone: "", speaker: "", words: true, pause: 2000, think: false, quiet: false, said: {}, aloud: true }); vi.unstubAllGlobals(); });

it("offers each microphone once, with the one of Windows first, and keeps what is chosen", async () => {
  await shown();
  const select = screen.getByRole("combobox", { name: "Microphone" });
  await waitFor(() => expect([...select.options].map((o) => o.textContent)).toEqual(["As in Windows (Yeti (Blue Microphones))", "Yeti (Blue Microphones)", "Webcam"]));

  fireEvent.change(select, { target: { value: "b" } });
  expect(choices.getState().microphone).toBe("b");
  expect(JSON.parse(window.localStorage.getItem("tks-desktop:choices"))).toMatchObject({ microphone: "b" });
});

it("gets a newer version of the app with one button after another, and says what a restart ends", async () => {
  const update = { state: "current", version: null, bytes: 0, got: 0, checked: "2026-12-30T14:05:00Z", problem: null, waits: 0, alone: true };
  const now = (more) => tell({ ...TOLD, update: { ...update, ...more } });
  await shown();
  tab("About");
  expect(screen.queryByText("Updates")).toBeNull();

  await now({});
  screen.getByText("Up to date");
  fireEvent.click(screen.getByRole("button", { name: "Check for updates" }));
  await now({ problem: "No connection" });
  fireEvent.click(screen.getByRole("button", { name: "Try again" }));
  await now({ state: "available", version: "1.3.0", bytes: 4.2e7 });
  screen.getByRole("tab", { name: /About\s*1/ });
  screen.getByText("42 MB");
  fireEvent.click(screen.getByRole("button", { name: "What's new" }));
  fireEvent.click(screen.getByRole("button", { name: "Update" }));
  await now({ state: "getting", version: "1.3.0", bytes: 4.2e7, got: 1e7 });
  fireEvent.click(screen.getByRole("button", { name: "Stop the update" }));
  await now({ state: "ready", version: "1.3.0", waits: 2 });
  screen.getByText("Ready. A restart ends 2 waits");
  expect(screen.queryByText("Restart the assistant")).toBeNull();
  fireEvent.click(screen.getByRole("button", { name: "Restart" }));
  fireEvent.click(screen.getByRole("switch", { name: "Check by itself" }));
  await now({ state: "ready", version: "1.3.0", problem: "It could not be installed", alone: false });
  screen.getByText("It could not be installed");

  expect(asked.slice(-7)).toEqual([
    { kind: "checkUpdate" }, { kind: "checkUpdate" }, { kind: "whatsNew" }, { kind: "update" }, { kind: "stopUpdate" }, { kind: "restartUpdate" }, { kind: "checksUpdates", on: false },
  ]);
});

it("leads to Windows' own page when the microphone is blocked", async () => {
  refused = Object.assign(new Error("no"), { name: "NotAllowedError" });
  await shown();
  fireEvent.click(await screen.findByRole("button", { name: "Open Windows settings" }));
  expect(asked).toContainEqual({ kind: "openMicrophone" });
});

it("asks the app for what is the app's, and shows what the app says holds", async () => {
  await shown();
  fireEvent.change(screen.getByRole("combobox", { name: "Monitor" }), { target: { value: "2" } });
  expect(asked).toContainEqual({ kind: "monitor", number: 2 });

  const start = screen.getByRole("switch", { name: "Start with Windows" });
  fireEvent.click(start);
  expect(asked).toContainEqual({ kind: "startAtSignIn", on: true });
  expect(start.getAttribute("aria-checked")).toBe("false");
  await tell({ ...TOLD, startsAtSignIn: true });
  expect(start.getAttribute("aria-checked")).toBe("true");
});

it("names the system it runs on, and offers nothing that one does not have", async () => {
  await shown({ ...TOLD, system: "Linux", startsAtSignIn: null, models: { ...MODELS, card: null } });
  await waitFor(() => expect([...screen.getByRole("combobox", { name: "Microphone" }).options][0].textContent).toBe("As in the system (Yeti (Blue Microphones))"));
  expect(screen.queryByText(/Start with/)).toBeNull();
  tab("Speech");
  expect(screen.queryByText("Keep memory ready")).toBeNull();
});

it("tunes how it listens and speaks, and shows a value that stands in no list", async () => {
  await shown();
  tab("Speech");
  fireEvent.click(screen.getByRole("switch", { name: "Keep memory ready" }));
  expect(asked).toContainEqual({ kind: "speechMemory", on: true });
  fireEvent.change(screen.getByRole("combobox", { name: "Processor threads" }), { target: { value: "4" } });
  expect(asked).toContainEqual({ kind: "speechThreads", number: 4 });

  const speed = screen.getByRole("slider", { name: "Speed" });
  expect(speed.getAttribute("aria-valuenow")).toBe("115");
  fireEvent.keyDown(speed, { key: "ArrowRight" });
  expect(asked).toContainEqual({ kind: "speechRate", number: 120 });

  fireEvent.keyDown(screen.getByRole("slider", { name: "Wait when I pause" }), { key: "ArrowLeft" });
  expect(choices.getState().pause).toBe(1750);
});

it("keeps a program out and lets it in again", async () => {
  await shown();
  tab("Programs");
  fireEvent.click(screen.getByRole("button", { name: "Add a program" }));
  fireEvent.click(await screen.findByRole("menuitem", { name: "Notepad" }));
  expect(asked).toContainEqual({ kind: "addProgram", program: "notepad" });
  fireEvent.click(screen.getByRole("button", { name: "Take KeePass off the list" }));
  expect(asked).toContainEqual({ kind: "removeProgram", program: "keepass" });
  fireEvent.click(screen.getByRole("switch", { name: "Keep the assistant out of terminals" }));
  expect(asked).toContainEqual({ kind: "terminals", on: false });

  await tell({ ...TOLD, terminals: null });
  expect(screen.queryByRole("switch")).toBeNull();
});

it("waits as long as the person chose, and cuts as the assistant says", () => {
  expect(withPause({ open: true, endpointing: { stopMs: 200, fallbackMs: 2000 } }, 3500)).toEqual({ open: true, endpointing: { stopMs: 200, fallbackMs: 3500 } });
  expect(withPause({ open: true, endpointing: null }, 3500)).toEqual({ open: true, endpointing: null });
});

it("follows what the other page of the app has chosen", async () => {
  followChoices();
  window.localStorage.setItem("tks-desktop:choices", JSON.stringify({ words: false }));
  act(() => { window.dispatchEvent(new StorageEvent("storage", { key: "tks-desktop:choices" })); });
  expect(choices.getState()).toEqual({ microphone: "", speaker: "", words: false, pause: 2000, quiet: false, said: {}, aloud: true, think: false });
  act(() => { window.dispatchEvent(new StorageEvent("storage", { key: "krystal:theme", newValue: "nord" })); });
  expect(document.documentElement.dataset.theme).toBe("nord");
});

const button = (name) => screen.getByRole("button", { name });
const withModels = (more) => ({ ...TOLD, models: { ...MODELS, ...more } });

it("changes the model of this computer by one choice, and gets one that is not there", async () => {
  await shown();
  tab("Model");
  const model = () => screen.getByRole("combobox", { name: "Model of this computer" });
  expect([...model().options].map((o) => [o.textContent, o.disabled])).toEqual([
    ["Alpha", false], ["Beta", false], ["Gamma, 6.2 GB", false], ["Delta, 6.2 GB, needs 24 GB of graphics memory", true], ["Use a file", false]]);
  fireEvent.change(model(), { target: { value: "b" } });
  fireEvent.change(model(), { target: { value: "c" } });
  fireEvent.change(model(), { target: { value: "own file" } });
  expect(asked.slice(-3)).toEqual([{ kind: "model", id: "b" }, { kind: "model", id: "c" }, { kind: "ownModel" }]);

  const list = [MODELS.list[0], { ...MODELS.list[1], failed: "Did not start: not enough graphics memory" }, { ...MODELS.list[2], state: "getting", got: 2.4e9 }];
  await tell(withModels({ list, download: { parts: [], running: false, problem: "No connection" } }));
  screen.getByText("Beta: did not start: not enough graphics memory");
  screen.getByText(/2\.4 of 6\.2 GB, Gamma, no connection/);
  fireEvent.click(button("Try again"));
  fireEvent.click(button("Stop downloading Gamma"));
  expect(asked.slice(-2)).toEqual([{ kind: "resume" }, { kind: "stopGetting", id: "c" }]);

  await tell(withModels({ list: [{ ...MODELS.list[0], state: "here" }, { ...MODELS.list[1], state: "loading" }] }));
  expect(model().disabled).toBe(true);
  expect(button("Use Claude Code").disabled).toBe(true);
  button("Loading");
});

it("deletes a model that is not in use, and never a file of the person's own", async () => {
  await shown(withModels({ list: [MODELS.list[0], MODELS.list[1], model("d:/mine.gguf", "Mine", "here", { own: true })] }));
  tab("Model");
  screen.getByText("Alpha, Beta");
  screen.getByText("12.4 GB");
  fireEvent.click(button("Delete"));
  expect((await screen.findByRole("menuitem", { name: /Alpha/ })).getAttribute("aria-disabled") ?? String(screen.getByRole("menuitem", { name: /Alpha/ }).disabled)).toBe("true");
  expect(screen.queryByRole("menuitem", { name: /Mine/ })).toBeNull();
  fireEvent.click(screen.getByRole("menuitem", { name: /Beta/ }));
  expect(asked.at(-1)).toEqual({ kind: "delete", id: "b" });
});

const OPTIONS = [
  { id: "model", name: "Model", category: "model", value: "sonnet", choices: [{ id: "sonnet", name: "Sonnet 5.6" }, { id: "opus", name: "Opus 5.6" }] },
  { id: "effort", name: "Effort", category: "thought_level", value: "medium", choices: [{ id: "medium", name: "Medium" }, { id: "high", name: "High" }] },
  { id: "quick", name: "Quick", category: null, value: "false", choices: [] },
];

it("has another company's agent answer with one press, and shows what that one reports", async () => {
  await shown();
  tab("Model");
  const online = (more) => tell(withModels({ list: [{ ...MODELS.list[0], state: more.state === "used" ? "here" : "used" }], online: [{ ...MODELS.online[0], ...more }] }));
  screen.getByText("254 MB. Your words and screenshots go to Anthropic");
  expect(screen.queryByRole("button", { name: "Claude Code" }), "there is nothing to open yet").toBeNull();
  fireEvent.click(button("Use Claude Code"));
  expect(asked.at(-1)).toEqual({ kind: "answers", id: "claude-code" });

  await online({ state: "missing", problem: "Not installed", installed: false });
  screen.getByText("Not installed. Your words and screenshots go to Anthropic");
  fireEvent.click(button("Install Claude Code"));
  expect(asked.at(-1)).toEqual({ kind: "install", id: "claude-code" });
  await online({ state: "missing", problem: "Version 2.0.0 is too old, 2.1.316 is needed", installed: true });
  screen.getByText("Version 2.0.0 is too old, 2.1.316 is needed");
  button("Update Claude Code");
  await online({ state: "used", problem: "Not installed", installed: false, standing: { state: "down" } });
  screen.getByText("Not installed");
  button("Install Claude Code");

  await online({ state: "missing", problem: "Not installed", installed: false, page: false });
  expect(screen.queryByRole("button", { name: "Install Claude Code" }), "its maker has no page for that").toBeNull();

  await online({ state: "signing" });
  screen.getByText("Waiting for the sign-in in your browser");
  fireEvent.click(button("Open again"));
  fireEvent.click(button("Stop signing in"));
  expect(asked.slice(-2)).toEqual([{ kind: "signIn", id: "claude-code" }, { kind: "stopGetting", id: "claude-code" }]);

  const standing = { state: "ready", account: "Claude Max", email: "marta@example.com", used: [{ window: "PT5H", percent: 11.5, until: "2030-01-01T10:00:00Z" }, { window: "P30D", percent: 1, until: null }] };
  await online({ state: "used", standing, options: OPTIONS, disk: 4.95e8 });
  screen.getByText("Claude Max, marta@example.com");
  screen.getByText("12%, until Tuesday");
  screen.getByText("495 MB");
  expect(screen.queryByRole("button", { name: "Delete Claude Code" }), "it is in use").toBeNull();
  expect(screen.queryByRole("switch", { name: "Think before answering" }), "this computer is folded").toBeNull();
  fireEvent.change(screen.getByRole("combobox", { name: "Effort of Claude Code" }), { target: { value: "high" } });
  fireEvent.click(screen.getByRole("switch", { name: "Quick of Claude Code" }));
  expect(asked.slice(-2)).toEqual([{ kind: "option", id: "claude-code", option: "effort", value: "high" }, { kind: "option", id: "claude-code", option: "quick", value: "true" }]);

  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2030, 0, 1, 22, 30) });
  await online({ state: "used", standing: { ...standing, used: [{ window: "PT5H", percent: 2, until: new Date(2030, 0, 2, 3, 10).toISOString() }] }, options: OPTIONS });
  screen.getByText("2%, until 03:10");
  vi.useRealTimers();

  fireEvent.click(button("This computer"));
  screen.getByText("Sonnet 5.6", { selector: "span" });
  expect(screen.queryByRole("combobox", { name: "Effort of Claude Code" }), "one is open at a time").toBeNull();
  fireEvent.click(button("Use This computer"));
  expect(asked.at(-1)).toEqual({ kind: "local" });

  await online({ state: "used", standing: { state: "signed-out" } });
  screen.getByText("Not signed in");
  fireEvent.click(button("Sign in"));
  expect(asked.at(-1)).toEqual({ kind: "signIn", id: "claude-code" });

  await online({ state: "here", options: OPTIONS, disk: 4.95e8, failed: "Did not start: its program does not start" });
  screen.getByText("Did not start: its program does not start");
  fireEvent.click(button("Claude Code"));
  fireEvent.click(button("Delete Claude Code"));
  expect(asked.at(-1)).toEqual({ kind: "delete", id: "claude-code" });
});

it("searches a long list of models, says what each costs, and lets none be chosen that cannot work", async () => {
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(2030, 0, 1, 20, 0) });
  Element.prototype.scrollIntoView = () => {};
  await shown();
  tab("Model");
  const choices = [
    { id: "p", name: "P: Particle", priceIn: 0, priceOut: 0, unfit: null }, { id: "c", name: "A: Claude", priceIn: 2, priceOut: 10, unfit: null }, { id: "h", name: "T: Cheap", priceIn: 0.035, priceOut: 0.14, unfit: null },
    { id: "auto", name: "Auto", priceIn: null, priceOut: null, unfit: null }, { id: "b", name: "Z: Blind", priceIn: 0, priceOut: 0, unfit: "blind" }, ...Array.from({ length: 10 }, (_, i) => ({ id: `m${i}`, name: `M: ${i}`, priceIn: 1, priceOut: 1, unfit: null })),
  ];
  const router = (standing, value = "p") => tell(withModels({ list: [{ ...MODELS.list[0], state: "here" }], online: [{ ...MODELS.online[0], id: "openrouter", name: "OpenRouter", bytes: 0, state: "used", standing, options: [{ id: "model", name: "Model", category: "model", value, choices }] }] }));
  await router({ state: "ready", credits: 0, used: [{ window: "P1D", what: "free-requests", percent: 24, count: 12, most: 50, until: new Date(2030, 0, 2, 1, 0).toISOString() }] });
  screen.getByText("12 of 50, until 01:00");
  screen.getByText("None");

  const field = screen.getByRole("combobox", { name: "Model of OpenRouter" });
  fireEvent.click(field);
  // The list stands once its place is known.
  await screen.findAllByRole("option");
  const texts = () => screen.getAllByRole("option").map((o) => o.textContent);
  expect(texts().slice(0, 5)).toEqual(["P: ParticleFree", "A: Claude$2.00 in, $10.00 out", "T: Cheap$0.035 in, $0.14 out", "Auto", "Z: Blindcannot see the screen"]);
  fireEvent.click(screen.getByRole("option", { name: /Blind/ }));
  fireEvent.change(field, { target: { value: "claude" } });
  expect(texts()).toHaveLength(1);
  expect(asked.filter((a) => a.kind === "option")).toEqual([]);
  fireEvent.click(screen.getByRole("option", { name: /Claude/ }));
  expect(asked.at(-1)).toEqual({ kind: "option", id: "openrouter", option: "model", value: "c" });

  await router({ state: "busy", credits: 8.4, used: [] }, "c");
  screen.getByText("Claude is overloaded");
  screen.getByText("$8.40");
  await router({ state: "spent", lacks: "free-requests", until: new Date(2030, 0, 2, 1, 0).toISOString() });
  screen.getByText("No free requests left until 01:00");
  await router({ state: "spent", lacks: "credits" });
  screen.getByText("No credits left");
  vi.useRealTimers();
});

it("has a word of the person's own for each command, and refuses one that is taken", async () => {
  const commands = [{ name: "stop", phrases: ["stop", "stop it"] }, { name: "quiet", phrases: ["quiet"] }];
  render(<Settings app={createAppSettings({ tell: (m) => asked.push(m), listen: (heard) => { tell = (m) => act(() => heard(m)); return () => {}; } })} client={{ memories: async () => [], voice: async () => ({ commands }) }} />);
  await tell(TOLD);
  tab("Speech");
  await act(async () => {});
  const field = (does) => screen.getByRole("textbox", { name: does });
  const write = (does, text) => { fireEvent.change(field(does), { target: { value: text } }); fireEvent.blur(field(does)); };
  expect(field("Stop speaking").value).toBe("Quiet");

  write("Stop speaking", " Shush ");
  expect(choices.getState().said).toEqual({ quiet: "Shush" });
  write("Speak again", "shush!");
  screen.getByText("Already used to stop speaking");
  write("Speak again", "Stop it.");
  screen.getByText("Already used for something else");
  write("Speak again", "okay");
  screen.getByText("Already an answer to a question");
  write("Speak again", "now you may speak again");
  screen.getByText("Three words at most");
  expect(choices.getState().said, "the one before holds").toEqual({ quiet: "Shush" });
  fireEvent.click(screen.getByRole("button", { name: "Speak again" }));
  expect(field("Speak again").value).toBe("Speak");
  write("Stop speaking", "");
  expect(choices.getState().said).toEqual({});
  expect(field("Stop speaking").value).toBe("Quiet");
});

it("keeps whether it thinks first, which the voice page reads", async () => {
  await shown();
  tab("Model");
  fireEvent.click(screen.getByRole("switch", { name: "Think before answering" }));
  expect(choices.getState().think).toBe(true);
});

it("gives a speech job to another model, or to none", async () => {
  await shown();
  tab("Speech");
  screen.getByText("Whisper small, recommended");
  fireEvent.click(button("Change: Understands what I say"));
  fireEvent.click(await screen.findByRole("menuitem", { name: "Whisper base, 148 MB" }));
  expect(asked).toContainEqual({ kind: "hearing", id: "base" });
  fireEvent.click(button("Change: Hears that I have finished"));
  fireEvent.click(await screen.findByRole("menuitem", { name: "None, the pause alone" }));
  expect(asked).toContainEqual({ kind: "turn", id: "none" });
});

it("asks on the first start for one choice, and then shows the wait", async () => {
  const first = { first: true, needed: 8.8e9 };
  await shown(withModels(first));
  expect(screen.queryByRole("tab")).toBeNull();
  screen.getByText("8.8 GB in all");
  fireEvent.click(screen.getByRole("radio", { name: /Gamma/ }));
  fireEvent.click(button("Download"));
  expect(asked.slice(-2)).toEqual([{ kind: "model", id: "c" }, { kind: "download" }]);

  await tell(withModels({ ...first, free: 6e9 }));
  screen.getByText("6.0 GB free, 8.8 GB needed");
  expect(button("Download").disabled).toBe(true);

  const parts = [{ id: "engine", name: "NVIDIA support", bytes: 6e8, got: 6e8, done: true }, { id: "a", name: "Alpha", bytes: 7.6e9, got: 3.1e9, done: false }];
  await tell(withModels({ ...first, download: { parts, running: true, problem: null } }));
  screen.getByText(/3\.1 of 7\.6 GB/);
  fireEvent.click(button("Pause"));
  await tell(withModels({ ...first, download: { parts, running: false, problem: null } }));
  fireEvent.click(button("Resume"));
  await tell(withModels({ ...first, download: { parts, running: false, problem: "No connection" } }));
  fireEvent.click(button("Try again"));
  expect(asked.slice(-3)).toEqual([{ kind: "pause" }, { kind: "resume" }, { kind: "resume" }]);
});

const remote = (more) => ({ ...MODELS.remote, ...more });
const REACHED = { address: "http://model.test:8080", host: "model.test", keyed: true, plain: true, state: "here", model: "gemma", models: [{ id: "gemma", loaded: true }] };
const field = (label) => screen.getByLabelText(label);
const type = (label, value) => { fireEvent.change(field(label), { target: { value } }); fireEvent.blur(field(label)); };

it("asks where the model is on a computer that has no card for one, and waits until it was found", async () => {
  const first = { first: true, needed: 1.8e8, card: { name: "Radeon", gigabytes: 16, problem: "An NVIDIA card is needed" }, remote: remote({ chosen: true }) };
  await shown(withModels(first));
  screen.getByText("An NVIDIA card is needed");
  expect(button("Download").disabled).toBe(true);
  type("Address", "model.test:8080");
  expect(asked.at(-1)).toEqual({ kind: "address", value: "model.test:8080" });
  await tell(withModels({ ...first, remote: remote({ ...REACHED, chosen: true, asking: true }) }));
  expect(button("Download").disabled).toBe(true);
  await tell(withModels({ ...first, remote: remote({ ...REACHED, chosen: true, state: "used" }) }));
  fireEvent.click(button("Download"));
  expect(asked.at(-1)).toEqual({ kind: "download" });
});

it("offers another computer on the first start with a card too", async () => {
  await shown(withModels({ first: true, needed: 8.8e9 }));
  fireEvent.click(screen.getByRole("radio", { name: /On another computer/ }));
  expect(asked.at(-1)).toEqual({ kind: "model", id: "remote" });
});

it("tries the address and the key of another computer as they are typed, and has it answer with one press", async () => {
  await shown();
  tab("Model");
  fireEvent.click(button("Set up Another computer"));
  expect(button("Use Another computer").disabled).toBe(true);
  type("Address", "model.test:8080");
  await tell(withModels({ remote: remote({ ...REACHED, keyed: false, state: "absent", model: null, models: [], keyProblem: "It asks for a key" }) }));
  screen.getByText("It asks for a key");
  type("Key", "secret");
  expect(asked.slice(-2)).toEqual([{ kind: "address", value: "model.test:8080" }, { kind: "key", value: "secret" }]);
  await tell(withModels({ remote: remote(REACHED) }));
  screen.getByText("Not encrypted");
  expect(field("Key").value).not.toBe("");
  expect(field("Key").value).not.toBe("secret");
  fireEvent.blur(field("Key"));
  fireEvent.click(button("Use Another computer"));
  expect(asked.at(-1)).toEqual({ kind: "answers", id: "remote" });
  expect(asked.filter((m) => m.kind === "key")).toHaveLength(1);
});

it("says that the other computer is away, and lets another of its models answer", async () => {
  const used = { ...REACHED, state: "used", chosen: true, models: [{ id: "gemma", loaded: true }, { id: "large", loaded: false }] };
  await shown(withModels({ list: [model("a", "Alpha", "here")], remote: remote({ ...used, away: true }) }));
  tab("Model");
  screen.getByText("model.test cannot be reached");
  await tell(withModels({ list: [model("a", "Alpha", "here")], remote: remote(used) }));
  fireEvent.change(screen.getByRole("combobox", { name: "Model of the other computer" }), { target: { value: "large" } });
  expect(asked.at(-1)).toEqual({ kind: "remoteModel", id: "large" });
  fireEvent.click(button("Use This computer"));
  expect(asked.at(-1)).toEqual({ kind: "local" });
});

it("says of a computer without a card that no model answers there", async () => {
  await shown(withModels({ card: null, remote: remote({ ...REACHED, state: "used", chosen: true }) }));
  tab("Model");
  screen.getByText("Needs an NVIDIA card");
  expect(button("Use This computer").disabled).toBe(true);
});

const shownFiles = async (files, models = MODELS) => {
  await shown({ ...TOLD, models, files });
  tab("Files");
};
const waiting = (more) => ({ ...FILES, index: { ...INDEX, state: "waiting", files: 1904, minutes: 4, ...more } });

it("adds a folder by its name or one the person picks, and asks before one is taken away", async () => {
  await shownFiles(TOLD.files);
  screen.getByText("No folders yet");
  fireEvent.click(screen.getByRole("button", { name: "Add a folder" }));
  fireEvent.click(await screen.findByRole("menuitem", { name: "Documents" }));
  expect(asked).toContainEqual({ kind: "addFolder", id: "Documents" });

  await tell({ ...TOLD, files: FILES });
  screen.getByText("C:\\Users\\M\\Documents, 96 more only in the cloud");
  fireEvent.click(screen.getByRole("button", { name: "Remove Documents" }));
  await screen.findByText(/forgets 1,648 files/);
  expect(asked.some((m) => m.kind === "removeFolder")).toBe(false);
  fireEvent.click(screen.getByRole("button", { name: "Remove" }));
  await waitFor(() => expect(asked).toContainEqual({ kind: "removeFolder", id: "dir-1" }));
});

it("says how long indexing takes and what it costs, and then how far it is", async () => {
  await shownFiles(waiting({ download: 310, stops: true }));
  screen.getByText("About 4 min, 310 MB to download first. The assistant is off meanwhile");
  fireEvent.click(screen.getByRole("button", { name: "Start indexing" }));
  expect(asked).toContainEqual({ kind: "index" });

  await tell({ ...TOLD, files: { ...FILES, index: { ...INDEX, state: "running", files: 1904, done: 1210, minutes: 2 } } });
  screen.getByText(/1,210 of 1,904 files, about 2 min left/);
  expect(screen.getByRole("button", { name: "Change: Model" }).disabled).toBe(true);
  fireEvent.click(screen.getByRole("button", { name: "Stop" }));
  expect(asked).toContainEqual({ kind: "stopIndexing" });

  await tell({ ...TOLD, files: waiting({ problem: "Not enough graphics memory" }) });
  fireEvent.click(screen.getByRole("button", { name: "Try again" }));
  expect(asked.filter((m) => m.kind === "index")).toHaveLength(2);

  await tell({ ...TOLD, files: { ...FILES, index: { ...INDEX, unread: [{ name: "budget.xlsx", why: "Needs a password" }] } } });
  screen.getByText("239 more by name only");
  fireEvent.click(screen.getByRole("button", { name: "1 file could not be read" }));
  screen.getByText("Needs a password");
});

it("offers other models for finding files, and asks first where there is an index that goes with it", async () => {
  await shownFiles(waiting({}));
  const choose = async (name) => {
    fireEvent.click(screen.getByRole("button", { name: "Change: Model" }));
    fireEvent.click(await screen.findByRole("menuitem", { name }));
  };
  await choose("Qwen3 Embedding, 640 MB");
  expect(asked).toContainEqual({ kind: "finding", id: "qwen" });

  await tell({ ...TOLD, files: FILES });
  asked = [];
  await choose("Use a file");
  await screen.findByText(/1,901 files will have to be indexed again/);
  expect(asked).toEqual([]);
  fireEvent.click(screen.getByRole("button", { name: "Change" }));
  await waitFor(() => expect(asked).toContainEqual({ kind: "ownFinding" }));
});

it("sets how near a file has to come, and brings the first value back", async () => {
  await shownFiles({ ...FILES, index: { ...INDEX, match: 60 } });
  expect(screen.getByRole("slider", { name: "Use files that match at least" }).getAttribute("aria-valuenow")).toBe("60");
  fireEvent.click(screen.getByRole("button", { name: "72% again" }));
  expect(asked).toContainEqual({ kind: "filesMatch", number: 72 });
});

it("goes on from where the slider was moved to with the keyboard, before the app has answered", async () => {
  await shownFiles(FILES);
  const slider = () => screen.getByRole("slider", { name: "Use files that match at least" });
  const first = slider();
  fireEvent.keyDown(first, { key: "ArrowLeft" });
  fireEvent.keyDown(first, { key: "ArrowLeft" });
  expect(asked.filter((a) => a.kind === "filesMatch").map((a) => a.number)).toEqual([71, 70]);
  await tell({ ...TOLD, files: { ...FILES, index: { ...INDEX, match: 71 } } });
  expect(slider()).toBe(first);
  expect(first.getAttribute("aria-valuenow")).toBe("70");
});

it("says of another company's agent that pieces of the files go to it, once there are folders", async () => {
  await shown();
  tab("Model");
  screen.getByText(/Your words and screenshots go to Anthropic/);
  await tell({ ...TOLD, files: FILES });
  screen.getByText(/Your words, screenshots and pieces of your files go to Anthropic/);
});

const program = (id, name, more = {}) => ({ id, name, on: false, sends: false, kept: 0, last: null, ...more });
const NOTICES = { shown: true, goes: null, programs: [program("a", "Archiver"), program("d", "Discord", { sends: true }), program("m", "Mail", { on: true, sends: true, kept: 3, last: "2026-12-30T14:05:00Z" }), program("s", "Steam")] };
const named = () => screen.getAllByRole("switch", { name: /notifications of/ }).map((s) => s.getAttribute("aria-label").replace("The assistant may see the notifications of ", ""));

it("lists whose notifications may be seen: those that are on, those that send some, the rest folded, and any by its name", async () => {
  await shown({ ...TOLD, notices: NOTICES });
  tab("Programs");
  expect(named()).toEqual(["Mail", "Discord"]);
  screen.getByText(/^3 today, the last at/);
  fireEvent.click(screen.getByRole("switch", { name: /notifications of Discord/ }));
  expect(asked).toContainEqual({ kind: "notices", id: "d", on: true });
  fireEvent.click(screen.getByRole("button", { name: "Erase 3" }));
  expect(asked).toContainEqual({ kind: "forgetNotices" });

  screen.getByText("2 more programs");
  fireEvent.change(screen.getByRole("searchbox", { name: "Find a program" }), { target: { value: "ste" } });
  expect(named()).toEqual(["Steam"]);
  fireEvent.change(screen.getByRole("searchbox", { name: "Find a program" }), { target: { value: "zzz" } });
  screen.getByText("No program of that name");
});

it("says where the notifications go, and when the system shows none", async () => {
  await shown({ ...TOLD, notices: { ...NOTICES, shown: false, goes: "Anthropic" } });
  tab("Programs");
  screen.getByText("What it looks up goes to Anthropic");
  screen.getByText("Switched off in Windows");
  fireEvent.click(screen.getByRole("button", { name: "Open Windows settings" }));
  expect(asked).toContainEqual({ kind: "openNotices" });
  tab("Model");
  screen.getByText(/Your words, screenshots and the notifications it looks up go to Anthropic/);
});
