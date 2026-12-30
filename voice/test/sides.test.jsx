import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { act, cleanup, render, screen } from "@testing-library/react";
import { createExchange, END_MS, lasting, READ_MS, SAID_MS, THINK_MS } from "../src/exchange.js";
import { Sides } from "../src/Sides.jsx";

let told;
let toPage;
let exchange;
const app = { tell: (m) => told.push(m), listen: (heard) => { toPage = (m) => act(() => heard(m)); return () => {}; } };
const side = (which) => document.querySelector(`.side--${which}`)?.textContent ?? "";
const pass = (ms) => act(() => { vi.advanceTimersByTime(ms); });
const tell = (what) => act(() => { what(); });
const CALENDAR = [{ content: "Reply", status: "completed" }, { content: "Calendar", status: "in_progress" }];

beforeEach(() => {
  vi.useFakeTimers();
  vi.stubGlobal("ResizeObserver", class { observe() {} disconnect() {} });
  told = [];
  exchange = createExchange();
  render(<Sides exchange={exchange} app={app} muted={false} />);
});
afterEach(() => { cleanup(); vi.useRealTimers(); vi.unstubAllGlobals(); });

it("shows what is heard quietly while it is open, whole after, and lets it give way to what is done about it", () => {
  tell(() => exchange.heard("Tell Marta that", true, "anew"));
  expect(document.querySelector(".side__words--open")).not.toBeNull();
  tell(() => exchange.heard("Tell Marta that Saturday works.", false, "anew"));
  expect(side("you")).toBe("Tell Marta that Saturday works.");
  expect(document.querySelector(".side__words--open")).toBeNull();

  tell(() => { exchange.begins(); exchange.does({ label: "Click Reply", at: "Inbox" }, []); });
  expect(side("it")).toBe("Click Reply · Inbox");
  expect(side("you")).not.toBe("");
  pass(READ_MS);
  expect(side("you")).toBe("");
});

it("shows the sentence being said in place of the step, and leaves once it was said", () => {
  tell(() => { exchange.begins(); exchange.does({ label: "Type", at: "" }, []); exchange.says("It is done."); });
  expect(side("it")).toBe("It is done.");
  tell(() => { exchange.ends("It is done."); exchange.said(); });
  pass(SAID_MS);
  expect(side("it")).toBe("");
});

it("has one segment for each part of the assistant's own list, and none without a list", () => {
  tell(() => { exchange.begins(); exchange.does({ label: "Open Calendar", at: "" }, []); });
  expect(screen.queryByRole("progressbar")).toBeNull();
  tell(() => exchange.does({ label: "Open Calendar", at: "" }, CALENDAR));
  expect(screen.getByRole("progressbar").getAttribute("aria-valuenow")).toBe("1");
  expect(screen.getByRole("progressbar").getAttribute("aria-valuemax")).toBe("2");
});

it("keeps why the assistant cannot answer in a card, with what can be done, until something is", () => {
  tell(() => { exchange.heard("Move the invoice.", false, "anew"); exchange.begins(); exchange.ends(""); });
  tell(() => exchange.cannot({ words: "Claude Code is not signed in", acts: [{ id: "signIn", label: "Sign in" }, { id: "local", label: "Use Gemma 4 12B" }] }));
  pass(60_000);
  screen.getByText("Move the invoice.");
  screen.getByText("Claude Code is not signed in");
  act(() => screen.getByRole("button", { name: "Use Gemma 4 12B" }).click());
  expect(told).toContainEqual({ kind: "act", text: "local" });

  tell(() => exchange.begins());
  expect(screen.queryByText("Claude Code is not signed in")).toBeNull();
});

it("says after a stop how much was done, and for a while", () => {
  tell(() => { exchange.begins(); exchange.does({ label: "Type", at: "" }, CALENDAR); exchange.stopped(); });
  expect(side("it")).toBe("Stopped, 1 of 2 done");
  pass(END_MS);
  expect(side("it")).toBe("");
});

