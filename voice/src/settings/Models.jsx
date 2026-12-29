import { Button, IconButton, Menu, MenuItem, MenuSeparator, Meter, SettingsRow, SettingsSection } from "@thekrystalship/krystal";

/** @typedef {import("./Settings.jsx").Store} Store */
/** @typedef {import("./appSettings.js").Models} Models */
/** @typedef {import("./appSettings.js").Model} Model */

/** @param {number} bytes */
export const size = (bytes) => (bytes >= 1e11 ? `${Math.round(bytes / 1e9)} GB` : bytes >= 1e9 ? `${(bytes / 1e9).toFixed(1)} GB` : `${Math.max(1, Math.round(bytes / 1e6))} MB`);

export const lower = (/** @type {string} */ text) => text[0].toLowerCase() + text.slice(1);

/** How much of a download is there, with a bar. */
export const Got = ({ got, bytes, more = "" }) => (
  <>
    {bytes >= 1e9 ? (got / 1e9).toFixed(1) : Math.round(got / 1e6)} of {size(bytes)}{more}
    <span className="settings__got"><Meter value={got} max={bytes} label="Downloaded" /></span>
  </>
);

export const Loading = () => <Button variant="secondary" size="sm" busy>Loading</Button>;

const words = (/** @type {Model} */ m) => [m.name, m.recommended && "recommended", m.state === "absent" && size(m.bytes)].filter(Boolean).join(", ");

/**
 * The job a model does beside the language model, and the menu that gives it to another. With `onChoose` the choice is told there first.
 * @param {{ app: Store, models: Models, icon: string, title: string, list: Model[], kind: "hearing" | "turn" | "finding", own: "ownHearing" | "ownTurn" | "ownFinding", disabled?: boolean, onChoose?: (go: () => void) => void }} props
 */
export function Job({ app, models, icon, title, list, kind, own, disabled = false, onChoose = (go) => go() }) {
  const used = list.find((m) => m.state === "used") || list.find((m) => m.state === "loading");
  const coming = list.find((m) => m.state === "loading" || m.state === "getting");
  const failed = list.find((m) => m.failed);
  const { running, problem } = models.download;
  const stopped = coming?.state === "getting" && !running && !models.first;
  let sub = <>{used && `${used.name}${used.recommended ? ", recommended" : ""}`}</>;
  if (failed) sub = <>{failed.name}: {failed.failed}</>;
  if (coming?.state === "getting" && !models.first) sub = <>{coming.name}, <Got got={coming.got} bytes={coming.bytes} more={stopped && problem ? `, ${lower(problem)}` : ""} /></>;
  return (
    <SettingsRow icon={icon} title={title} tone={failed || (stopped && problem) ? "danger" : undefined} sub={sub}>
      {coming?.state === "loading" && <Loading />}
      {stopped && <Button variant="secondary" size="sm" icon="rotate-cw" onClick={() => app.ask("resume")}>Try again</Button>}
      {coming?.state === "getting" && !models.first && <IconButton icon="x" size="sm" label={`Stop downloading ${coming.name}`} onClick={() => app.ask("stopGetting", { id: coming.id })} />}
      {(!coming || models.first) && (
        <Menu label={title} placement="bottom-end" trigger={<Button variant="secondary" size="sm" disabled={disabled} aria-label={`Change: ${title}`}>Change</Button>}>
          {list.map((m) => <MenuItem key={m.id} icon={m.state === "used" ? "check" : m.state === "absent" ? "download" : "box"} onSelect={() => { if (m.state !== "used") onChoose(() => app.ask(kind, { id: m.id })); }}>{words(m)}</MenuItem>)}
          <MenuSeparator />
          <MenuItem icon="folder-open" onSelect={() => onChoose(() => app.ask(own))}>Use a file</MenuItem>
        </Menu>
      )}
    </SettingsRow>
  );
}

/** The models that hear, and what may take their place. @param {{ app: Store, models: Models }} props */
export const SpeechModels = ({ app, models }) => (
  <SettingsSection icon="box" title="Speech models">
    <Job app={app} models={models} icon="ear" title="Understands what I say" list={models.hearing} kind="hearing" own="ownHearing" />
    <Job app={app} models={models} icon="timer" title="Hears that I have finished" list={models.turn} kind="turn" own="ownTurn" />
  </SettingsSection>
);
