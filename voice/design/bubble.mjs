// bubble.mjs — what the app paints itself: asks `paint/`, which runs the app's own code, and makes pictures of its answers.
import { Buffer } from "node:buffer";
import { spawnSync } from "node:child_process";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { deflateSync } from "node:zlib";

const here = dirname(fileURLToPath(import.meta.url));
/** The bubble's box on the page, and how much finer its picture is. */
export const BOX = 109.33;
const SIZE = 328;

const run = (command, args, input) => {
  const done = spawnSync(command, args, { input, encoding: "utf8", maxBuffer: 1 << 28 });
  if (done.status) throw new Error(`${command} ${args[0]}: ${done.stderr || done.stdout}`);
  return done.stdout.trim().split("\n");
};

let built = false;
/** Asks the program, a line for a line. */
export function ask(lines) {
  if (!built) run("dotnet", ["build", join(here, "paint/paint.csproj"), "-v", "q", "-nologo"]);
  built = true;
  return run("dotnet", [join(here, "paint/bin/Debug/net10.0/paint.dll")], `${lines.join("\n")}\n`);
}

const CRC = Uint32Array.from({ length: 256 }, (_, n) => { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; return c >>> 0; });
const chunk = (kind, data) => {
  const body = Buffer.concat([Buffer.from(kind, "latin1"), data]);
  let c = 0xffffffff;
  for (const b of body) c = CRC[(c ^ b) & 255] ^ (c >>> 8);
  const [size, sum] = [Buffer.alloc(4), Buffer.alloc(4)];
  size.writeUInt32BE(data.length);
  sum.writeUInt32BE((c ^ 0xffffffff) >>> 0);
  return Buffer.concat([size, body, sum]);
};
/** A PNG of blue, green, red and alpha, premultiplied. */
const png = (/** @type {Buffer} */ pixels) => {
  const rows = Buffer.alloc(SIZE * (SIZE * 4 + 1));
  for (let y = 0, at = 0, to = 0; y < SIZE; y++) {
    to++;
    for (let x = 0; x < SIZE; x++, at += 4, to += 4) {
      const alpha = pixels[at + 3], whole = (v) => (alpha ? Math.min(255, Math.round((v * 255) / alpha)) : 0);
      rows.set([whole(pixels[at + 2]), whole(pixels[at + 1]), whole(pixels[at]), alpha], to);
    }
  }
  const head = Buffer.alloc(13);
  head.writeUInt32BE(SIZE, 0);
  head.writeUInt32BE(SIZE, 4);
  head.set([8, 6, 0, 0, 0], 8);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk("IHDR", head), chunk("IDAT", deflateSync(rows, { level: 9 })), chunk("IEND", Buffer.alloc(0))]);
};

/** A name for a bubble that looks so. */
export const nameOf = ({ who, bare, pose = "rests", ...how } = {}, theme = "dark") =>
  ["bubble", who || theme, bare ? "bare" : pose, ...Object.entries(how).filter(([, v]) => v).map(([k]) => k)].join("-");

/**
 * The pictures of bubbles, by their names.
 * @param {{ name: string, colour: string, avatar: string, bubble: any }[]} all
 * @returns {Map<string, Buffer>}
 */
export function paint(all) {
  const answers = ask(all.map(({ colour, avatar, bubble: b }) => `bubble ${SIZE} ${colour} ${b.pose || "rests"} ${!!b.faded} ${!!b.mark} ${!!b.talking} ${b.level || 0} ${!!b.records} ${avatar || "-"}`));
  return new Map(all.map((one, i) => [one.name, png(Buffer.from(answers[i], "base64"))]));
}
