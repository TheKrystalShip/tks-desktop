import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { createExchange } from "../src/exchange.js";
import { Sides } from "../src/Sides.jsx";
import { createWaits, rowOf } from "../src/waits.js";

const NOW = new Date("2026-12-30T14:20:00Z");
const far = (more = {}) => ({ name: "Holiday videos.zip", kind: "download", detail: "Edge · 1.2 GB so far", state: "going", ...more });
const zip = (more = {}) => ({ id: "m_zip", conversationId: "c1", description: "the download", prompt: "Tell me it is finished.", source: "poll", once: true, createdAt: "2026-12-30T14:00:00Z", progress: far(), ...more });
const film = { ...zip(), id: "m_film", prompt: "Shut down the computer.", progress: far({ name: "kitchen.mp4", kind: "game", detail: "Steam · 18.4 of 29.6 GB", percent: 62 }) };
const bread = { ...zip(), id: "m_bread", description: "Take the bread out", source: "clock", progress: undefined, prompt: "", nextAt: "2026-12-30T14:45:00Z" };

let told;
let toPage;
let waits;
let client;
const app = { tell: (m) => told.push(m), listen: (heard) => { toPage = (m) => act(() => heard(m)); return () => {}; } };
const stand = (...monitors) => act(() => { waits.handles({ type: "monitors.updated", conversationId: "c1", monitors }); });
const rows = () => [...document.querySelectorAll(".wait")].map((r) => r.textContent);
const point = (over, row) => toPage({ kind: "point", over, row });
const pass = (ms) => act(() => { vi.advanceTimersByTime(ms); });

beforeEach(() => {
  vi.useFakeTimers({ now: NOW });
  vi.stubGlobal("ResizeObserver", class { observe() {} disconnect() {} });
  told = [];
  client = { monitors: vi.fn(() => Promise.resolve([])), stopMonitor: vi.fn(() => Promise.resolve(null)), resumeMonitor: vi.fn(() => Promise.resolve(null)) };
  waits = createWaits({ client, app, conversationId: "c1" });
  render(<Sides exchange={createExchange()} app={app} waits={waits} muted={false} />);
});
afterEach(() => { cleanup(); vi.useRealTimers(); vi.unstubAllGlobals(); });

it("has the number at the bubble while something is waited for, and the list for whoever points there, the soonest first", () => {
  expect(document.querySelector(".waiting")).toBeNull();
  stand(zip(), film, bread);
  expect(document.querySelector(".waiting").textContent).toBe("3");
  expect(told).toContainEqual({ kind: "waits", count: 3 });
  expect(rows()).toEqual([]);

  point("bubble");
  const [first, second, third] = rows();
  expect(first).toMatch(/^Take the bread out.*in 25 minutes$/);
  expect(second).toBe("kitchen.mp4Steam · 18.4 of 29.6 GBThen: Shut down the computer");
  expect(third).toBe("Holiday videos.zipEdge · 1.2 GB so far");
  expect(document.querySelectorAll(".wait__bar")).toHaveLength(1);
});

it("says at the cross what it ends, ends it at once, and brings it back until the card is left", () => {
  stand(zip());
  point("card", 0);
  expect(rows()[0]).toContain("Stop waiting. The download goes on.");
  fireEvent.click(screen.getByRole("button", { name: "Stop waiting for Holiday videos.zip" }));
  expect(client.stopMonitor).toHaveBeenCalledWith("m_zip");
  stand(zip({ endedAt: NOW.toISOString(), endedBecause: "stopped by the person" }));
  expect(document.querySelector(".waiting")).toBeNull();
  expect(rows()[0]).toContain("Not waiting for it any more");

  fireEvent.click(screen.getByRole("button", { name: "Undo" }));
  expect(client.resumeMonitor).toHaveBeenCalledWith("m_zip");
  stand(zip());
  expect(document.querySelector(".waiting").textContent).toBe("1");

  fireEvent.click(screen.getByRole("button", { name: "Stop waiting for Holiday videos.zip" }));
  stand(zip({ endedAt: NOW.toISOString(), endedBecause: "stopped by the person" }));
  point("");
  pass(300);
  point("bubble");
  expect(rows()).toEqual([]);
});

it("keeps a tick for what ended while nobody was there, and what follows it, until the person has looked", () => {
  const over = zip({ endedAt: NOW.toISOString(), endedBecause: "woke", progress: far({ state: "over", detail: "Finished, in Downloads", place: "/home/ana/Downloads/Holiday videos.zip" }) });
  stand(zip(), film);
  stand(over, film);
  expect(told).toContainEqual({ kind: "over" });
  toPage({ kind: "away", on: false });
  act(() => waits.away(false));
  expect(document.querySelector(".waiting--over")).toBeNull();

  stand(zip(), film);
  stand(over, film);
  act(() => waits.away(true));
  expect(document.querySelector(".waiting--over")).not.toBeNull();
  point("bubble");
  screen.getByText("While you were away");
  fireEvent.click(screen.getByRole("button", { name: "Show in folder" }));
  expect(told).toContainEqual({ kind: "act", text: "showFile", place: "/home/ana/Downloads/Holiday videos.zip" });
  point("");
  pass(300);
  expect(document.querySelector(".waiting").textContent).toBe("1");
});

