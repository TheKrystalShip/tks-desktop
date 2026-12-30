// bubble.mjs — the bubble as a drawing: what the reference (`krystal-chat`'s speakingPresence) paints, written down as lines and circles.
import { BOX, createPresence, drawBubble } from "../node_modules/@thekrystalship/krystal-chat/dist/chat/speakingPresence.js";

const n = (/** @type {number} */ v) => Number(v.toFixed(2));
let made = 0;

/** What the bubble's drawing asks of a canvas, kept as SVG. */
function pen() {
  const drawn = [], defs = [];
  let path = "";
  const ctx = {
    fillStyle: "", strokeStyle: "", globalAlpha: 1, lineWidth: 1,
    clearRect() {}, save() {}, restore() {}, setTransform() {},
    beginPath() { path = ""; },
    closePath() { path += "Z"; },
    moveTo(x, y) { path += `M${n(x)} ${n(y)}`; },
    lineTo(x, y) { path += `L${n(x)} ${n(y)}`; },
    quadraticCurveTo(a, b, x, y) { path += `Q${n(a)} ${n(b)} ${n(x)} ${n(y)}`; },
    bezierCurveTo(a, b, c, d, x, y) { path += `C${n(a)} ${n(b)} ${n(c)} ${n(d)} ${n(x)} ${n(y)}`; },
    arc(x, y, r) { path += `M${n(x - r)} ${n(y)}a${n(r)} ${n(r)} 0 1 0 ${n(2 * r)} 0a${n(r)} ${n(r)} 0 1 0 ${n(-2 * r)} 0Z`; },
    createRadialGradient(x, y, _, cx, cy, r) {
      const id = `glow${made++}`, stops = [];
      defs.push(() => `<radialGradient id="${id}" gradientUnits="userSpaceOnUse" cx="${n(cx)}" cy="${n(cy)}" r="${n(r)}">${stops.join("")}</radialGradient>`);
      return { addColorStop(at, color) { stops.push(color === "transparent" || /, ?0\)$/.test(color) ? `<stop offset="${at}" stop-color="currentColor" stop-opacity="0"/>` : `<stop offset="${at}" stop-color="${color}"/>`); }, toString: () => `url(#${id})` };
    },
    fill() { drawn.push(`<path d="${path}" fill="${ctx.fillStyle}" opacity="${n(ctx.globalAlpha)}"/>`); },
    stroke() { drawn.push(`<path d="${path}" fill="none" stroke="${ctx.strokeStyle}" stroke-width="${n(ctx.lineWidth)}" opacity="${n(ctx.globalAlpha)}"/>`); },
  };
  return { ctx, svg: () => `<defs>${defs.map((d) => d()).join("")}</defs>${drawn.join("")}` };
}

/**
 * The bubble in one of its poses.
 * @param {"rest" | "works"} pose
 */
export function bubbleOf(pose) {
  const model = createPresence();
  model.start({ reduced: false });
  let s = model.step(0, 0);
  // Long enough for it to have come in, and a voice in the middle of a word.
  for (let i = 0; i < 180; i++) s = model.step(1 / 60, pose === "works" ? 0.35 + 0.3 * Math.sin(i / 5) : 0);
  const { ctx, svg } = pen();
  drawBubble(ctx, s, "currentColor");
  return `<svg class="bubble" viewBox="0 0 ${BOX} ${BOX}" aria-hidden="true"><g opacity="${n(s.opacity)}" transform="translate(${n(BOX / 2)} ${n(BOX / 2)}) scale(${n(s.scale)}) translate(${n(-BOX / 2)} ${n(-BOX / 2)})">${svg()}</g></svg>`;
}
