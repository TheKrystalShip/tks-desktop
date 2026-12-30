// sheet.mjs — how a sheet looks: its head, what holds of it, and its frames.

export const WIDTH = 1344;
const COLUMNS = 3;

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
    .replace(/\b(id|for|aria-controls|aria-labelledby|aria-describedby)="([^"]+)"/g, (_, name, id) => `${name}="${mark}${id}"`)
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
.sheet .frames{display:grid;grid-template-columns:repeat(${COLUMNS},400px);gap:32px 24px;align-items:start}
.sheet .frame h2{margin:0;font-size:14px;line-height:1.4;color:#F2F5F9}.sheet .frame p.when{margin:2px 0 0;font-size:13px;color:#A9B4C2}
.sheet .stage{margin-top:10px;padding:20px;border-radius:4px;background:#D5DCE5}
.sheet .stage .exchange{position:static;animation:none}
.sheet .wide{grid-column:1/-1}.sheet .window{position:relative;box-sizing:border-box;width:800px;padding:0;overflow:hidden}
.sheet .window .sides{position:absolute;top:0;left:50%;width:0}.sheet .window .exchange{position:absolute}
.sheet .bubble{position:absolute;top:0;left:50%;width:109.33px;height:109.33px;margin-left:-54.67px;color:var(--krystal-teal)}
.sheet .still{display:block;width:100%;height:100%}`;

const list = (/** @type {string} */ title, /** @type {string[]} */ lines) => (lines.length ? `<div><h2>${title}</h2><ul>${lines.map((l) => `<li>${l}</li>`).join("")}</ul></div>` : "");

/** A frame: its name, when it is like that, and what then stands on the screen. */
const frame = (f, bubbles) => `<section class="frame${f.shows === "window" ? " wide" : ""}">
<h2>${plain(f.name)}</h2>${f.when ? `<p class="when">${plain(f.when)}</p>` : ""}
${f.shows === "window"
    ? `<div class="stage window" data-theme="dark" style="height: ${f.low + 40}px">${own(bubbles[f.bubble])}<div class="sides">${own(f.html)}</div></div>`
    : `<div class="stage" data-theme="dark">${own(f.html)}</div>`}
</section>`;

/** A sheet as the canvas keeps it. */
export const sheet = (s, bubbles) => `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>${plain(s.title)}</title>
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
<div class="head"><h1>${plain(s.title)}</h1><p>${plain(s.lead)}</p></div>
<div class="about">${list("Measures", s.facts.map(([what, is]) => `${plain(what)}: ${plain(is)}`))}${list("What holds", (s.rules || []).map(plain))}${list(`Made in, as of ${s.version}`, s.code.map((c) => `<code>${plain(c)}</code>`))}</div>
<div class="frames">
${s.frames.map((f) => frame(f, bubbles)).join("\n")}
</div>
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

/** The same, as tall as it came out. */
export const page = (/** @type {string} */ source, /** @type {number} */ height) => source.replace('class="sheet" style="height: 900px"', `class="sheet" style="height: ${height}px"`).replace(`"width":${WIDTH},"height":900`, `"width":${WIDTH},"height":${height}`);
