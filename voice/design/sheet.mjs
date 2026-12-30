// sheet.mjs — how a sheet looks: its head, what holds of it, and its frames.
import { nameOf } from "./bubble.mjs";

export const WIDTH = 1344;
/** How wide a frame is, by how many stand side by side. */
const WIDE = { 2: 612, 3: 400, 5: 230 };
export const APP = 904;
const CANVAS = "https://claude.ai/artifact/DfwrjsMNSAd93KZHtWGyrE";

const plain = (/** @type {string} */ text) => text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

// What a capture shows, drawn: the app has a real picture there.
const row = (y, tone) => [30, 170, 330, 520].map((x, i) => `<rect x="${x}" y="${y}" width="${[70, 90, 120, 60][i]}" height="11" rx="3" fill="${tone}"/>`).join("");
const STILLS = {
  table: `<svg class="still" viewBox="0 0 660 190" role="img" aria-label="A table of trains"><rect width="660" height="190" fill="#fff"/><rect width="660" height="38" fill="#E8ECF1"/>${row(14, "#5B6675")}${row(60, "#9AA5B4")}${row(106, "#9AA5B4")}${row(152, "#9AA5B4")}</svg>`,
  film: '<svg class="still" viewBox="0 0 660 360" role="img" aria-label="A kitchen"><rect width="660" height="360" fill="#33414F"/><rect y="240" width="660" height="120" fill="#5F4B3A"/><rect x="60" y="50" width="180" height="120" fill="#9FC3DB"/><rect x="330" y="150" width="250" height="90" fill="#C8B79E"/></svg>',
};