it("brings the last exchange back while the bubble is pointed at, and keeps it on the way to its button", () => {
  tell(() => { exchange.heard("What time is it?", false, "anew"); exchange.begins(); exchange.ends("Ten past four."); });
  toPage({ kind: "point", over: "bubble" });
  expect(screen.getByText("What time is it?")).toBeTruthy();
  expect(screen.getByText("Ten past four.")).toBeTruthy();

  toPage({ kind: "point", over: "" });
  pass(100);
  toPage({ kind: "point", over: "card" });
  pass(1000);
  document.elementFromPoint = () => screen.getByRole("button", { name: "Copy" });
  toPage({ kind: "press", x: 5, y: 5 });
  expect(told).toContainEqual({ kind: "copy", text: "Ten past four." });
  expect(screen.getByRole("button", { name: "Copied" })).toBeTruthy();

  toPage({ kind: "point", over: "" });
  pass(300);
  expect(screen.queryByRole("button")).toBeNull();
});

it("shows how to stop while it works", () => {
  tell(() => { exchange.heard("Reply to Marta.", false, "anew"); exchange.begins(); exchange.does({ label: "Click Reply", at: "" }, []); });
  toPage({ kind: "point", over: "bubble" });
  expect(screen.getByText("Click Reply")).toBeTruthy();
  expect(screen.getAllByText("Esc")).toHaveLength(2);
});

it("is seen through while the mouse is on a side", () => {
  tell(() => exchange.heard("Open Slack.", false, "anew"));
  toPage({ kind: "point", over: "side" });
  expect(document.querySelector(".sides--through")).not.toBeNull();
});

it("shows the words as they are spoken, after those said before, and nothing of a sound that was no word", () => {
  const open = () => !!document.querySelector(".side--you .side__words--open");
  tell(() => exchange.hearing("Tell Marta"));
  expect([side("you"), open()]).toEqual(["Tell Marta", true]);
  tell(() => exchange.heard("Tell Marta that Saturday works", true, "anew"));
  tell(() => exchange.hearing("and put it"));
  expect(side("you")).toBe("Tell Marta that Saturday works and put it");
  tell(() => exchange.hearing(""));
  expect(side("you")).toBe("Tell Marta that Saturday works");
  tell(() => exchange.heard("and put it in my calendar.", false, "more"));
  expect([side("you"), open()]).toEqual(["Tell Marta that Saturday works and put it in my calendar.", false]);

  tell(() => { exchange.unheard(); exchange.hearing("hm"); });
  tell(() => exchange.hearing(""));
  expect(document.querySelector(".side--you")).toBeNull();
});

it("shows a word plainly once two readings in a row have it, and quietly again when a later one does not", () => {
  const unsure = () => [...document.querySelectorAll(".side--you .side__word--unsure")].map((e) => e.textContent).join(" ");
  tell(() => exchange.hearing("Tell Mark"));
  expect(unsure()).toBe("Tell Mark");
  tell(() => exchange.hearing("Tell Marta that."));
  expect(unsure()).toBe("Marta that.");
  tell(() => exchange.hearing("tell Marta that Saturday works"));
  expect(unsure()).toBe("Saturday works");
  tell(() => exchange.hearing("Tell Martin that Saturday works"));
  expect(unsure()).toBe("Martin that Saturday works");

  tell(() => exchange.heard("Tell Marta that Saturday works", true, "anew"));
  expect(unsure()).toBe("");
  tell(() => exchange.hearing("and put"));
  expect(unsure()).toBe("and put");
  tell(() => exchange.heard("and put it in my calendar.", false, "more"));
  expect(unsure()).toBe("");
});

