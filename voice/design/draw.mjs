// Draws the sheets of the design canvas that show the app as it is: draw.mjs [--live <canvas.json>] [--only <id>,<id>]
//   It builds the pages the app has, brings them into every state of `states/`, and writes what then stands in them as sheets to out/project, with a picture of each in out/preview.
//   --live is the canvas's own index as it was read just now: the sheets are entered there and everything else in it stays. See README.md for how they get onto the canvas.
import { createServer } from "node:http";
import { existsSync, mkdirSync, readFileSync, readdirSync, statSync, writeFileSync, writeSync } from "node:fs";
import { createRequire } from "node:module";
import { dirname, extname, join } from "node:path";
import process from "node:process";
import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import postcss from "postcss";
import { build } from "vite";
import { ask, nameOf, paint } from "./bubble.mjs";
import { APP, WIDTH, page, sheet, start, wideOf } from "./sheet.mjs";
import { FEATURES, OPEN, PAGES } from "./states/index.js";

const here = dirname(fileURLToPath(import.meta.url)), repo = join(here, "../.."), out = join(here, "out"), project = join(out, "project"), preview = join(out, "preview");
const { chromium } = createRequire(import.meta.url)(process.env.PLAYWRIGHT_DIR || join(repo, "../scripts/visual-harness/node_modules/playwright"));
/** Where the pictures are of who sits in the bubble. The program everybody can download has none. */
const AVATARS = join(repo, "../kgsm-docs/plans/outside-agents-avatars");
const arg = (name) => { const i = process.argv.indexOf(`--${name}`); return i < 0 ? "" : process.argv[i + 1]; };
const only = arg("only").split(",").filter(Boolean);
/** The moment every frame is of. */
const NOW = new Date("2026-12-30T14:20:00Z");
const AT_ONCE = 6;
/** What is drawn from what a state says, with no page of the app. */
const UNPLAYED = ["bubble", "outline", "setup", "menuOf"];

const fail = (why) => { writeSync(2, `${why}\n`); process.exit(1); };
const read = (file) => {
  const at = join(repo, file);
  if (!existsSync(at)) fail(`${file} is named by a sheet and is not there`);
  return statSync(at).isDirectory() ? readdirSync(at).filter((f) => f.endsWith(".cs")).map((f) => readFileSync(join(at, f), "utf8")).join("\n") : readFileSync(at, "utf8");
};
const version = /<Version>([^<]*)</.exec(read("src/Desktop/tks-desktop.csproj"))[1];

[project, preview].forEach((folder) => mkdirSync(folder, { recursive: true }));
await build({ root: here, base: "./", configFile: false, logLevel: "error", plugins: [react()], build: { outDir: join(out, "stage"), emptyOutDir: true, target: "es2022", chunkSizeWarningLimit: 4000, rollupOptions: { input: ["stage.html", "settings.html"].map((f) => join(here, f)) } } });

const types = { ".html": "text/html", ".js": "text/javascript", ".css": "text/css", ".woff2": "font/woff2" };
const server = createServer((asked, answer) => {
  const at = join(out, "stage", new URL(asked.url, "http://x").pathname);
  if (!existsSync(at)) { answer.writeHead(404).end(); return; }
  answer.writeHead(200, { "Content-Type": types[extname(at)] || "application/octet-stream" }).end(readFileSync(at));
}).listen(0, "127.0.0.1");
await new Promise((done) => { server.once("listening", done); });
const browser = await chromium.launch({ args: ["--autoplay-policy=no-user-gesture-required"] });

