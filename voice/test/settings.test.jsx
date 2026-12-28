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

const TOLD = {
  kind: "settings", version: "1.2.3", model: "gemma", monitors: [{ number: 1, width: 3840, height: 2160 }, { number: 2, width: 1920, height: 1080 }], monitor: 1,
  startsWithWindows: false, terminals: true, programs: [{ name: "KeePass", program: "keepass" }], open: [{ name: "Notepad", program: "notepad" }], speech: { keepMemory: false, threads: 2, rate: 115 }, restarting: false,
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
afterEach(() => { cleanup(); choose({ microphone: "", speaker: "", words: true, pause: 2000 }); vi.unstubAllGlobals(); });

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
  expect(choices.getState()).toEqual({ microphone: "", speaker: "", words: false, pause: 2000 });
  act(() => { window.dispatchEvent(new StorageEvent("storage", { key: "krystal:theme", newValue: "nord" })); });
  expect(document.documentElement.dataset.theme).toBe("nord");
});