it("has the speaker and the stop at the bubble's foot for whoever points at it, and the speaker for as long as it is silent", () => {
  const button = (name) => screen.queryByRole("button", { name });
  tell(() => { exchange.begins(); exchange.does({ label: "Type", at: "" }, []); });
  expect([button("Quiet"), button("Stop")]).toEqual([null, null]);
  toPage({ kind: "point", over: "bubble" });
  expect(button("Quiet")).not.toBeNull();
  expect(Object.keys(told.findLast((m) => m.kind === "shown"))).toEqual(["kind", "sides", "card", "voice", "stop", "crosses"]);
  toPage({ kind: "point", over: "stop" });
  expect(button("Stop").className).toContain("foot--hot");
  tell(() => exchange.ends("Done."));
  expect(button("Stop"), "there is nothing to stop").toBeNull();
  toPage({ kind: "point", over: "" });
  pass(5000);
  expect(button("Quiet")).toBeNull();

  cleanup();
  const pressed = vi.fn();
  render(<Sides exchange={exchange} app={app} muted={false} quiet onQuiet={pressed} />);
  act(() => button("Speak").click());
  expect(pressed).toHaveBeenCalledTimes(1);
});

it("follows what is written while nobody hears it, and leaves it as long as it takes to read", () => {
  tell(() => { exchange.begins(); exchange.writes("## The **invoice** is in [Invoices](file:///x)."); });
  expect(side("it")).toBe("The invoice is in Invoices.");
  expect(document.querySelector(".side--written")).not.toBeNull();
  const long = Array.from({ length: 200 }, (_, i) => `word${i}`).join(" ");
  tell(() => { exchange.writes(long); exchange.ends(long); exchange.said(); exchange.wrote(); });
  expect(side("it").endsWith("word199")).toBe(true);
  expect(side("it").length).toBeLessThanOrEqual(400);
  pass(SAID_MS + 5000);
  expect(side("it")).not.toBe("");
  pass(15_000);
  expect(side("it")).toBe("");
});

it("says what keeps the assistant busy to whoever points at the bubble, and to nobody else", () => {
  tell(() => exchange.busy({ words: "Indexing your files, about 2 min left", acts: [{ id: "stopIndexing", label: "Stop indexing" }] }));
  expect(screen.queryByText(/Indexing your files/)).toBeNull();
  toPage({ kind: "point", over: "bubble" });
  screen.getByText("Indexing your files, about 2 min left");
  act(() => screen.getByRole("button", { name: "Stop indexing" }).click());
  expect(told).toContainEqual({ kind: "act", text: "stopIndexing" });

  tell(() => exchange.busy(null));
  expect(screen.queryByText(/Indexing your files/)).toBeNull();
});

it("says that the screen is recorded for as long as it is, in place of the step", () => {
  tell(() => { exchange.begins(); exchange.does({ label: "Capture a video", at: "Lake Sailing" }, []); exchange.records(true); });
  expect(side("it")).toBe("Recording");
  tell(() => exchange.records(false));
  expect(side("it")).toBe("Capture a video · Lake Sailing");
});

it("has a still of what was captured under the bubble until the next request, which opens it and shows it in its folder", () => {
  tell(() => { exchange.heard("Take a recording of this.", false, "anew"); exchange.begins(); });
  tell(() => { exchange.captured({ name: "Lake Sailing.mp4", still: "data:image/png;base64,AA==", detail: "3 s, 1.8 MB", plays: true }); exchange.ends("Saved in your videos."); });
  toPage({ kind: "point", over: "bubble" });
  screen.getByText("3 s, 1.8 MB");
  act(() => screen.getByRole("button", { name: "Play Lake Sailing.mp4" }).click());
  act(() => screen.getByRole("button", { name: "Show in folder" }).click());
  expect(told.filter((m) => m.kind === "act").map((m) => m.text)).toEqual(["openCapture", "showCapture"]);

  tell(() => { exchange.heard("Thanks.", false, "anew"); exchange.begins(); exchange.ends("You are welcome."); });
  expect(screen.queryByText("3 s, 1.8 MB")).toBeNull();
});

