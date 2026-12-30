// Draws the sheets of the design canvas that show the app as it is: draw.mjs [--live <canvas.json>] [--only <id>,<id>]
//   It builds the page the app has, brings it into every state of `states/`, and writes what then stands in it as sheets to out/project, with a picture of each in out/preview.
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
import { bubbleOf } from "./bubble.mjs";
import { WIDTH, page, sheet } from "./sheet.mjs";

const here = dirname(fileURLToPath(import.meta.url)), repo = join(here, "../.."), out = join(here, "out"), project = join(out, "project"), preview = join(out, "preview");
const { chromium } = createRequire(import.meta.url)(process.env.PLAYWRIGHT_DIR || join(repo, "../scripts/visual-harness/node_modules/playwright"));
const arg = (name) => { const i = process.argv.indexOf(`--${name}`); return i < 0 ? "" : process.argv[i + 1]; };
const only = arg("only").split(",").filter(Boolean);
/** The moment every frame is of. */
const NOW = new Date("2026-12-30T14:20:00Z");
const AT_ONCE = 6;

const fail = (why) => { writeSync(2, `${why}\n`); process.exit(1); };
const read = (file) => {
  const at = join(repo, file);
  if (!existsSync(at)) fail(`${file} is named by a sheet and is not there`);
  return statSync(at).isDirectory() ? readdirSync(at).filter((f) => f.endsWith(".cs")).map((f) => readFileSync(join(at, f), "utf8")).join("\n") : readFileSync(at, "utf8");
};

[project, preview].forEach((folder) => mkdirSync(folder, { recursive: true }));
await build({ root: here, base: "./", configFile: false, logLevel: "error", plugins: [react()], build: { outDir: join(out, "stage"), emptyOutDir: true, target: "es2022", chunkSizeWarningLimit: 4000, rollupOptions: { input: join(here, "stage.html") } } });

const types = { ".html": "text/html", ".js": "text/javascript", ".css": "text/css", ".woff2": "font/woff2" };
const server = createServer((asked, answer) => {
  const at = join(out, "stage", new URL(asked.url, "http://x").pathname);
  if (!existsSync(at)) { answer.writeHead(404).end(); return; }
  answer.writeHead(200, { "Content-Type": types[extname(at)] || "application/octet-stream" }).end(readFileSync(at));
}).listen(0, "127.0.0.1");
await new Promise((done) => { server.once("listening", done); });
const browser = await chromium.launch();
// Each frame has a context of its own: the clock is the context's, and one frame would move another's time.
const open = async () => {
  const context = await browser.newContext({ viewport: { width: 800, height: 600 }, locale: "en-GB", timezoneId: "Europe/Madrid", reducedMotion: "reduce" });
  const opened = await context.newPage();
  opened.on("pageerror", (e) => fail(`the page failed: ${e.message}`));
  await opened.clock.install({ time: NOW });
  await opened.exposeFunction("passTime", (ms) => opened.clock.runFor(ms));
  await opened.goto(`http://127.0.0.1:${server.address().port}/stage.html`);
  await opened.waitForFunction(() => !!window.play);
  return opened;
};

const first = await open();
const all = await first.evaluate(() => window.sheets);
await first.context().close();
const version = /<Version>([^<]*)</.exec(read("src/Desktop/tks-desktop.csproj"))[1];
const sheets = all.map((s, at) => ({ ...s, at })).filter((s) => !only.length || only.includes(s.id));
if (!sheets.length) fail(`no sheet is called ${only}`);

