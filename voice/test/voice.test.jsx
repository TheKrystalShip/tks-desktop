import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { act, cleanup, render, waitFor } from "@testing-library/react";
import { chatAudio } from "@thekrystalship/krystal-chat";
import { assistantSays } from "@thekrystalship/krystal-chat/lib/acpSays";
import { Voice } from "../src/Voice.jsx";
import { choices, choose } from "../src/choices.js";

// The microphone is the listener's: what the page hands it is what is under test, and a test speaks through it.
let mic;
vi.mock("@thekrystalship/krystal-chat", async (original) => ({
  ...(await original()),
  armAudio: () => Promise.resolve(true),
  useHandsFree: (options) => { mic = options; return { state: options.enabled ? "listening" : "off", level: () => 0, echoCancelled: true }; },
}));

let told;
let toPage;
const app = { tell: (m) => told.push(m), listen: (heard) => { toPage = (m) => act(async () => heard(m)); return () => {}; } };

// An assistant that hears and speaks. Its turns stay open until a test ends them.
function assistant() {
  let push;
  let sessions = 0;
  const turns = new Map();
  return {
    events: ({ onEvent }) => { push = onEvent; onEvent({ type: "hello" }); return new Promise(() => {}); },
    emit: (e) => act(async () => push(e)),
    voice: () => Promise.resolve(null),
    openVoice: vi.fn((body) => Promise.resolve({ sessionId: "s" + ++sessions, speak: body.speak, conversationId: body.conversationId, commands: [] })),
    closeVoice: vi.fn(() => Promise.resolve(null)),
    utterance: vi.fn(),
    say: vi.fn(() => Promise.resolve(new Blob(["sound"]))),
    follow: vi.fn((id, { onMessage }) => new Promise((done) => { turns.set(id, { onMessage, done }); })),
    tell: (id, message) => act(async () => turns.get(id).onMessage(message)),
    turn: (id, ...said) => act(async () => { const t = turns.get(id); said.forEach(t.onMessage); t.done(); }),
  };
}

const state = () => told.filter((m) => m.kind === "state").at(-1);
const begun = async () => {
  const client = assistant();
  render(<Voice client={client} app={app} />);
  await waitFor(() => expect(state()).toMatchObject({ state: "listening", muted: false }));
  return client;
};
const said = (client, outcome) => {
  client.utterance.mockResolvedValueOnce({ utteranceId: "u" + Math.random(), heard: "x", ...outcome });
  return act(async () => { await mic.session.onUtterance(new ArrayBuffer(8)); });
};

beforeEach(() => {
  vi.stubGlobal("localStorage", { getItem: () => null, setItem() {} });
  vi.stubGlobal("ResizeObserver", class { observe() {} disconnect() {} });
  told = [];
  vi.spyOn(chatAudio, "playClip").mockResolvedValue(undefined);
  vi.spyOn(chatAudio, "stop");
  vi.spyOn(chatAudio, "duck").mockImplementation(() => {});
  vi.spyOn(chatAudio, "restore").mockImplementation(() => {});
});
afterEach(() => { cleanup(); choose({ quiet: false, said: {}, aloud: true }); vi.restoreAllMocks(); vi.unstubAllGlobals(); });

it("listens from the start, in a session that speaks", async () => {
  const client = await begun();

  expect(client.openVoice).toHaveBeenCalledTimes(1);
  expect(client.openVoice).toHaveBeenCalledWith(expect.objectContaining({ speak: true }));
});

it("stops the microphone and not the session when muted, and listens again when unmuted", async () => {
  const client = await begun();

  await toPage({ kind: "mute", muted: true });
  expect(mic.enabled).toBe(false);
  expect(state()).toMatchObject({ state: "off", muted: true });
  expect(client.closeVoice).not.toHaveBeenCalled();

  await toPage({ kind: "mute", muted: false });
  expect(state()).toMatchObject({ state: "listening", muted: false });
  expect(client.openVoice).toHaveBeenCalledTimes(1);
});