/** The devices of a computer, and what comes of asking for its microphone. */
const devices = (/** @type {string | undefined} */ mic) => {
  const named = (kind, deviceId, label) => ({ kind, deviceId, label, groupId: "" });
  navigator.mediaDevices.enumerateDevices = async () => /** @type {any} */ ([
    ...(mic === "missing" ? [] : [named("audioinput", "default", "Default - Desk microphone"), named("audioinput", "m1", "Desk microphone")]), named("audiooutput", "default", "Default - Speakers"), named("audiooutput", "s1", "Speakers"),
  ]);
  navigator.mediaDevices.getUserMedia = async () => {
    if (mic) throw Object.assign(new Error(mic), { name: mic === "denied" ? "NotAllowedError" : "NotFoundError" });
    return new AudioContext().createMediaStreamDestination().stream;
  };
};
// Each frame has a context of its own: the clock is the context's, and one frame would move another's time.
const open = async (at = "stage", width = 800, mic = undefined) => {
  const context = await browser.newContext({ viewport: { width, height: at === "stage" ? 600 : 640 }, locale: "en-GB", timezoneId: "Europe/Madrid", reducedMotion: "reduce" });
  const opened = await context.newPage();
  opened.on("pageerror", (e) => fail(`the page failed: ${e.message}`));
  await opened.addInitScript(devices, mic);
  await opened.clock.install({ time: NOW });
  await opened.exposeFunction("passTime", (ms) => opened.clock.runFor(ms));
  await opened.goto(`http://127.0.0.1:${server.address().port}/${at}.html`);
  await opened.waitForFunction(() => !!window.play);
  return opened;
};

const first = await open();
const all = await first.evaluate(() => window.sheets);
const sheets = all.map((s, at) => ({ ...s, at })).filter((s) => !only.length || only.includes(s.id));
if (!sheets.length && !only.includes("Main")) fail(`no sheet is called ${only}`);
/** A palette's accent, in whatever form the palette writes it. */
const accents = Object.fromEntries(await first.evaluate((themes) => themes.map((theme) => {
  const e = document.body.appendChild(document.createElement("i"));
  // eslint-disable-next-line no-restricted-syntax -- only looked at: this is how a palette is asked for its accent
  e.dataset.theme = theme;
  e.style.color = "var(--krystal-teal)";
  const pen = document.createElement("canvas").getContext("2d");
  pen.fillStyle = getComputedStyle(e).color;
  pen.fillRect(0, 0, 1, 1);
  e.remove();
  return [theme, [...pen.getImageData(0, 0, 1, 1).data.slice(0, 3)].join(",")];
}), ["dark", ...new Set(sheets.flatMap((s) => s.states.map((f) => f.theme).filter(Boolean)))]));
await first.context().close();

// ---- what is played -------------------------------------------------------------------------------------------------
/** Runs in the page: takes what stands in it. */
const taken = ({ shows, takes, crop }) => {
  document.querySelectorAll("select").forEach((s) => [...s.options].forEach((o) => o.toggleAttribute("selected", o.value === s.value)));
  document.querySelectorAll("input").forEach((i) => { if (i.type !== "checkbox") i.setAttribute("value", i.type === "password" && i.value ? "••••••••••••" : i.value); if (i.type === "password") i.setAttribute("type", "text"); });
  const card = document.querySelector(".exchange"), low = card ? card.offsetTop + card.offsetHeight : 0;
  const of = (e, html = e.outerHTML) => ({ html, text: e.textContent, height: 0, low });
  if (["window", "strip", "around"].includes(shows)) return of(document.querySelector("main"));
  if (!["app", "piece", "menu"].includes(shows)) return card && of(card);
  document.querySelectorAll("[role=tabpanel][hidden]").forEach((p) => p.remove());
  const root = document.getElementById("root"), tab = document.querySelector("[role=tabpanel]") || document.querySelector(".first");
  // An open list stands beside the page, in the document's body.
  const over = [...document.body.children].filter((e) => e !== root && !["SCRIPT", "STYLE"].includes(e.tagName)).map((e) => e.outerHTML).join("");
  if (shows === "piece") {
    if (takes.startsWith("entry ")) {
      const row = [...tab.querySelectorAll(".k-settings-row")].find((r) => r.textContent.startsWith(takes.slice(6)));
      return row && of(row.closest(".k-settings-entry") || row);
    }
    const e = takes === "tab" ? tab : takes === "row" ? tab.querySelector(".k-settings-row") : tab.querySelector(".settings__column")?.children[Number(takes.split(" ")[1]) - 1];
    return e && of(e);
  }
  const inner = document.querySelector(".first__body") || tab;
  const end = Math.max(...[...inner.children].map((e) => e.getBoundingClientRect().bottom + inner.scrollTop)) + 16 + (document.querySelector(".first__foot")?.offsetHeight || 0);
  return { html: root.innerHTML + (crop ? over : ""), text: root.textContent + (crop ? document.body.textContent : ""), height: Math.ceil(end), low };
};
const frames = new Map();
const left = sheets.flatMap((s) => s.states.map((state, i) => ({ s, state, i })));
await Promise.all(Array.from({ length: AT_ONCE }, async () => {
  for (let job = left.shift(); job; job = left.shift()) {
    const { s, state, i } = job, where = `${s.id}, "${state.name}"`;
    if (UNPLAYED.includes(state.shows)) { frames.set(`${s.id}/${i}`, { html: "", text: JSON.stringify([state.setup, state.items]), height: 0, low: 0 }); continue; }
    const opened = await open(s.stage || "stage", s.stage === "settings" ? (state.shows === "app" ? APP : wideOf(s)) : 800, state.mic);
    try { await opened.evaluate(([a, b]) => window.play(a, b), [s.at, i]); } catch (e) { fail(`${where}: ${e.message}`); }
    const frame = await opened.evaluate(taken, { shows: state.shows, takes: state.takes, crop: state.crop });
    if (!frame) fail(`${where}: nothing is shown`);
    if (frame.low > 600) fail(`${where}: cut off, it ends at ${frame.low}`);
    frame.html = frame.html.replaceAll("VERSION", version);
    frames.set(`${s.id}/${i}`, frame);
    await opened.context().close();
  }
}));