it("lists what the app gets itself, whose cross ends the download, and leads to all of them where they do not fit", () => {
  stand(zip(), film, bread);
  act(() => waits.gets([{ id: "whisper", name: "Whisper small", how: "TKS Desktop · 210 of 488 MB", percent: 43 }]));
  point("card", 0);
  expect(rows()).toHaveLength(3);
  expect(rows()[0]).toContain("Stop the download");
  fireEvent.click(screen.getByRole("button", { name: "Stop Whisper small" }));
  expect(told).toContainEqual({ kind: "act", text: "stopGetting", place: "whisper" });
  fireEvent.click(screen.getByRole("button", { name: "All 4" }));
  expect(told).toContainEqual({ kind: "act", text: "waiting" });
});

it("has as many rows as the window has room for, and the rest behind the button that counts them", () => {
  const height = vi.spyOn(HTMLElement.prototype, "offsetHeight", "get").mockImplementation(function tall() { return 200 + 100 * this.querySelectorAll(".wait").length; });
  vi.stubGlobal("innerHeight", 420);
  stand(zip(), film, bread);
  point("bubble");
  expect(rows()).toHaveLength(2);
  expect(screen.getByRole("button", { name: "All 3" })).toBeTruthy();
  height.mockRestore();
});

it("tells what went another way, and lets a wait that ran out begin again", () => {
  expect(rowOf(zip({ progress: far({ state: "still" }) }))).toMatchObject({ state: "odd", how: "Edge · 1.2 GB so far · Stands still" });
  expect(rowOf(zip({ endedAt: NOW.toISOString(), endedBecause: "woke", progress: far({ state: "lost", detail: "Cancelled, or it failed" }) }))).toMatchObject({ state: "odd", act: null });
  expect(rowOf(zip({ endedAt: NOW.toISOString(), endedBecause: "expired" }))).toMatchObject({ state: "odd", act: { kind: "again" } });
  expect(rowOf(zip({ endedAt: NOW.toISOString(), endedBecause: "woke", progress: far({ state: "over", place: "steam://rungameid/7" }) })).act).toMatchObject({ kind: "play", label: "Play" });
});

it.each([
  ["Tell me it is finished.", ""],
  ["Shut down the computer.", "Shut down the computer"],
  ["The holiday videos are finished downloading. I will now open the letter to Ana.", "Open the letter to Ana"],
  ["Tell the person that the render is done, then shut down the computer.", "Shut down the computer"],
  ["Tell the person it is done and open the folder Downloads.", "Open the folder Downloads"],
])("reads out of the note %j what is done afterwards", (prompt, then) => expect(rowOf(zip({ prompt })).then).toBe(then));

it("ends what an earlier conversation still waited for", async () => {
  client.monitors.mockResolvedValueOnce([zip({ id: "old", conversationId: "c0" }), zip()]);
  await act(async () => waits.begin());
  expect(client.stopMonitor.mock.calls).toEqual([["old"]]);
});

it("waits for a message as for a download, says how often one came, and opens the program that sent it", () => {
  const alex = zip({ id: "m_alex", prompt: "Tell me what Alex wrote.", progress: far({ name: "Alex writes", kind: "message", detail: "Discord · Nothing yet" }) });
  expect(rowOf(alex)).toMatchObject({ icon: "message-circle", name: "Alex writes", how: "Discord · Nothing yet", then: "", state: "" });
  expect(rowOf({ ...alex, once: false }).how).toBe("Each time · Nothing yet");
  expect(rowOf({ ...alex, once: false, runs: [{ outcome: "woke" }, { outcome: "failed" }, { outcome: "woke" }] }).how).toBe("Each time · 2 so far");
  expect(rowOf({ ...alex, endedAt: "2026-12-30T14:32:00Z", endedBecause: "woke", progress: far({ name: "Alex wrote", kind: "message", detail: "Discord · On my way", state: "over", place: "program:discord" }) }))
    .toMatchObject({ icon: "check", name: "Alex wrote", state: "over", act: { kind: "open", label: "Open", place: "program:discord" } });
  stand(alex);
  point("card", 0);
  expect(rows()[0]).toBe("Alex writesStop waiting");
});

it("has a sign for each sort of thing, and a bar only where the end of it is known", () => {
  const of = (kind, more = {}) => rowOf(zip({ progress: far({ name: "X", kind, detail: "Y", ...more }) }));
  expect(["command", "program", "window", "attention", "playing", "call", "person", "file", "drive", "headset", "battery", "internet", "printing"].map((k) => of(k).icon))
    .toEqual(["terminal", "app-window", "app-window", "bell-ring", "circle-play", "phone", "user", "folder", "usb", "headphones", "battery-charging", "wifi", "printer"]);
  expect(of("playing", { percent: 74 }).percent).toBe(74);
  expect(rowOf({ ...zip(), endedAt: "2026-12-30T14:36:00Z", endedBecause: "woke", progress: far({ name: "Setup closed", kind: "window", detail: "", state: "over" }) })).toMatchObject({ name: "Setup closed", act: null, state: "over" });
});

it("opens a drive that came, and shows a file that did in its folder", () => {
  const over = (kind, place) => rowOf(zip({ endedAt: NOW.toISOString(), endedBecause: "woke", progress: far({ name: "X", kind, detail: "Y", state: "over", place }) })).act;
  expect(over("drive", "E:\\")).toMatchObject({ kind: "open", label: "Open", place: "E:\\" });
  expect(over("file", "/home/ana/Scans/Scan 12.pdf")).toMatchObject({ kind: "show", label: "Show in folder" });
});

it("says of a printer that stands still that only the waiting ends, and nothing of a download", () => {
  stand(zip({ progress: far({ name: "Printing ends", kind: "printing", detail: "1 document left · The printer is out of paper", state: "still" }) }));
  point("card");
  expect(rows()[0]).toContain("The printer is out of paper · Stands still");
  point("card", 0);
  expect(rows()[0]).toBe("Printing endsStop waiting");
});
