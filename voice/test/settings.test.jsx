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
  first: false, card: { name: "RTX 3060", gigabytes: 12, problem: null }, folder: "D:\\models", free: 9e10, needed: 0,
  list: [model("a", "Alpha", "used", { recommended: true }), model("b", "Beta", "here"), model("c", "Gamma", "absent"), model("d", "Delta", "absent", { unfit: "Needs 24 GB of graphics memory" })],
  hearing: [model("small", "Whisper small", "used", { bytes: 4.88e8, recommended: true }), model("base", "Whisper base", "absent", { bytes: 1.48e8 })],
  turn: [model("smart", "Smart Turn", "used", { bytes: 3.2e7, recommended: true }), model("none", "None, the pause alone", "here", { bytes: 0 })],
  online: [{ id: "claude-code", name: "Claude Code", goes: "Anthropic", bytes: 2.54e8, state: "absent", got: 0, failed: null, standing: null }],
  download: { parts: [], running: false, problem: null },
};
const TOLD = {
  kind: "settings", version: "1.2.3", model: "gemma", monitors: [{ number: 1, width: 3840, height: 2160 }, { number: 2, width: 1920, height: 1080 }], monitor: 1,
  startsWithWindows: false, terminals: true, programs: [{ name: "KeePass", program: "keepass" }], open: [{ name: "Notepad", program: "notepad" }], speech: { keepMemory: false, threads: 2, rate: 115 }, restarting: false, models: MODELS,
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
afterEach(() => { cleanup(); choose({ microphone: "", speaker: "", words: true, pause: 2000, think: false }); vi.unstubAllGlobals(); });

it("offers each microphone once, with the one of Windows first, and keeps what is chosen", async () => {
  await shown();
  const select = screen.getByRole("combobox", { name: "Microphone" });
  await waitFor(() => expect([...select.options].map((o) => o.textContent)).toEqual(["As in Windows (Yeti (Blue Microphones))", "Yeti (Blue Microphones)", "Webcam"]));

  fireEvent.change(select, { target: { value: "b" } });
  expect(choices.getState().microphone).toBe("b");
  expect(JSON.parse(window.localStorage.getItem("tks-desktop:choices"))).toMatchObject({ microphone: "b" });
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
  expect(asked).toContainEqual({ kind: "startWithWindows", on: true });
  expect(start.getAttribute("aria-checked")).toBe("false");
  await tell({ ...TOLD, startsWithWindows: true });
  expect(start.getAttribute("aria-checked")).toBe("true");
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
  expect(choices.getState()).toEqual({ microphone: "", speaker: "", words: false, pause: 2000, think: false });
  act(() => { window.dispatchEvent(new StorageEvent("storage", { key: "krystal:theme", newValue: "nord" })); });
  expect(document.documentElement.dataset.theme).toBe("nord");
});

const button = (name) => screen.getByRole("button", { name });
const withModels = (more) => ({ ...TOLD, models: { ...MODELS, ...more } });

it("gets, uses and deletes a model, and offers none that cannot run here", async () => {
  await shown();
  tab("Model");
  expect(screen.getAllByRole("button", { name: "Download" }).map((b) => b.disabled)).toEqual([false, true]);
  screen.getByText("6.2 GB, needs 24 GB of graphics memory");
  fireEvent.click(screen.getAllByRole("button", { name: "Download" })[0]);
  fireEvent.click(button("Use"));
  fireEvent.click(button("Delete Beta"));
  fireEvent.click(button("Use a file"));
  expect(asked.slice(-4)).toEqual([{ kind: "getModel", id: "c" }, { kind: "model", id: "b" }, { kind: "deleteModel", id: "b" }, { kind: "ownModel" }]);

  const list = [MODELS.list[0], { ...MODELS.list[1], failed: "Did not start: not enough graphics memory" }, { ...MODELS.list[2], state: "getting", got: 2.4e9 }];
  await tell(withModels({ list, download: { parts: [], running: false, problem: "No connection" } }));
  screen.getByText("Did not start: not enough graphics memory");
  screen.getByText(/2\.4 of 6\.2 GB, no connection/);
  fireEvent.click(button("Try again"));
  fireEvent.click(button("Stop downloading Gamma"));
  expect(asked.slice(-2)).toEqual([{ kind: "resume" }, { kind: "stopGetting", id: "c" }]);

  await tell(withModels({ list: [{ ...MODELS.list[0], state: "here" }, { ...MODELS.list[1], state: "loading" }] }));
  expect(button("Use").disabled).toBe(true);
  expect(button("Loading")).toBeTruthy();

  await tell(withModels({ list: [MODELS.list[0], { ...MODELS.list[1], own: true }] }));
  expect(screen.queryByRole("button", { name: "Delete Beta" })).toBeNull();
});

it("has another company's agent answer with one press, on the account the person signs in to", async () => {
  await shown();
  tab("Model");
  const online = (more) => tell(withModels({ list: [{ ...MODELS.list[0], state: more.state === "used" ? "here" : "used" }], online: [{ ...MODELS.online[0], ...more }] }));
  screen.getByText("254 MB. Your words and screenshots go to Anthropic");
  fireEvent.click(button("Use Claude Code"));
  expect(asked.at(-1)).toEqual({ kind: "answers", id: "claude-code" });

  await online({ state: "signing" });
  screen.getByText("Waiting for the sign-in in your browser");
  fireEvent.click(button("Open again"));
  fireEvent.click(button("Stop signing in"));
  expect(asked.slice(-2)).toEqual([{ kind: "signIn", id: "claude-code" }, { kind: "stopGetting", id: "claude-code" }]);

  const standing = {
    state: "ready", account: "Claude Max", email: "marta@example.com", model: "sonnet", models: [{ id: "sonnet", name: "Sonnet 5.6" }, { id: "opus", name: "Opus 5.6" }],
    used: [{ window: "PT5H", percent: 11.5, until: "2030-01-01T10:00:00Z" }, { window: "P30D", percent: 1, until: null }],
  };
  await online({ state: "used", standing });
  screen.getByText("Claude Max, marta@example.com");
  screen.getByText("12%, until Tuesday");
  expect(screen.queryByRole("switch", { name: "Think before answering" })).toBeNull();
  fireEvent.change(screen.getByRole("combobox", { name: "Model of Claude Code" }), { target: { value: "opus" } });
  expect(asked.at(-1)).toEqual({ kind: "onlineModel", id: "opus" });

  await online({ state: "used", standing: { state: "signed-out" } });
  screen.getByText("Not signed in");
  fireEvent.click(button("Sign in"));
  expect(asked.at(-1)).toEqual({ kind: "signIn", id: "claude-code" });

  await online({ state: "here", failed: "Did not start: its program does not start" });
  screen.getByText("Did not start: its program does not start");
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

it("says on the first start why this computer will not do", async () => {
  await shown(withModels({ first: true, needed: 8.8e9, card: { name: "Radeon", gigabytes: 16, problem: "An NVIDIA card is needed" } }));
  screen.getByText("An NVIDIA card is needed");
  expect(button("Download").disabled).toBe(true);
});
