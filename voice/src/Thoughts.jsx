import React from "react";
import { Button, Icon, IconButton } from "@thekrystalship/krystal";
import { lasting } from "./exchange.js";
import "./thoughts.css";

// Thoughts.jsx — what the assistant thinks, in the card below the bubble: the last lines while it goes on, and all of it once it is over and the person
// opens it. The words beside the bubble say only that it thinks (`Sides.jsx`).

// How much of what stood there before is seen again after a press on an arrow, in pixels: two lines.
const AGAIN = 36;

/** The thought at work, whose last lines show. Without words where who answers keeps them to itself. */
export function Thinking({ seconds, words }) {
  const lines = React.useRef(/** @type {HTMLDivElement | null} */ (null));
  const [more, setMore] = React.useState(false);
  React.useLayoutEffect(() => {
    const [box, text] = [lines.current, lines.current?.firstElementChild];
    setMore(!!box && !!text && text.scrollHeight > box.clientHeight);
  }, [words]);
  return (
    <div className="thoughts">
      <div className="thoughts__head"><Icon name="brain" size={14} /><span>Thinking{seconds > 0 && <span className="thoughts__time"> · {lasting(seconds)}</span>}</span></div>
      {words && <div ref={lines} className={"thoughts__live" + (more ? " thoughts__live--more" : "")}><p>{words}</p></div>}
    </div>
  );
}

/** The line above the answer that opens the thoughts. */
export const Thought = ({ seconds, open, onOpen }) => (
  <Button variant="bare" className="thoughts__fold" aria-expanded={open} onClick={onOpen}>
    <Icon name="brain" size={14} /><span>Thought for {lasting(seconds)}</span><Icon name={open ? "chevron-down" : "chevron-right"} size={14} />
  </Button>
);

/**
 * The thoughts whole, and the two arrows that move them: no wheel reaches this page.
 * @param {boolean} open
 */
export function usePages(open) {
  const text = React.useRef(/** @type {HTMLDivElement | null} */ (null));
  const [ends, setEnds] = React.useState({ up: true, down: true });
  const look = React.useCallback(() => {
    const t = text.current;
    if (t) setEnds({ up: t.scrollTop < 1, down: t.scrollTop + t.clientHeight > t.scrollHeight - 1 });
  }, []);
  React.useLayoutEffect(() => { if (open) look(); }, [open, look]);
  const move = (/** @type {1 | -1} */ way) => { const t = text.current; if (t) t.scrollTop += way * (t.clientHeight - AGAIN); };
  return {
    all: (/** @type {string[]} */ thoughts) => (
      <div ref={text} onScroll={look} className={"thoughts__all" + (ends.up ? "" : " thoughts__all--before") + (ends.down ? "" : " thoughts__all--after")}>
        {thoughts.map((t, i) => <p key={i}>{t}</p>)}
      </div>
    ),
    arrows: ends.up && ends.down ? null : (
      <span className="thoughts__arrows">
        <IconButton icon="chevron-up" size="sm" variant="ghost" label="Earlier thoughts" disabled={ends.up} onClick={() => move(-1)} />
        <IconButton icon="chevron-down" size="sm" variant="ghost" label="Later thoughts" disabled={ends.down} onClick={() => move(1)} />
      </span>
    ),
  };
}