it("lowers the voice as the person begins to speak over it, brings it back for a cough and stops it for words", async () => {
  const client = await begun();
  vi.spyOn(chatAudio, "playing").mockReturnValue(true);

  act(() => mic.session.onOnset());
  expect(chatAudio.duck).toHaveBeenCalledTimes(1);
  expect(state().talking).toBe(true);
  act(() => mic.session.onSpeechEnd());
  await said(client, { became: "empty" });
  expect(chatAudio.restore).toHaveBeenCalledTimes(1);
  expect(chatAudio.stop).not.toHaveBeenCalled();

  act(() => mic.session.onOnset());
  await said(client, { became: "steer" });
  expect(chatAudio.stop).toHaveBeenCalled();
});

it("is muted by a spoken close, and opens a new session when unmuted", async () => {
  const client = await begun();

  await said(client, { became: "close", say: "Okay." });
  expect(state()).toMatchObject({ state: "off", muted: true });
  expect(client.openVoice).toHaveBeenCalledTimes(1);

  await toPage({ kind: "mute", muted: false });
  await waitFor(() => expect(client.openVoice).toHaveBeenCalledTimes(2));
});

it("is muted by voice with the microphone open for the word that opens it, and through a session that was lost", async () => {
  const client = await begun();

  await said(client, { became: "mute" });
  expect(state()).toMatchObject({ state: "listening", muted: true, talking: false });
  await client.emit({ type: "voice.closed", sessionId: "s1", reason: "gone" });
  await waitFor(() => expect(client.openVoice).toHaveBeenCalledTimes(2));
  await waitFor(() => expect(state()).toMatchObject({ state: "listening", muted: true }));

  await said(client, { became: "muted", heard: "" });
  expect(client.utterance).toHaveBeenLastCalledWith(expect.any(ArrayBuffer), { muted: true });
  await said(client, { became: "unmute" });
  expect(state()).toMatchObject({ state: "listening", muted: false });

  // A click on a bubble muted by voice opens the microphone.
  await said(client, { became: "mute" });
  await toPage({ kind: "mute", muted: false });
  expect(state()).toMatchObject({ state: "listening", muted: false });
});

it("opens the session again when the assistant lost it", async () => {
  const client = await begun();

  await client.emit({ type: "voice.closed", sessionId: "s1", reason: "gone" });

  await waitFor(() => expect(client.openVoice).toHaveBeenCalledTimes(2));
  await waitFor(() => expect(state().state).toBe("listening"));
});

it("silences the voice on the emergency stop", async () => {
  await begun();
  chatAudio.stop.mockClear();

  await toPage({ kind: "hush" });

  expect(chatAudio.stop).toHaveBeenCalled();
});

it("says aloud what a screen would have shown: a question and its choices, and a turn that failed", async () => {
  const client = await begun();
  const { conversationId } = client.openVoice.mock.calls[0][0];

  await client.emit({ type: "turn.started", turnId: "t1", conversationId });
  const says = assistantSays("t1");
  await client.turn("t1", says.questioned("q", [{ question: "Which letter?", options: [{ label: "The first" }, { label: "The second" }] }]), says.ended());
  await waitFor(() => expect(client.say).toHaveBeenCalledWith("Which letter? The first, or The second", expect.anything()));

  await client.emit({ type: "turn.started", turnId: "t2", conversationId });
  await client.turn("t2", assistantSays("t2").broke("assistant_failed", "no"));
  expect(told).toContainEqual({ kind: "failed" });
  await toPage({ kind: "cannot", failed: true });
  await waitFor(() => expect(client.say).toHaveBeenLastCalledWith(expect.stringContaining("something went wrong"), expect.anything()));
});