// ---- what is said of it ---------------------------------------------------------------------------------------------
for (const s of sheets) {
  const texts = s.states.map((_, i) => frames.get(`${s.id}/${i}`).text).join("\n");
  for (const [file, words] of Object.entries(s.says || {})) {
    const source = read(file);
    for (const w of words) {
      if (!source.includes(w)) fail(`${s.id}: "${w}" is not what ${file} says any more`);
      if (!texts.includes(w)) fail(`${s.id}: "${w}" is in no frame`);
    }
  }
  s.code.forEach(read);
  s.facts = (s.facts || []).map((f) => {
    const found = new RegExp(f.find).exec(read(f.from));
    if (!found) fail(`${s.id}: "${f.what}" is not to be found in ${f.from} any more`);
    return [f.what, f.is.replace(/\$(\d)/g, (_, n) => found[n])];
  });
}

// ---- what the app paints itself -------------------------------------------------------------------------------------
const playedOn = ["bubble", "around", "strip", "window"];
const services = Object.fromEntries(ask(["agents"])[0].split(" ").map((a) => a.split("=")));
const wanted = new Map(sheets.flatMap((s) => s.states).filter((f) => playedOn.includes(f.shows)).map((f) => {
  const b = f.bubble || {}, name = nameOf(b, f.theme);
  if (b.who && !services[b.who]) fail(`nobody who answers is called ${b.who}`);
  return [name, { name, bubble: b, colour: b.who ? services[b.who] : accents[f.theme || "dark"], avatar: b.who && !b.bare ? join(AVATARS, `${b.who}.txt`) : "" }];
}));
if (wanted.size) for (const [name, picture] of paint([...wanted.values()])) writeFileSync(join(project, `${name}.png`), picture);
const outlined = sheets.flatMap((s) => s.states.map((f, i) => ({ f, key: `${s.id}/${i}` }))).filter(({ f }) => f.outline);
if (outlined.length) ask(outlined.map(({ f }) => `outline ${f.outline.area} ${f.outline.room} ${f.outline.opened}`)).forEach((said, i) => Object.assign(frames.get(outlined[i].key), { said, accent: `rgb(${accents.dark})` }));

