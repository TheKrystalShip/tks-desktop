import React from "react";
import { Button, Icon, Kbd, SegmentBar, Spinner, TaskList, createStore, useResolvedTheme, useStore } from "@thekrystalship/krystal";
import { renderMarkdown } from "@thekrystalship/krystal-chat";
import { wordsOf } from "./exchange.js";
import { rowsOf } from "./waits.js";
import { Thinking, Thought, usePages } from "./Thoughts.jsx";
import { MOST } from "./waits.js";
import { Waits } from "./Waits.jsx";
import "./sides.css";

// How long the card stays once the mouse is on neither the bubble nor the card, in milliseconds: the way between them.
const CLOSING_MS = 250;
// How much of the window's foot the card leaves free, for its shadow.
const FOOT = 8;

const TASK = { pending: "pending", in_progress: "active", completed: "done", cancelled: "skipped" };
const SEGMENT = { pending: "empty", in_progress: "accent", completed: "success", cancelled: "neutral" };

const box = (/** @type {Element | null} */ el) => {
  if (!el) return [];
  const { x, y, width, height } = el.getBoundingClientRect();
  return width && height ? [{ x, y, width, height }] : [];
};

/**
 * The words beside the bubble: the person's on its left, the assistant's on its right, and the last exchange in a card below it
 * while the person points at it. The bubble is the app's own window (`src/Desktop/Bubble`), over the middle of this page.
 * No mouse reaches this page: the app tells where the person's is, and is told what stands where.
 * @param {{ exchange: ReturnType<typeof import("./exchange.js").createExchange>, app: ReturnType<typeof import("./appLink.js").appLink>, muted: boolean, waits?: ReturnType<typeof import("./waits.js").createWaits>, hidden?: boolean, saying?: boolean, quiet?: boolean, onQuiet?: () => void }} props
 */
const NOTHING = createStore({ monitors: [], gets: [], unseen: [], stopped: [] });