it("says why the assistant cannot answer, and tells the app that it stands so until something is done about it", async () => {
  const client = await begun();
  const { conversationId } = client.openVoice.mock.calls[0][0];
  await client.emit({ type: "turn.started", turnId: "t1", conversationId });
  expect(state()).toMatchObject({ working: true, stuck: false });
  await client.turn("t1", assistantSays("t1").broke("assistant_failed", "no"));

  await toPage({ kind: "cannot", failed: true, words: "Claude Code is not signed in", acts: [{ id: "signIn", label: "Sign in" }] });
  await waitFor(() => expect(client.say).toHaveBeenLastCalledWith("Claude Code is not signed in", expect.anything()));
  expect(state()).toMatchObject({ working: false, stuck: true });

  await toPage({ kind: "cannot" });
  expect(state()).toMatchObject({ stuck: false });
  expect(client.say).toHaveBeenCalledTimes(1);
});

it("shows what it heard and the step it is at, with the window the step names", async () => {
  const client = await begun();
  const { conversationId } = client.openVoice.mock.calls[0][0];
  const side = (which) => document.querySelector(`.side--${which}`)?.textContent ?? "";

  await said(client, { became: "turn", heard: "Reply to Marta.", turnId: "t1" });
  expect(side("you")).toBe("Reply to Marta.");
  await client.emit({ type: "turn.started", turnId: "t1", conversationId });
  await client.tell("t1", { method: "session/update", params: { sessionId: conversationId, update: {
    sessionUpdate: "tool_call_update", toolCallId: "c1", name: "click", title: "Click Reply", status: "in_progress", rawInput: { target: "Reply", window: "Inbox" } } } });
  expect(side("it")).toBe("Click Reply · Inbox");

  await toPage({ kind: "hush" });
  expect(side("it")).toBe("Stopped");
  await client.turn("t1", assistantSays("t1").ended());
  expect(side("it")).toBe("Stopped");
});

it("falls silent when it is told to, goes on writing, and has its voice back when it is told so", async () => {
  const client = await begun();
  expect(client.openVoice.mock.calls[0][0].words).toEqual({ quiet: ["Quiet", "Be quiet", "Quiet please"], speak: ["Speak", "You can speak", "Speak to me"] });
  const conversationId = client.openVoice.mock.calls[0][0].conversationId;
  await client.emit({ type: "turn.started", conversationId, turnId: "t1" });

  await said(client, { became: "quiet" });
  expect(choices.getState().quiet).toBe(true);
  expect(chatAudio.stop).toHaveBeenCalled();
  await client.tell("t1", assistantSays("t1").wrote("It is moved."));
  expect(document.querySelector(".side--it").textContent).toBe("It is moved.");
  expect(state().saying).toBe(false);
  await said(client, { became: "repeat", say: "Again." });
  expect(client.say).not.toHaveBeenCalled();

  await said(client, { became: "speak" });
  expect(choices.getState().quiet).toBe(false);
  await said(client, { became: "answer", say: "Yes." });
  expect(client.say).toHaveBeenCalledTimes(1);
});

it("opens its session anew with the words the person chose", async () => {
  const client = await begun();
  act(() => choose({ said: { mute: "Cover your ears", quiet: "Shush" } }));
  await waitFor(() => expect(client.openVoice).toHaveBeenCalledTimes(2));
  expect(client.openVoice.mock.calls[1][0].words).toMatchObject({ mute: ["Cover your ears"], quiet: ["Shush"] });
});

it("writes what it waited for in place of saying it, where the person has it on the screen alone", async () => {
  const client = await begun();
  const { conversationId } = client.openVoice.mock.calls[0][0];
  const wake = async (turnId) => {
    await client.emit({ type: "turn.started", turnId, conversationId, unattended: true, source: { kind: "monitor", title: "The download" } });
    await client.tell(turnId, assistantSays(turnId).wrote("It is finished."));
  };
  const written = () => document.querySelector(".side--written")?.textContent;

  await wake("t1");
  expect(written()).toBeUndefined();
  await client.turn("t1", assistantSays("t1").ended());

  act(() => choose({ aloud: false }));
  await wake("t2");
  expect(written()).toBe("It is finished.");
  await client.turn("t2", assistantSays("t2").ended());

  await client.emit({ type: "turn.started", turnId: "t3", conversationId });
  await client.tell("t3", assistantSays("t3").wrote("You asked for this."));
  expect(written()).not.toBe("You asked for this.");
});
