import { Button, IconButton, Menu, MenuItem, MenuSeparator, Meter, SettingsRow, SettingsSection, Toggle, useStore } from "@thekrystalship/krystal";
import { choices, choose } from "../choices.js";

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

const Loading = () => <Button variant="secondary" size="sm" busy>Loading</Button>;

/** @param {{ app: Store, model: Model, models: Models }} props */
function ModelRow({ app, model, models }) {
  const { id, name, bytes, state, got, unfit, failed } = model;
  const changing = models.list.some((m) => m.state === "loading");
  const { running, problem } = models.download;
  const stopped = state === "getting" && !running;
  const full = state === "absent" && models.free !== null && models.free < bytes;
  const facts = [bytes > 0 && size(bytes), state !== "used" && unfit && lower(unfit), full && `${size(models.free)} free`].filter(Boolean).join(", ");
  return (
    <SettingsRow icon="box" title={name} tone={failed || (stopped && problem) ? "danger" : undefined}
      sub={state === "getting" ? <Got got={got} bytes={bytes} more={stopped && problem ? `, ${lower(problem)}` : ""} /> : failed || facts}>
      {state === "used" && <span className="settings__quiet">In use</span>}
      {state === "loading" && <Loading />}
      {state === "here" && <Button variant="secondary" size="sm" disabled={!!unfit || changing} onClick={() => app.ask("model", { id })}>Use</Button>}
      {state === "here" && <IconButton icon="trash-2" size="sm" label={`Delete ${name}`} disabled={changing} onClick={() => app.ask("deleteModel", { id })} />}
      {state === "absent" && <Button variant="secondary" size="sm" icon="download" disabled={!!unfit || full} onClick={() => app.ask("getModel", { id })}>Download</Button>}
      {stopped && <Button variant="secondary" size="sm" icon="rotate-cw" onClick={() => app.ask("resume")}>Try again</Button>}
      {state === "getting" && <IconButton icon="x" size="sm" label={`Stop downloading ${name}`} onClick={() => app.ask("stopGetting", { id })} />}
    </SettingsRow>
  );
}

/** @param {{ app: Store, models: Models }} props */
export function ModelTab({ app, models }) {
  const think = useStore(choices, (s) => s.think);
  const changing = models.list.some((m) => m.state === "loading");
  return (
    <div className="settings__column">
      <SettingsSection icon="cpu" title="Model" action={<Button variant="secondary" size="sm" icon="folder-open" disabled={changing} onClick={() => app.ask("ownModel")}>Use a file</Button>}>
        {models.list.map((m) => <ModelRow key={m.id} app={app} model={m} models={models} />)}
      </SettingsSection>
      <SettingsSection icon="sparkles" title="Answering">
        <SettingsRow icon="lightbulb" title="Think before answering" sub="Slower">
          <Toggle on={think} label="Think before answering" onChange={(on) => choose({ think: on })} />
        </SettingsRow>
      </SettingsSection>
    </div>
  );
}

const words = (/** @type {Model} */ m) => [m.name, m.recommended && "recommended", m.state === "absent" && size(m.bytes)].filter(Boolean).join(", ");

/**
 * One of the two jobs a speech model does, and the menu that gives it to another.
 * @param {{ app: Store, models: Models, icon: string, title: string, list: Model[], kind: "hearing" | "turn", own: "ownHearing" | "ownTurn" }} props
 */
function Job({ app, models, icon, title, list, kind, own }) {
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
        <Menu label={title} placement="bottom-end" trigger={<Button variant="secondary" size="sm" aria-label={`Change: ${title}`}>Change</Button>}>
          {list.map((m) => <MenuItem key={m.id} icon={m.state === "used" ? "check" : m.state === "absent" ? "download" : "box"} onSelect={() => app.ask(kind, { id: m.id })}>{words(m)}</MenuItem>)}
          <MenuSeparator />
          <MenuItem icon="folder-open" onSelect={() => app.ask(own)}>Use a file</MenuItem>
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