// ---- what is played -------------------------------------------------------------------------------------------------
const frames = new Map();
const left = sheets.flatMap((s) => s.states.map((state, i) => ({ s, state, i })));
await Promise.all(Array.from({ length: AT_ONCE }, async () => {
  for (let job = left.shift(); job; job = left.shift()) {
    const { s, state, i } = job, opened = await open();
    try { await opened.evaluate(([a, b]) => window.play(a, b), [s.at, i]); } catch (e) { fail(`${s.id}, "${state.name}": ${e.message}`); }
    const frame = await opened.evaluate((whole) => {
      const card = document.querySelector(".exchange");
      const shown = whole ? document.querySelector("main") : card;
      return shown && { html: whole ? shown.innerHTML : shown.outerHTML, text: shown.textContent, height: card ? card.offsetHeight : 0, low: card ? card.offsetTop + card.offsetHeight : 0 };
    }, state.shows === "window");
    if (!frame) fail(`${s.id}, "${state.name}": nothing is shown`);
    if (frame.low > 600) fail(`${s.id}, "${state.name}": cut off, it ends at ${frame.low}`);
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

// ---- the sheets -----------------------------------------------------------------------------------------------------
const bubbles = { rest: bubbleOf("rest"), works: bubbleOf("works") };
for (const s of sheets) writeFileSync(join(project, `${s.id}.dc.html`), sheet({ ...s, version, frames: s.states.map((state, i) => ({ ...state, ...frames.get(`${s.id}/${i}`) })) }, bubbles));

// The app's own styles, without what they say of a whole page: a sheet is one of many on the canvas.
const styles = postcss.parse(readdirSync(join(out, "stage/assets")).filter((f) => f.endsWith(".css")).map((f) => readFileSync(join(out, "stage/assets", f), "utf8")).join("\n"));
styles.walkAtRules("font-face", (rule) => { rule.remove(); });
styles.walkRules((rule) => {
  if (rule.parent?.type === "atrule" && /keyframes/.test(rule.parent.name)) return;
  const kept = rule.selectors.filter((one) => !/^(html|body|#root)(?![\w-])(?!\[data-theme)/.test(one.trim()));
  if (kept.length) rule.selectors = kept; else rule.remove();
});
writeFileSync(join(project, "app.css"), styles.toString());

// ---- how tall each is, and a picture of it --------------------------------------------------------------------------
const heights = {};
for (const s of sheets) {
  const looked = await browser.newPage({ viewport: { width: WIDTH, height: 900 } });
  const source = readFileSync(join(project, `${s.id}.dc.html`), "utf8");
  writeFileSync(join(project, "..", "look.html"), source.replace(/<\/?x-dc>|<\/?helmet>/g, "").replace(/<script[\s\S]*?<\/script>/g, "").replace("./app.css", "./project/app.css"));
  await looked.goto(`file://${join(out, "look.html")}`);
  await looked.evaluate(() => document.fonts.ready);
  const { height, wide } = await looked.evaluate(() => { const root = document.querySelector(".sheet"); root.style.height = "auto"; return { height: Math.ceil(root.offsetHeight / 10) * 10, wide: root.scrollWidth - root.clientWidth }; });
  if (wide > 0) fail(`${s.id}: ${wide} px too wide`);
  heights[s.id] = height;
  await looked.screenshot({ path: join(preview, `${s.id}.png`), fullPage: true });
  writeFileSync(join(project, `${s.id}.dc.html`), page(source, height));
  await looked.close();
}
await browser.close();
server.close();

// ---- where they stand -----------------------------------------------------------------------------------------------
if (arg("live")) {
  const { PAGES } = await import("./states/index.js");
  const canvas = JSON.parse(readFileSync(arg("live"), "utf8"));
  const mine = PAGES.map((p) => p.id);
  canvas.pages = [...PAGES, ...canvas.pages.filter((p) => !mine.includes(p.id))];
  for (const id of mine) {
    let x = 0;
    for (const s of all.filter((one) => one.page === id)) {
      const file = `${s.id}.dc.html`, was = canvas.boards[file];
      // One that was moved by hand stays where it was put.
      canvas.boards[file] = { ...(was || { x, y: 0 }), w: WIDTH, h: heights[s.id] ?? was?.h ?? 900, title: s.title, page: id };
      if (!canvas.order.includes(file)) canvas.order.push(file);
      x += WIDTH + 80;
    }
  }
  writeFileSync(join(project, "canvas.json"), JSON.stringify(canvas, null, 1));
}
console.log(sheets.map((s) => `${s.id}: ${s.states.length} frames, ${heights[s.id]} px, ${Math.round(statSync(join(project, `${s.id}.dc.html`)).size / 1024)} KB`).join("\n"));
