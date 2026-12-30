import { Button, Icon, IconButton, Meter } from "@thekrystalship/krystal";
import { MOST } from "./waits.js";
import "./waits.css";

/**
 * One thing that is waited for, in the list below the bubble.
 * @param {{ row: import("./waits.js").Wait, hot: boolean, onStop: () => void, onAgain: () => void, onOpen: () => void }} props
 */
function Row({ row, hot, onStop, onAgain, onOpen }) {
  const { state, act } = row;
  const goes = state === "" || (state === "odd" && row.percent !== undefined);
  const stops = row.own ? "Stop the download" : ["download", "gamepad-2"].includes(row.icon) || row.state === "odd" ? "Stop waiting. The download goes on." : "Stop waiting";
  return (
    <div className={"wait" + (state ? " wait--" + state : "")}>
      <span className="wait__mark"><Icon name={row.icon} size={16} /></span>
      <div className="wait__body">
        <span className="wait__name">{row.name}</span>
        <span className="wait__how">{state === "stopped" ? "Not waiting for it any more" : hot && goes ? stops : row.how}</span>
        {goes && row.percent !== undefined && <span className="wait__bar"><Meter value={row.percent} max={100} label={row.name} /></span>}
        {goes && row.then && <span className="wait__then"><Icon name="corner-down-right" size={12} /><span>Then: {row.then}</span></span>}
      </div>
      <span className={"wait__acts" + (hot ? " wait__acts--hot" : "")}>
        {state === "stopped" ? <Button variant="secondary" size="xs" icon="undo-2" onClick={onAgain}>Undo</Button>
          : goes ? <IconButton data-cross icon="x" size="sm" variant="ghost" label={(row.own ? "Stop " : "Stop waiting for ") + row.name} onClick={onStop} />
          : act && <Button variant="secondary" size="xs" onClick={act.kind === "again" ? onAgain : onOpen}>{act.label}</Button>}
      </span>
    </div>
  );
}

/**
 * The two parts of the card below the bubble that tell of what is waited for.
 * @param {{ rows: ReturnType<typeof import("./waits.js").rowsOf>, hot: number, waits: ReturnType<typeof import("./waits.js").createWaits>, onAll: () => void }} props
 */
export function Waits({ rows, hot, waits, onAll }) {
  const { ended, waiting } = rows;
  const shown = waiting.slice(0, MOST);
  // The app tells which cross the mouse is on by its place among them.
  let cross = 0;
  const list = (/** @type {import("./waits.js").Wait[]} */ all) => all.map((row) => {
    const at = row.state === "" || (row.state === "odd" && row.percent !== undefined) ? cross++ : -1;
    return <Row key={row.id} row={row} hot={at >= 0 && at === hot} onStop={() => waits.stop(row)} onAgain={() => waits.again(row.id)} onOpen={() => waits.open(row)} />;
  });
  return (
    <>
      {ended.length > 0 && <div className="waits"><p className="waits__head">While you were away</p>{list(ended.slice(-MOST))}</div>}
      {shown.length > 0 && <div className="waits"><p className="waits__head">Waiting for</p>{list(shown)}</div>}
      {waiting.length > shown.length && (
        <footer className="exchange__foot"><Button variant="secondary" size="sm" icon="hourglass" onClick={onAll}>All {waiting.length}</Button></footer>
      )}
    </>
  );
}