let made = 0;
/** The page's markup for the canvas: its ids are its own there, and a picture is one that is drawn. */
const own = (/** @type {string} */ html) => {
  const mark = `s${made++}`;
  return html.replace(/<img src="still:(\w+)"[^>]*>/g, (_, name) => STILLS[name])
    .replace(/\b(id|for|name|aria-controls|aria-labelledby|aria-describedby|aria-activedescendant)="([^"]+)"/g, (_, name, id) => `${name}="${mark}${id}"`)
    .replace(/url\(#/g, `url(#${mark}`);
};

const FONTS = '<link href="https://fonts.googleapis.com/css2?family=Inter:ital,wght@0,400;0,500;0,600;0,700;1,400&amp;family=JetBrains+Mono:wght@400;500&amp;display=swap" rel="stylesheet">';
const STYLE = `body{margin:0}
.sheet{box-sizing:border-box;width:${WIDTH}px;padding:48px;background:#0B0F14;color:#E6EBF2;font-family:Inter,system-ui,sans-serif;font-size:14px;line-height:1.5}
.sheet .head h1{margin:0 0 8px;font-size:28px;line-height:1.25;color:#F2F5F9}
.sheet .head p{margin:0;max-width:860px;font-size:15px;color:#A9B4C2}
.sheet .about{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:24px;margin:24px 0 32px;padding:18px 20px;border:1px solid #1F2933;border-radius:4px;background:#0F151C;font-size:13px;color:#C3CCD8}
.sheet .about h2{margin:0 0 6px;font-size:13px;line-height:1.4;color:#F2F5F9}
.sheet .about ul{margin:0;padding:0 0 0 16px}.sheet .about li{margin:0 0 3px}.sheet .about code{font-family:"JetBrains Mono",monospace;font-size:12px;overflow-wrap:anywhere}
.sheet .frames{display:grid;gap:32px 24px;align-items:start}
.sheet .frame{min-width:0}.sheet .frame>div>h2,.sheet .frame>h2{margin:0;font-size:14px;line-height:1.4;color:#F2F5F9}.sheet p.when{margin:2px 0 0;font-size:13px;color:#A9B4C2}
.sheet .beside{grid-column:1/-1;display:flex;gap:24px;align-items:flex-start}.sheet .beside>.stage{flex:none;margin:0}
.sheet .stage{position:relative;box-sizing:border-box;margin-top:10px;overflow:hidden;border-radius:4px;background:#D5DCE5}
.sheet .stage.card{padding:20px}.sheet .stage.card .exchange{position:static}
.sheet .stage .exchange,.sheet .stage .side,.sheet .stage .foot,.sheet .stage .side__words{animation:none}
.sheet .stage>main{position:absolute;top:0;left:50%;width:0}
.sheet .stage>img{position:absolute;top:0;left:50%;width:109.33px;height:109.33px;margin-left:-54.67px}
.sheet .stage.app,.sheet .stage.piece{transform:translateZ(0);background:var(--canvas);color:var(--fg-1);font-family:var(--font-ui)}
.sheet .stage.piece.part{padding:16px}.sheet .stage.piece>[role=tabpanel]{padding-bottom:16px}
.sheet .stage .settings,.sheet .stage .first{height:auto}.sheet .stage .settings>[role=tabpanel],.sheet .stage .first__body{overflow:visible}
.sheet .stage.app{border:1px solid #2A333D}.sheet .stage.piece{border:1px solid #2A333D}
.sheet .still{display:block;width:100%;height:100%}
.sheet .outline{display:block;width:100%;height:auto}
.sheet .osmenu{margin:20px;width:330px;padding:4px 0;background:#F2F2F2;border:1px solid #BDBDBD;box-shadow:0 4px 12px rgba(0,0,0,.25);color:#111;font:13px/1.3 "Segoe UI",Inter,sans-serif}.sheet .osmenu span{display:block;padding:6px 28px}.sheet .osmenu hr{margin:3px 8px;border:0;border-top:1px solid #D0D0D0}
.sheet .setup{margin:20px;background:#fff;border:1px solid #BDBDBD;box-shadow:0 4px 12px rgba(0,0,0,.2);color:#111;font:13px/1.45 "Segoe UI",Inter,sans-serif}.sheet .setup>*{padding:12px 20px}.sheet .setup .bar{padding:7px 12px;border-bottom:1px solid #E3E3E3;font-size:12px}.sheet .setup b{display:block;margin-bottom:2px}.sheet .setup .in{min-height:92px}.sheet .setup .in span{display:block;margin:0 0 8px}.sheet .setup .part{height:16px;border:1px solid #BDBDBD;background:#E9E9E9}.sheet .setup .part i{display:block;height:100%;background:#06B025}.sheet .setup .foot_{display:flex;justify-content:flex-end;gap:8px;border-top:1px solid #E3E3E3;background:#F3F3F3}.sheet .setup .foot_ span{min-width:74px;padding:4px 10px;border:1px solid #ADADAD;background:#E6E6E6;text-align:center}
.sheet table{width:100%;border-collapse:collapse;font-size:13.5px}.sheet th{padding:0 16px 8px 0;text-align:left;font-weight:600;color:#A9B4C2}.sheet td{padding:10px 16px 10px 0;border-top:1px solid #1F2933;vertical-align:top;color:#C3CCD8}.sheet td:first-child{width:230px;color:#F2F5F9;font-weight:600}
.sheet h2.part_{margin:36px 0 12px;font-size:18px;line-height:1.3;color:#F2F5F9}.sheet a{color:#6CC3E0;text-decoration:none}.sheet a:hover{text-decoration:underline}
@media (prefers-reduced-motion:reduce){.sheet *{animation:none!important}}`;

const list = (/** @type {string} */ title, /** @type {string[]} */ lines) => (lines.length ? `<div><h2>${title}</h2><ul>${lines.map((l) => `<li>${l}</li>`).join("")}</ul></div>` : "");

// ---- what the system draws, by hand, and the outline by the app's own measures ------------------------------------------------------------------------
const menu = (/** @type {string[]} */ items) => `<div class="osmenu">${items.map((i) => (i ? `<span>${plain(i)}</span>` : "<hr>")).join("")}</div>`;
const setup = ({ title, sub, ticks = [], part, buttons }) => `<div class="setup"><div class="bar">TKS Desktop Setup</div><div><b>${plain(title)}</b>${plain(sub)}</div>
<div class="in">${ticks.map(([label, on]) => `<span>${on ? "☑" : "☐"} ${plain(label)}</span>`).join("")}${part ? `<div class="part"><i style="width: ${part}%"></i></div>` : ""}</div>
<div class="foot_">${buttons.map((b) => `<span>${plain(b)}</span>`).join("")}</div></div>`;
const LINE = 2;
/** The outline as `paint/` says it stands: the parts of its line on each side, and the monitor darker around it. */
const outline = ({ area, room, red, opacity = 1 }, /** @type {string} */ said, /** @type {string} */ accent) => {
  const [box, dark, top, left] = said.split(" "), [x, y, w, h] = box.split(",").map(Number), [W, H] = room.split("x").map(Number), [ax, ay, aw, ah] = area.split(",").map(Number);
  const parts = (/** @type {string} */ all) => all.split(";").map((p) => p.split(",").map(Number));
  const lines = parts(top).flatMap(([a, b]) => [[x + a, y, b - a, LINE], [x + a, y + h - LINE, b - a, LINE]]).concat(parts(left).flatMap(([a, b]) => [[x, y + a, LINE, b - a], [x + w - LINE, y + a, LINE, b - a]]));
  const text = [22, 64, 58, 61, 40, 55, 63, 47].map((v, i) => `<rect x="40" y="${40 + i * 44}" width="${v * 6.6}" height="10" rx="3" fill="#B6C0CC"/>`).join("");
  return `<svg class="outline" viewBox="0 0 ${W} ${H}" role="img" aria-label="A monitor with a part of it outlined"><rect width="${W}" height="${H}" fill="#F4F6F9"/>${text}<rect x="${ax}" y="${ay}" width="${aw}" height="${ah}" fill="#4C6A83"/><path d="M${ax} ${ay + ah}l120-110 80 60 70-50 110 100z" fill="#7FA38C"/>
<g opacity="${opacity}"><path d="M0 0h${W}v${H}h-${W}zM${x} ${y}v${h}h${w}v-${h}z" fill="#000" fill-rule="evenodd" opacity="${dark}"/><g fill="#000" opacity=".35">${lines.map(([lx, ly, lw, lh]) => `<rect x="${lx - 1}" y="${ly - 1}" width="${lw + 2}" height="${lh + 2}"/>`).join("")}</g><g fill="${red ? "#EF4444" : accent}">${lines.map(([lx, ly, lw, lh]) => `<rect x="${lx}" y="${ly}" width="${lw}" height="${lh}"/>`).join("")}</g></g></svg>`;
};

const picture = (f) => `<img src="./${nameOf(f.bubble, f.theme)}.png" alt="">`;

/** What stands on the screen in a frame. */
const stage = (f, /** @type {number} */ wide) => {
  const theme = `data-theme="${f.theme || "dark"}"`;
  switch (f.shows) {
    case "bubble": return `<div class="stage" style="height: 110px">${picture(f)}</div>`;
    case "around": return `<div class="stage" ${theme} style="height: 110px">${picture(f)}${own(f.html)}</div>`;
    case "strip": return `<div class="stage" ${theme} style="width: 800px; height: 118px">${picture(f)}${own(f.html)}</div>`;
    case "window": return `<div class="stage" ${theme} style="width: 800px; height: ${f.low + 40}px">${picture(f)}${own(f.html)}</div>`;
    case "app": return `<div class="stage app" ${theme} style="width: ${APP}px; height: ${f.height}px">${own(f.html)}</div>`;
    case "menu": return `<div class="stage piece" ${theme} style="width: ${wide}px; height: ${f.crop}px">${own(f.html)}</div>`;
    case "piece": return `<div class="stage piece${f.takes === "tab" ? "" : " part"}" ${theme} style="width: ${wide}px">${own(f.html)}</div>`;
    case "outline": return `<div class="stage">${outline(f.outline, f.said, f.accent)}</div>`;
    case "setup": return `<div class="stage">${setup(f.setup)}</div>`;
    case "menuOf": return `<div class="stage">${menu(f.items)}</div>`;
    default: return `<div class="stage card" ${theme}>${own(f.html)}</div>`;
  }
};

/** A frame: its name, when it is like that, and what then stands on the screen. Wide ones have their words at their right. */
const frame = (f, /** @type {number} */ wide) => {
  const words = `<h2>${plain(f.name)}</h2>${f.when ? `<p class="when">${plain(f.when)}</p>` : ""}`;
  return ["strip", "window", "app"].includes(f.shows) ? `<section class="frame beside">${stage(f, wide)}<div>${words}</div></section>` : `<section class="frame">${words}${stage(f, wide)}</section>`;
};

const whole = (/** @type {string} */ title, /** @type {string} */ body) => `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>${plain(title)}</title>
<script src="./support.js"></script>
<link rel="stylesheet" href="./app.css">
</head>
<body>
<x-dc>
<helmet>
${FONTS}
<style>
${STYLE}
</style>
</helmet>
<div class="sheet" style="height: 900px">
${body}
</div>
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{"$preview":{"width":${WIDTH},"height":900}}'>
class Component extends DCLogic {
  renderVals() {
    return {};
  }
}
</script>
</body>
</html>
`;

export const columnsOf = (s) => s.columns || (s.stage === "settings" ? 2 : 3);
export const wideOf = (s) => WIDE[columnsOf(s)];

/** A sheet as the canvas keeps it. */
export const sheet = (s) => whole(s.title, `<div class="head"><h1>${plain(s.title)}</h1><p>${plain(s.lead)}</p></div>
<div class="about">${list("Measures", s.facts.map(([what, is]) => `${plain(what)}: ${plain(is)}`))}${list("What holds", (s.rules || []).map(plain))}${list(`Made in, as of ${s.version}`, s.code.map((c) => `<code>${plain(c)}</code>`))}</div>
<div class="frames" style="grid-template-columns: repeat(${columnsOf(s)}, ${wideOf(s)}px)">
${s.frames.map((f) => frame(f, wideOf(s))).join("\n")}
</div>`);

/**
 * The first sheet of the canvas: every page and sheet of it, and where each part of the app is to be seen.
 * @param {{ version: string, pages: { id: string, name: string }[], sheets: any[], features: any[], open: any[], history: Record<number, { file: string, title: string }> }} all
 */
export const start = ({ version, pages, sheets, features, open, history }) => {
  const link = (/** @type {string} */ file, /** @type {string} */ words) => `<a href="${CANVAS}#artboard-${file}">${plain(words)}</a>`;
  const short = (/** @type {string} */ id) => { const s = sheets.find((one) => one.id === id); if (!s) throw new Error(`there is no sheet ${id}`); return link(id, s.title.replace(" · ", ": ")); };
  const old = (/** @type {number[]} */ all) => all.map((n) => { if (!history[n]) throw new Error(`there is no sheet ${n}`); return link(history[n].file, String(n)); }).join(", ");
  return whole("Start here", `<div class="head"><h1>Start here</h1><p>TKS Desktop, as version ${plain(version)} shows it. The pages from Bubble to On the screen are drawn from the app's own code and never by hand, but for what the system draws.</p></div>
<div class="about">${list("How it is ordered", ["A page for each place on the screen, and a sheet for each part of it.", "Proposals: what is drawn and not built. A new idea is drawn there first.", "History: how each part was decided on, with the reasons beside it. It shows what was, and not what is."])}${list("Reading a sheet", ["At its top: its measures, what holds and cannot be seen, and the files it is made in.", "Each frame has a name, which is what to call it."])}${list("Drawing it again", ["<code>npm run draw</code> in <code>voice/</code>. See <code>voice/design/README.md</code>."])}</div>
<h2 class="part_">By what it is for</h2>
<table><thead><tr><th>Part of the app</th><th>To be seen on</th><th>Decided on</th><th>Plan</th></tr></thead><tbody>
${features.map((f) => `<tr><td>${plain(f.name)}</td><td>${f.now.map(short).join("<br>")}</td><td>${old(f.then)}</td><td>${plain(f.plan || "")}</td></tr>`).join("\n")}
</tbody></table>
<h2 class="part_">By place</h2>
<table><thead><tr><th>Page</th><th>Sheet</th><th>What it has</th></tr></thead><tbody>
${pages.map((p) => sheets.filter((s) => s.page === p.id).map((s, i) => `<tr><td>${i ? "" : plain(p.name)}</td><td>${link(s.id, s.title.split(" · ").at(-1))}</td><td>${plain(s.lead)} ${s.states.length} ${s.states.length === 1 ? "frame" : "frames"}.</td></tr>`).join("\n")).join("\n")}
</tbody></table>
<h2 class="part_">Not built</h2>
<table><tbody>${open.map((o) => `<tr><td>${plain(o.name)}</td><td>${plain(o.text)}</td><td>${old(o.then)}</td></tr>`).join("\n")}</tbody></table>`);
};

/** The same, as tall as it came out. */
export const page = (/** @type {string} */ source, /** @type {number} */ height) => source.replace('class="sheet" style="height: 900px"', `class="sheet" style="height: ${height}px"`).replace(`"width":${WIDTH},"height":900`, `"width":${WIDTH},"height":${height}`);