export function Sides({ exchange, app, waits, muted, hidden = false, saying = false, quiet = false, onQuiet }) {
  const now = useStore(exchange, (s) => s);
  // Without the words the bubble stands alone, whatever goes on.
  const shown = !hidden;
  const theme = useResolvedTheme();
  const [over, setOver] = React.useState("");
  const [open, setOpen] = React.useState(false);
  const [hot, setHot] = React.useState(-1);
  const standing = useStore(/** @type {any} */ (waits || NOTHING), (s) => s);
  const waiting = React.useMemo(() => rowsOf(standing), [standing]);
  const [copied, setCopied] = React.useState(false);
  // The thoughts stand in place of the answer, and how many rows of what is waited for fit below the rest.
  const [reads, setReads] = React.useState(false);
  const [most, setMost] = React.useState(MOST);
  const left = React.useRef(/** @type {HTMLDivElement | null} */ (null));
  const right = React.useRef(/** @type {HTMLDivElement | null} */ (null));
  const card = React.useRef(/** @type {HTMLDivElement | null} */ (null));
  const voice = React.useRef(/** @type {HTMLButtonElement | null} */ (null));
  const stop = React.useRef(/** @type {HTMLButtonElement | null} */ (null));
  const accent = React.useRef(/** @type {HTMLSpanElement | null} */ (null));

  React.useEffect(() => app.listen((message) => {
    if (message.kind === "point") { setOver(message.over); setHot(message.row ?? -1); }
    // The app takes the press, as no click reaches a window that lets the mouse through.
    if (message.kind === "press") document.elementFromPoint(message.x, message.y)?.closest("button")?.click();
  }), [app]);

  const pointed = ["bubble", "card", "voice", "stop"].includes(over);
  React.useEffect(() => {
    if (pointed) { setOpen(true); return undefined; }
    const timer = setTimeout(() => { setOpen(false); setCopied(false); setReads(false); waits?.seen(); }, CLOSING_MS);
    return () => clearTimeout(timer);
  }, [pointed, waits]);

  // A new request begins with its answer, and not with what was thought about the one before.
  React.useEffect(() => { if (now.working) setReads(false); }, [now.working]);

  // The bubble takes the palette's accent, in whatever form the palette writes it.
  React.useEffect(() => {
    const rgb = accent.current && /rgba?\((\d+)[ ,]+(\d+)[ ,]+(\d+)/.exec(getComputedStyle(accent.current).color);
    if (rgb) app.tell({ kind: "theme", accent: rgb.slice(1, 4).map(Number) });
  }, [app, theme]);

  const you = muted || !shown ? "" : now.you;
  const { cannot } = now;
  const busy = shown && open && !cannot ? now.busy : null;
  const last = !!now.asked && (now.working || !!now.answer);
  // What ended while the person was away stands in place of the last exchange, which told of it.
  const [ended, waited] = [waiting.ended.length > 0, waiting.waiting.length > 0];
  const showsLast = last && !ended;
  const showsCard = !cannot && !busy && shown && open && (showsLast || ended || waited);
  const end = shown && !cannot ? now.end : null;
  const says = shown && !cannot && !end && now.say;
  // Between two steps the one before stands, until the thought is long enough to be told.
  const ponders = shown && !end && !says && !now.records && !!now.thinks?.long;
  const step = shown && !end && !says && !ponders && now.working ? now.step : null;
  const parts = now.parts;
  // Whoever looks sees the thought as soon as there is a word of it.
  const thinksNow = !!now.thinks && (now.thinks.long || !now.step || !!now.thinks.words);
  const reading = reads && !now.working && now.thoughts.length > 0;
  const pages = usePages(reading);
  // At the bubble's foot, for whoever points at it. The speaker stays while the assistant is silent, or its silence would look like a fault.
  const showsVoice = open || quiet;
  const showsStop = open && (now.working || saying);

  // As many rows as the window has room for: what does not fit stands behind the button that counts them.
  React.useLayoutEffect(() => { setMost(MOST); }, [now.working, now.answer, now.captured, parts, reading, waiting, showsCard]);
  React.useLayoutEffect(() => {
    const tell = () => {
      const low = card.current ? card.current.offsetTop + card.current.offsetHeight : 0;
      if (waited && most > 0 && low > window.innerHeight - FOOT) setMost(most - 1);
      app.tell({ kind: "shown", sides: [...box(left.current), ...box(right.current)], card: box(card.current)[0] || null, voice: box(voice.current)[0] || null, stop: box(stop.current)[0] || null,
      crosses: [...(card.current?.querySelectorAll("[data-cross]") || [])].flatMap(box) });
    };
    tell();
    const watch = new ResizeObserver(tell);
    [left, right, card].forEach((r) => r.current && watch.observe(r.current));
    // The card slides in, and stands where it is told only once it has.
    const slid = card.current;
    slid?.addEventListener("animationend", tell);
    return () => { watch.disconnect(); slid?.removeEventListener("animationend", tell); };
  }, [app, you, end, says, step, ponders, parts, showsCard, cannot, busy, now.answer, now.records, now.captured, theme, showsVoice, showsStop, waiting, waited, reading, most]);
  React.useEffect(() => { app.tell({ kind: "waits", count: waiting.count }); }, [app, waiting.count]);

  const acts = (/** @type {{ id: string, label: string }[]} */ list) => (
    <footer className="exchange__foot exchange__acts">
      {list.map((a, i) => (
        <Button key={a.id} variant={i === 0 && list.length > 1 ? "primary" : "secondary"} size="sm" icon={{ signIn: "log-in", install: "external-link", models: "box", stopIndexing: "square" }[a.id]}
          onClick={() => app.tell({ kind: "act", text: a.id })}>{a.label}</Button>
      ))}
    </footer>
  );
  const copy = () => { app.tell({ kind: "copy", text: reading ? now.thoughts.join("\n\n") : now.answer }); setCopied(true); };

  return (
    <main className={"sides" + (over === "side" ? " sides--through" : "")}>
      <span ref={accent} className="sides__accent" />
      {you && !showsCard && (
        <div ref={left} className="side side--you"><p className={"side__words" + (now.open ? " side__words--open" : "")}>
          <span>{wordsOf(you).map((word, i) => <React.Fragment key={i}>{i > 0 && " "}<span className={i < now.sure ? "side__word" : "side__word side__word--unsure"}>{word}</span></React.Fragment>)}</span>
        </p></div>
      )}
      {(end || says || ponders || step) && !showsCard && (
        <div ref={right} className={"side side--it" + (says && now.written ? " side--written" : "")}>
          <div className="side__line">
            {end?.kind === "failed" && <span className="side__mark side__mark--failed"><Icon name="circle-alert" size={14} /></span>}
            {end?.kind === "stopped" && <span className="side__mark"><Icon name="square" size={14} /></span>}
            {says && now.over && <span className="side__mark side__mark--over"><Icon name="check" size={14} strokeWidth={2.5} /></span>}
            {ponders && <span className="side__mark"><Icon name="brain" size={14} /></span>}
            {step && !now.records && <span className="side__mark side__mark--working"><Spinner size={14} /></span>}
            {step && now.records && <span className="side__records" />}
            <p className={"side__words" + (ponders ? " side__words--thinks" : "")}>{end ? end.words : says || (ponders ? "Thinking" : now.records ? "Recording" : step?.label)}{step?.at && !now.records && <span className="side__at"> · {step.at}</span>}</p>
          </div>
          {!says && end?.kind !== "failed" && parts.length > 1 && (
            <SegmentBar className="side__parts" label="Parts of the job" segments={parts.map((p) => ({ tone: SEGMENT[p.status] }))} />
          )}
        </div>
      )}
      {ended ? <span className="waiting waiting--over"><Icon name="check" size={13} strokeWidth={3} /></span>
        : waiting.count > 0 && <span className="waiting">{waiting.count}</span>}
      {showsVoice && (
        <Button ref={voice} variant="bare" className={"foot foot--voice" + (quiet ? " foot--off" : "")} aria-label={quiet ? "Speak" : "Quiet"} aria-pressed={quiet} onClick={onQuiet}>
          <span className="foot__mark"><Icon name={quiet ? "volume-x" : "volume-2"} size={14} /></span>
        </Button>
      )}
      {/* The app takes the press on it, since what it stops is not this page's alone. */}
      {showsStop && (
        <Button ref={stop} variant="bare" className={"foot foot--stop" + (over === "stop" ? " foot--hot" : "")} aria-label="Stop">
          <span className="foot__mark"><Icon name="square" size={11} strokeWidth={3} /></span>
        </Button>
      )}
      {cannot && (
        <section ref={card} className="exchange" aria-label="The assistant cannot answer">
          {now.asked && <p className="exchange__asked">{now.asked}</p>}
          <div className="exchange__answer exchange__failed"><Icon name="circle-alert" size={14} />{cannot.words}</div>
          {acts(cannot.acts)}
        </section>
      )}
      {busy && (
        <section ref={card} className="exchange" aria-label="What the assistant is busy with">
          <div className="exchange__answer exchange__busy"><Spinner size={14} />{busy.words}</div>
          {acts(busy.acts)}
        </section>
      )}
      {showsCard && (
        <section ref={card} className="exchange" aria-label="The last exchange">
          {showsLast && <p className="exchange__asked">{now.asked}</p>}
          {!showsLast ? null : now.working ? (
            <>
              {(parts.length > 0 || !thinksNow) && (
                <TaskList size="sm" className="exchange__parts" items={parts.length
                  ? parts.map((p, i) => ({ key: i, label: p.content, status: TASK[p.status] || "pending" }))
                  : [{ label: now.step?.label ?? "Answering", status: "active" }]} />
              )}
              {thinksNow && <Thinking seconds={now.thinks.seconds} words={now.thinks.words} />}
              <footer className="exchange__foot"><span>Stop</span><Kbd size="sm">Esc</Kbd><Kbd size="sm">Esc</Kbd></footer>
            </>
          ) : (
            <>
              {now.thoughts.length > 0 && <Thought seconds={now.thought} open={reading} onOpen={() => { setReads(!reads); setCopied(false); }} />}
              {reading ? pages.all(now.thoughts) : (
                <>
                  <div className={"exchange__answer" + (now.captured ? " exchange__answer--short" : "")}>{renderMarkdown(now.answer)}</div>
                  {now.captured && (
                    <>
                      <Button variant="bare" className={"exchange__still" + (waited ? " exchange__still--small" : "")} aria-label={now.captured.plays ? `Play ${now.captured.name}` : `Open ${now.captured.name}`} onClick={() => app.tell({ kind: "act", text: "openCapture" })}>
                        <img src={now.captured.still} alt="" />
                        {now.captured.plays && <span className="exchange__play"><Icon name="play" size={16} /></span>}
                      </Button>
                      <div className="exchange__about"><span>{now.captured.name}</span><span>{now.captured.detail}</span></div>
                    </>
                  )}
                </>
              )}
              <footer className="exchange__foot">
                <Button variant="secondary" size="sm" icon={copied ? "check" : "copy"} onClick={copy}>{copied ? "Copied" : "Copy"}</Button>
                {now.captured && !reading && <Button variant="secondary" size="sm" icon="folder" onClick={() => app.tell({ kind: "act", text: "showCapture" })}>Show in folder</Button>}
                {reading && pages.arrows}
              </footer>
            </>
          )}
          {waits && !reading && <Waits rows={waiting} most={most} hot={hot} waits={waits} onAll={() => app.tell({ kind: "act", text: "waiting" })} />}
        </section>
      )}
    </main>
  );
}
