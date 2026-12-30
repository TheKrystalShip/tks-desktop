import { createStore } from "@thekrystalship/krystal";
import { inWords, monitorStanding } from "@thekrystalship/krystal-chat";

// waits.js — what the assistant waits for, as the person sees it: a row for each monitor of the harness and for each thing the app gets itself. The bubble's
// list (`Waits.jsx`) and the settings' page (`settings/Waiting.jsx`) draw the same rows.

/** How many rows the list below the bubble has at most. */
const MOST = 3;

const ICONS = {
  download: "download", game: "gamepad-2", model: "box", message: "message-circle", command: "terminal", program: "app-window", window: "app-window", attention: "bell-ring", playing: "circle-play", call: "phone",
  person: "user", file: "folder", drive: "usb", headset: "headphones", battery: "battery-charging", internet: "wifi", printing: "printer",
};

/** The time of day, as the person's system writes it. */
const clock = (/** @type {string} */ at) => new Date(at).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });

// What it is to do once that is over, out of the note the assistant wrote itself: neither that it is over, nor that it says so.
const TELLS = /^(please )?(tell|say|let|remind|notify|inform|announce|report)\b/i;
const IS_OVER = /\b(is|are|has|have)\b.*\b(finished|done|over|ready|complete|completed|downloaded|installed)\b/i;
const SAYS_AND = /^(?:please )?(?:tell|say|let|notify|inform|announce)\b.*?,? and (?:then )?/i;
const then = (/** @type {string} */ prompt) => {
  const does = (prompt || "").split(/[.;!]\s*|,?\s+(?:and )?then\s+/i).map((s) => s.trim().replace(SAYS_AND, "").replace(/^(?:i(?:'ll| will)(?: now)?|now|then)\s+/i, ""))
    .filter((s) => s && !TELLS.test(s) && !IS_OVER.test(s)).join(", ");
  return does.charAt(0).toUpperCase() + does.slice(1);
};

/**
 * @typedef {object} Wait a row
 * @property {string} id the monitor's, or the part the app gets
 * @property {boolean} own it is the app's own work, which ends with the row
 * @property {string} icon
 * @property {boolean} [goes] it is waited for still
 * @property {boolean} [loads] it goes on by itself, and ending the wait does not end it
 * @property {string} name
 * @property {string} how how it stands, in a few words
 * @property {number} [percent] how much of it is done, where that is known
 * @property {string} then what the assistant does once it is over, "" when it only says so
 * @property {"" | "over" | "odd" | "stopped"} state it goes on, is over, went another way, or the person ended it
 * @property {{ kind: "show" | "play" | "open" | "again", label: string, place?: string } | null} act what usually follows
 */

/**
 * A monitor, as a row.
 * @param {import("@thekrystalship/krystal-chat/chat/types.js").MonitorInfo} m
 * @returns {Wait}
 */
function rowOf(m) {
  const { progress } = m;
  const row = { id: m.id, own: false, goes: false, name: progress?.name || m.description, then: then(m.prompt), loads: ["download", "game"].includes(progress?.kind), act: null };
  if (m.endedAt) {
    const at = clock(m.endedAt);
    if ((m.endedBecause || "").startsWith("stopped")) return { ...row, icon: "circle-stop", how: `${at} · Stopped by ${m.endedBecause === "stopped by the person" ? "you" : "the assistant"}`, state: "stopped" };
    if (m.endedBecause === "expired") return { ...row, icon: "triangle-alert", how: `${at} · Not finished in the time it waited`, state: "odd", act: { kind: "again", label: "Wait again" } };
    if (progress?.state === "lost") return { ...row, icon: "triangle-alert", how: `${at} · ${progress.detail}`, state: "odd" };
    const place = progress?.place;
    return {
      ...row, icon: "check", how: progress?.detail ? `${at} · ${progress.detail}` : at, state: "over",
      act: !place ? null : place.startsWith("steam:") ? { kind: "play", label: "Play", place } : place.startsWith("program:") || progress.kind === "drive" ? { kind: "open", label: "Open", place } : { kind: "show", label: "Show in folder", place },
    };
  }

  row.goes = true;
  if (m.source === "clock") return { ...row, icon: m.once ? "clock" : "repeat", how: m.nextAt ? `${clock(m.nextAt)} · ${inWords(m.nextAt)}` : m.when || "", state: "" };
  if (!progress) return { ...row, icon: "eye", how: m.lastCheck?.saw || "", state: "" };
  // Something that happens and is told each time: how often it was, in place of how it stands.
  if (!m.once) {
    const times = (m.runs || []).filter((r) => r.outcome === "woke").length;
    return { ...row, icon: ICONS[progress.kind] || "eye", how: `Each time · ${times ? `${times} so far` : "Nothing yet"}`, state: "" };
  }

  const still = progress.state === "still";
  return { ...row, icon: still ? "triangle-alert" : ICONS[progress.kind] || "eye", how: still ? `${progress.detail} · Stands still` : progress.detail, percent: progress.percent, state: still ? "odd" : "" };
}

/** Something the app gets itself, as a row. */
const rowOfOwn = (/** @type {{ id: string, name: string, how: string, percent: number }} */ g) =>
  ({ id: g.id, own: true, goes: true, icon: ICONS.model, name: g.name, how: g.how, percent: g.percent, then: "", state: /** @type {const} */ (""), act: null });

/** The soonest first: a time by when it comes, and what is on its way by how much of it is done. */
const byWhen = (a, b) => (a.source === "clock" ? Date.parse(a.nextAt) : Infinity) - (b.source === "clock" ? Date.parse(b.nextAt) : Infinity)
  || (b.progress?.percent ?? -1) - (a.progress?.percent ?? -1) || Date.parse(a.createdAt) - Date.parse(b.createdAt);

/**
 * What is waited for in the page's conversation.
 * @param {{ client: import("@thekrystalship/krystal-chat").AssistantClient, app: ReturnType<typeof import("./appLink.js").appLink>, conversationId: string }} with_
 */
function createWaits({ client, app, conversationId }) {
  const store = createStore({
    /** @type {import("@thekrystalship/krystal-chat/chat/types.js").MonitorInfo[]} */
    monitors: [],
    /** @type {{ id: string, name: string, how: string, percent: number }[]} */
    gets: [],
    /** What ended while nobody was there, until the person has looked. @type {string[]} */
    unseen: [],
    /** What the person stopped just now, which stays in the list until they leave it. @type {string[]} */
    stopped: [],
  });
  const set = store.setState;
  const log = (/** @type {string} */ what) => (/** @type {any} */ e) => app.tell({ kind: "log", text: `${what}: ${e.message}` });
  /** The endings the app was asked about, whether the person is there. @type {string[]} */
  let asked = [];

  const take = (/** @type {any[]} */ monitors) => {
    const before = new Map(store.getState().monitors.map((m) => [m.id, m]));
    const ended = monitors.filter((m) => (m.endedBecause === "woke" || m.endedBecause === "expired") && before.has(m.id) && !before.get(m.id).endedAt).map((m) => m.id);
    set({ monitors });
    if (!ended.length) return;
    asked = [...asked, ...ended];
    app.tell({ kind: "over" });
  };

  return Object.assign(store, {
    /** The page has begun: a conversation lasts as long as the app is open, and what an earlier one waited for has nobody to tell. */
    begin() {
      if (!client.monitors) return;
      client.monitors().then(
        (all) => all.filter((m) => monitorStanding(m) && m.conversationId !== conversationId).forEach((m) => client.stopMonitor(m.id).catch(log("An old wait could not be ended"))),
        log("What is waited for could not be read"),
      );
    },
    /** An event of the person's; true when it was about this. */
    handles(/** @type {any} */ e) {
      if (e.type !== "monitors.updated") return false;
      if (e.conversationId === conversationId) take(e.monitors);
      return true;
    },
    /** The app says whether the person was at the computer as something ended. */
    away(/** @type {boolean} */ on) {
      if (on) set({ unseen: [...store.getState().unseen, ...asked] });
      asked = [];
    },
    /** What the app gets itself now. */
    gets(/** @type {any[]} */ gets) { set({ gets }); },
    stop(/** @type {Wait} */ row) {
      if (row.own) { app.tell({ kind: "act", text: "stopGetting", place: row.id }); return; }
      set({ stopped: [...store.getState().stopped, row.id] });
      client.stopMonitor(row.id).catch((e) => { set({ stopped: store.getState().stopped.filter((id) => id !== row.id) }); log("A wait could not be ended")(e); });
    },
    again(/** @type {string} */ id) {
      set({ stopped: store.getState().stopped.filter((s) => s !== id), unseen: store.getState().unseen.filter((s) => s !== id) });
      client.resumeMonitor(id).catch(log("It could not be waited for again"));
    },
    open(/** @type {Wait} */ row) { app.tell({ kind: "act", text: row.act.kind === "play" ? "playGame" : "showFile", place: row.act.place }); },
    /** The person has looked at the list and left it. */
    seen() { if (store.getState().unseen.length || store.getState().stopped.length) set({ unseen: [], stopped: [] }); },
  });
}

/**
 * The rows below the bubble: what ended while the person was away, and what is waited for.
 * @param {{ monitors: any[], gets: any[], unseen: string[], stopped: string[] }} now
 */
function rowsOf({ monitors, gets, unseen, stopped }) {
  const standing = monitors.filter(monitorStanding);
  return {
    ended: monitors.filter((m) => unseen.includes(m.id) && m.endedAt).map(rowOf),
    // One that was stopped stays where it stood, for Undo.
    waiting: [...gets.map(rowOfOwn), ...monitors.filter((m) => monitorStanding(m) || stopped.includes(m.id)).sort(byWhen).map(rowOf)],
    count: standing.filter((m) => !stopped.includes(m.id)).length + gets.length,
  };
}

export { MOST, createWaits, rowOf, rowsOf };