it("says that it thinks once that takes a while, beside what was heard, and until it does or says something", () => {
  tell(() => { exchange.heard("Which train is best?", false, "anew"); exchange.begins(); });
  pass(THINK_MS - 1);
  expect(side("it")).toBe("");
  pass(1);
  expect([side("you"), side("it")]).toEqual(["Which train is best?", "Thinking"]);

  tell(() => exchange.does({ label: "Open Trains", at: "" }, []));
  expect(side("it")).toBe("Open Trains");
  // The step is over: it stands until the next thought is a long one.
  tell(() => exchange.does(null, []));
  expect(side("it")).toBe("Open Trains");
  pass(THINK_MS);
  expect(side("it")).toBe("Thinking");
  tell(() => { exchange.does(null, [], "The 11:05."); exchange.says("The 11:05."); });
  pass(THINK_MS);
  expect(side("it")).toBe("The 11:05.");
});

it("shows whoever points at it the thought as it is written, and how long it takes", () => {
  tell(() => { exchange.heard("Which train is best?", false, "anew"); exchange.begins(); exchange.does(null, [], "", "Six trains"); });
  toPage({ kind: "point", over: "bubble" });
  expect(document.querySelector(".thoughts").textContent).toBe("ThinkingSix trains");
  pass(3000);
  tell(() => exchange.does(null, [], "", "Six trains on Saturday."));
  expect(document.querySelector(".thoughts").textContent).toBe("Thinking · 3 sSix trains on Saturday.");
  // The turn's thoughts are one text: the next one begins where this one ended.
  tell(() => { exchange.does({ label: "Open Trains", at: "" }, CALENDAR, "", "Six trains on Saturday."); });
  expect(document.querySelector(".thoughts")).toBeNull();
  tell(() => { exchange.does(null, CALENDAR, "", "Six trains on Saturday."); exchange.does(null, CALENDAR, "", "Six trains on Saturday.One is direct."); });
  expect(document.querySelector(".thoughts").textContent).toBe("ThinkingOne is direct.");
  expect(screen.getByText("Calendar")).toBeTruthy();
});

it("keeps the thoughts behind one line above the answer, which opens and copies them, until the next request", () => {
  tell(() => { exchange.heard("Which train is best?", false, "anew"); exchange.begins(); exchange.does(null, [], "", "Six trains."); });
  pass(4000);
  tell(() => { exchange.does({ label: "Open Trains", at: "" }, [], "", "Six trains."); exchange.does(null, [], "", "Six trains."); });
  pass(5000);
  tell(() => { exchange.does(null, [], "", "Six trains.One is direct."); exchange.does(null, [], "The 11:05.", "Six trains.One is direct."); exchange.ends("The 11:05."); });
  toPage({ kind: "point", over: "bubble" });
  expect(screen.queryByText("Six trains.")).toBeNull();
  act(() => screen.getByRole("button", { name: "Thought for 9 s" }).click());
  expect([...document.querySelectorAll(".thoughts__all p")].map((p) => p.textContent)).toEqual(["Six trains.", "One is direct."]);
  expect(screen.queryByText("The 11:05.")).toBeNull();
  act(() => screen.getByRole("button", { name: "Copy" }).click());
  expect(told).toContainEqual({ kind: "copy", text: "Six trains.\n\nOne is direct." });
  act(() => screen.getByRole("button", { name: "Thought for 9 s" }).click());
  expect(screen.getByText("The 11:05.")).toBeTruthy();

  act(() => screen.getByRole("button", { name: "Thought for 9 s" }).click());
  tell(() => { exchange.begins(); exchange.ends("Yes."); });
  expect(screen.getByText("Yes.")).toBeTruthy();
  expect(screen.queryByRole("button", { name: /Thought for/ })).toBeNull();
});

it("keeps what it thought when it is stopped", () => {
  tell(() => { exchange.heard("Which train is best?", false, "anew"); exchange.begins(); exchange.does(null, [], "", "I close this window."); });
  pass(2000);
  tell(() => exchange.stopped());
  pass(10_000);
  toPage({ kind: "point", over: "bubble" });
  expect(screen.getByRole("button", { name: "Thought for 2 s" })).toBeTruthy();
});

it("writes how long something lasted in seconds, and from a minute on in minutes", () => {
  expect([1, 59, 60, 80].map(lasting)).toEqual(["1 s", "59 s", "1 min", "1 min 20 s"]);
});
