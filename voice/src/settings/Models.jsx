import { Button, IconButton, Menu, MenuItem, MenuSeparator, Meter, Select, SettingsRow, SettingsSection, Toggle, useStore } from "@thekrystalship/krystal";
import { choices, choose } from "../choices.js";

/** @typedef {import("./Settings.jsx").Store} Store */
/** @typedef {import("./appSettings.js").Models} Models */
/** @typedef {import("./appSettings.js").Model} Model */
/** @typedef {import("./appSettings.js").OnlineAgent} OnlineAgent */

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

/** Whether one is being changed to, and so no other can be. @param {Models} models */
const changes = (models) => [...models.list, ...models.online].some((m) => m.state === "loading");

const Loading = () => <Button variant="secondary" size="sm" busy>Loading</Button>;

/** @param {{ app: Store, model: Model, models: Models }} props */
function ModelRow({ app, model, models }) {
  const { id, name, bytes, state, got, own, unfit, failed } = model;
  const changing = changes(models);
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
      {state === "here" && !own && <IconButton icon="trash-2" size="sm" label={`Delete ${name}`} disabled={changing} onClick={() => app.ask("deleteModel", { id })} />}
      {state === "absent" && <Button variant="secondary" size="sm" icon="download" disabled={!!unfit || full} onClick={() => app.ask("getModel", { id })}>Download</Button>}
      {stopped && <Button variant="secondary" size="sm" icon="rotate-cw" onClick={() => app.ask("resume")}>Try again</Button>}
      {state === "getting" && <IconButton icon="x" size="sm" label={`Stop downloading ${name}`} onClick={() => app.ask("stopGetting", { id })} />}
    </SettingsRow>
  );
}

/** @param {{ app: Store, models: Models }} props */
export function ModelTab({ app, models }) {
  const think = useStore(choices, (s) => s.think);
  const changing = changes(models);
  return (
    <div className="settings__column">
      <SettingsSection icon="cpu" title="On this computer" action={<Button variant="secondary" size="sm" icon="folder-open" disabled={changing} onClick={() => app.ask("ownModel")}>Use a file</Button>}>
        {models.list.map((m) => <ModelRow key={m.id} app={app} model={m} models={models} />)}
        {models.online.every((a) => a.state !== "used") && (
          <SettingsRow icon="lightbulb" title="Think before answering" sub="Slower">
            <Toggle on={think} label="Think before answering" onChange={(on) => choose({ think: on })} />
          </SettingsRow>
        )}
      </SettingsSection>
      <SettingsSection icon="globe" title="Online">
        {models.online.map((a) => <AgentRows key={a.id} app={app} agent={a} models={models} />)}
      </SettingsSection>
    </div>
  );
}

const USED = { PT5H: { icon: "timer", title: "Used in 5 hours" }, P7D: { icon: "calendar", title: "Used this week" } };

/** The hour of today, or the day it is on. @param {string} at */
const when = (at) => {
  const then = new Date(at);
  return then.toDateString() === new Date().toDateString() ? then.toLocaleTimeString("en", { hour: "2-digit", minute: "2-digit", hourCycle: "h23" }) : then.toLocaleDateString("en", { weekday: "long" });
};

/** Why it cannot answer; null when it can. @param {import("./appSettings.js").Standing | null} standing */
const trouble = (standing) => {
  switch (standing?.state) {
    case "signed-out": return "Not signed in";
    case "spent": return `Nothing left to use${standing.until ? ` until ${when(standing.until)}` : ""}`;
    case "unreachable": return "Cannot be reached";
    case "down": return "Its program does not start";
    default: return null;
  }
};

/**
 * Another company's agent, on the person's own account with it. One press gets it, signs them in and has it answer.
 * @param {{ app: Store, agent: OnlineAgent, models: Models }} props
 */
function AgentRows({ app, agent, models }) {
  const { id, name, goes, bytes, state, got, failed, standing } = agent;
  const { running, problem } = models.download;
  const changing = changes(models);
  const stopped = state === "getting" && !running;
  const full = state === "absent" && models.free !== null && models.free < 3 * bytes;
  const cannot = state === "used" ? trouble(standing) : null;
  const account = [standing?.account, standing?.email].filter(Boolean).join(", ");
  let sub = <>{[state === "absent" && `${size(bytes)}. `, full && `${size(models.free)} free. `, `Your words and screenshots go to ${goes}`]}</>;
  if (state === "getting") sub = <Got got={got} bytes={bytes} more={stopped && problem ? `, ${lower(problem)}` : ""} />;
  else if (state === "signing") sub = <>Waiting for the sign-in in your browser</>;
  else if (failed || cannot) sub = <>{failed || cannot}</>;
  else if (state === "used" && account) sub = <>{account}</>;
  const ask = (/** @type {string} */ kind) => () => app.ask(kind, { id });
  return (
    <>
      <SettingsRow icon="cloud" title={name} tone={failed || cannot || (stopped && problem) ? "danger" : undefined} sub={sub}>
        {state === "used" && standing?.state !== "signed-out" && <span className="settings__quiet">In use</span>}
        {state === "used" && standing?.state === "signed-out" && <Button variant="secondary" size="sm" icon="log-in" onClick={ask("signIn")}>Sign in</Button>}
        {(state === "here" || state === "absent") && <Button variant="secondary" size="sm" aria-label={`Use ${name}`} disabled={changing || full} onClick={ask("answers")}>Use</Button>}
        {state === "loading" && <Loading />}
        {state === "signing" && <Button variant="secondary" size="sm" icon="external-link" onClick={ask("signIn")}>Open again</Button>}
        {stopped && <Button variant="secondary" size="sm" icon="rotate-cw" onClick={() => app.ask("resume")}>Try again</Button>}
        {(state === "getting" || state === "signing") && <IconButton icon="x" size="sm" label={state === "getting" ? `Stop downloading ${name}` : "Stop signing in"} onClick={ask("stopGetting")} />}
      </SettingsRow>
      {state === "used" && !!standing?.models?.length && (
        <SettingsRow icon="box" title="Model">
          <Select variant="inline" size="sm" aria-label={`Model of ${name}`} value={standing.model} disabled={changing} onChange={(e) => app.ask("onlineModel", { id: e.target.value })}
            options={standing.models.map((m) => ({ value: m.id, label: m.name }))} />
        </SettingsRow>
      )}
      {state === "used" && (standing?.used || []).filter((u) => USED[u.window]).map((u) => (
        <SettingsRow key={u.window} icon={USED[u.window].icon} title={USED[u.window].title}>
          <span className="online__used">
            <Meter value={u.percent} max={100} label={USED[u.window].title} />
            <span className="settings__quiet">{Math.round(u.percent)}%{u.until && `, until ${when(u.until)}`}</span>
          </span>
        </SettingsRow>
      ))}
    </>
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