// ---- the sheets -----------------------------------------------------------------------------------------------------
for (const s of sheets) writeFileSync(join(project, `${s.id}.dc.html`), sheet({ ...s, version, frames: s.states.map((state, i) => ({ ...state, ...frames.get(`${s.id}/${i}`) })) }));
const canvas = arg("live") ? JSON.parse(readFileSync(arg("live"), "utf8")) : null;
const drawn = sheets.map((s) => s.id);
if (canvas) {
  const history = Object.fromEntries(Object.entries(canvas.boards).map(([file, b]) => [/^(\d+) /.exec(b.title || "")?.[1], { file: file.replace(".dc.html", ""), title: b.title }]).filter(([n]) => n));
  writeFileSync(join(project, "Main.dc.html"), start({ version, pages: PAGES, sheets: all, features: FEATURES, open: OPEN, history }));
  drawn.push("Main");
}

// The app's own styles, without what they say of a whole page: a sheet is one of many on the canvas.
const styles = postcss.parse(readdirSync(join(out, "stage/assets")).filter((f) => f.endsWith(".css")).sort().map((f) => readFileSync(join(out, "stage/assets", f), "utf8")).join("\n"));
styles.walkAtRules("font-face", (rule) => { rule.remove(); });
styles.walkRules((rule) => {
  if (rule.parent?.type === "atrule" && /keyframes/.test(rule.parent.name)) return;
  const kept = rule.selectors.filter((one) => !/^(html|body|#root)(?![\w-])(?!\[data-theme)/.test(one.trim()));
  if (kept.length) rule.selectors = kept; else rule.remove();
});
writeFileSync(join(project, "app.css"), styles.toString());

// ---- how tall each is, and a picture of it --------------------------------------------------------------------------
const heights = {};
await Promise.all(Array.from({ length: 4 }, async (_, n) => {
  for (const id of drawn.filter((__, i) => i % 4 === n)) {
    const looked = await browser.newPage({ viewport: { width: WIDTH, height: 900 } });
    const source = readFileSync(join(project, `${id}.dc.html`), "utf8"), look = join(out, `look-${n}.html`);
    writeFileSync(look, source.replace("<head>", '<head><base href="./project/">').replace(/<\/?x-dc>|<\/?helmet>/g, "").replace(/<script[\s\S]*?<\/script>/g, ""));
    await looked.goto(`file://${look}`);
    await looked.evaluate(() => document.fonts.ready);
    const { height, wide } = await looked.evaluate(() => { const root = document.querySelector(".sheet"); root.style.height = "auto"; return { height: Math.ceil(root.offsetHeight / 10) * 10, wide: root.scrollWidth - root.clientWidth }; });
    if (wide > 0) fail(`${id}: ${wide} px too wide`);
    heights[id] = height;
    await looked.screenshot({ path: join(preview, `${id}.png`), fullPage: true });
    writeFileSync(join(project, `${id}.dc.html`), page(source, height));
    await looked.close();
  }
}));
await browser.close();
server.close();

// ---- where they stand -----------------------------------------------------------------------------------------------
if (canvas) {
  const mine = [{ id: "start", name: "Start here", sheets: [{ id: "Main", title: "Start here" }] }, ...PAGES.map((p) => ({ ...p, id: p.id === "start" ? "install" : p.id, sheets: all.filter((s) => s.page === p.id) }))];
  canvas.pages = [...mine.map(({ id, name }) => ({ id, name })), ...canvas.pages.filter((p) => !mine.some((m) => m.id === p.id))];
  canvas.launch = { view: "canvas", page: "start" };
  for (const { id, sheets: those } of mine) {
    let x = 0;
    for (const s of those) {
      const file = `${s.id}.dc.html`, was = canvas.boards[file]?.page === id ? canvas.boards[file] : null;
      // One that was moved by hand stays where it was put.
      canvas.boards[file] = { ...(was || { x, y: 0 }), w: WIDTH, h: heights[s.id] ?? was?.h ?? 900, title: s.title, page: id };
      if (!canvas.order.includes(file)) canvas.order.push(file);
      x += WIDTH + 80;
    }
  }
  writeFileSync(join(project, "canvas.json"), JSON.stringify(canvas, null, 1));
}
console.log(drawn.map((id) => `${id}: ${all.find((s) => s.id === id)?.states.length ?? "no"} frames, ${heights[id]} px, ${Math.round(statSync(join(project, `${id}.dc.html`)).size / 1024)} KB`).join("\n"));
