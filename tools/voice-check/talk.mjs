// Talks to the voice page and says what came of it: talk.mjs <playwright> <front> <file that has the harness started again>
import { existsSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";

const [playwright, front, restart] = process.argv.slice(2);
const { chromium } = createRequire(import.meta.url)(playwright);
const wait = (ms) => new Promise((done) => setTimeout(done, ms));
const until = async (what, holds, ms = 30000) => {
  for (const end = Date.now() + ms; Date.now() < end; await wait(100)) if (await holds()) return;
  throw new Error(`not within ${ms / 1000} s: ${what}`);
};

const browser = await chromium.launch({ args: ["--autoplay-policy=no-user-gesture-required"] });
const page = await browser.newPage();
const told = [];
await page.exposeFunction("tellCheck", (message) => { told.push({ at: Date.now(), ...message }); });
await page.addInitScript(() => {
  const listeners = [];
  // The app that holds the page, and a microphone that hears what the check plays into it.
  window.chrome = { webview: { postMessage: (m) => window.tellCheck(m), addEventListener: (_, heard) => { listeners.push(heard); }, removeEventListener() {} } };
  window.toPage = (data) => listeners.forEach((heard) => heard({ data }));
  const audio = new AudioContext(), microphone = audio.createMediaStreamDestination();
  navigator.mediaDevices.getUserMedia = async () => {
    await audio.resume();
    const stream = microphone.stream.clone();
    // It hears none of the page's own sound, as a microphone whose echo is cancelled does. The page listens while it talks only to such a one.
    for (const track of stream.getAudioTracks()) track.getSettings = () => ({ echoCancellation: true });
    return stream;
  };
  window.speak = async (base64) => {
    const source = audio.createBufferSource();
    source.buffer = await audio.decodeAudioData(Uint8Array.from(atob(base64), (c) => c.charCodeAt(0)).buffer);
    source.connect(microphone);
    await new Promise((done) => { source.onended = done; source.start(); });
  };
});
page.on("pageerror", (e) => console.log("  page error:", e.message));

const state = () => told.findLast((m) => m.kind === "state") ?? {};
const talks = (within = 600) => told.some((m) => m.kind === "level" && m.level > 0.01 && Date.now() - m.at < within);
const say = async (words) => {
  const sound = await fetch(front + "/speech/say", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ text: words, format: "wav" }) });
  if (!sound.ok) throw new Error(`the sentence could not be made: ${sound.status} ${await sound.text()}`);
  await page.evaluate((b) => window.speak(b), Buffer.from(await sound.arrayBuffer()).toString("base64"));
  return Date.now();
};
const turns = async () => {
  const { conversations } = await (await fetch(front + "/conversations")).json();
  return (await Promise.all(conversations.map(async (c) => (await (await fetch(`${front}/conversations/${encodeURIComponent(c.id)}`)).json()).entries))).flat();
};
const answered = async (words, expected) => {
  const spoken = await say(words);
  await until("the answer is spoken", () => talks());
  const after = told.find((m) => m.kind === "level" && m.level > 0.01 && m.at > spoken).at - spoken;
  await until("the answer comes to its end", () => !talks(1500), 60000);
  const said = (await turns()).some((t) => expected.test(JSON.stringify(t)));
  if (!said) throw new Error(`no turn holds ${expected}`);
  return `spoken ${(after / 1000).toFixed(1)} s after the question`;
};

let failed = 0;
const only = process.env.CHECKS_ONLY;
const step = async (name, run) => {
  if (only && !name.includes(only) && name !== "the page listens") return;
  try { console.log(`✓ ${name}: ${await run()}`); }
  catch (e) { failed++; console.log(`✗ ${name}: ${e.message}`); }
};

await page.goto(front);
await step("the page listens", async () => { await until("it listens", () => state().state === "listening"); return "ready"; });
await step("a question is answered aloud", () => answered("What is the capital of France?", /Paris/));
await step("the assistant uses its tool", () => answered("Whose computer is this? Please look it up.", /what_time/));
await step("it thinks first when it is to, and the card has what it thought", async () => {
  // As the settings page stores it, and as the app says where the mouse is.
  const thinks = (on) => page.evaluate((think) => {
    const key = "tks-desktop:choices";
    localStorage.setItem(key, JSON.stringify({ ...JSON.parse(localStorage.getItem(key) || "{}"), think }));
    window.dispatchEvent(new StorageEvent("storage", { key }));
  }, on);
  await thinks(true);
  await wait(500);
  await say("Is an apple cheaper for forty cents or in a bag of four for one euro fifty?");
  await page.evaluate(() => window.toPage({ kind: "point", over: "bubble" }));
  await until("the thought is seen as it is written", () => page.locator(".thoughts__live").isVisible());
  await until("the answer is spoken", () => talks(), 60000);
  await until("the answer comes to its end", () => !talks(1500), 60000);
  await page.locator(".thoughts__fold").click();
  const [line, all] = [await page.locator(".thoughts__fold").innerText(), await page.locator(".thoughts__all").innerText()];
  await page.evaluate(() => window.toPage({ kind: "point", over: "" }));
  await thinks(false);
  return `"${line}", ${all.length} characters`;
});
await step("talking over it silences it", async () => {
  await say("Tell me a long story about a lighthouse keeper.");
  await until("the story is told", () => talks());
  await wait(3000);
  if (!talks()) throw new Error("the story was over before it was interrupted");
  const spoken = await say("Stop.");
  await until("it is silent", () => !talks(800), 10000);
  return `silent ${((told.findLast((m) => m.kind === "level" && m.level > 0.01).at - spoken) / 1000).toFixed(1)} s after "Stop"`;
});
await step("Mute and Unmute by voice", async () => {
  await say("Mute.");
  await until("it is muted", () => state().muted, 10000);
  const before = (await turns()).length;
  await say("What is the capital of Spain?");
  await wait(4000);
  if ((await turns()).length !== before) throw new Error("it answered while it was muted");
  await say("Unmute.");
  await until("it hears again", () => !state().muted, 10000);
  return "nothing was answered in between";
});
await step("the harness starts again under the page", async () => {
  writeFileSync(restart, "");
  await until("the harness is back", () => !existsSync(restart), 60000);
  // The page has its session again within a few seconds of it, and says nothing when it has.
  await wait(6000);
  await until("it listens again", () => state().state === "listening");
  return answered("What is the capital of Italy?", /Rome/);
});
for (const line of told.filter((m) => m.kind === "log")) console.log("  log:", line.text);
await browser.close();
process.exit(failed ? 1 : 0);
