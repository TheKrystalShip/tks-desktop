import React from "react";
import { Button, Combobox, IconButton, Menu, MenuItem, Meter, Select, SettingsRow, SettingsSection, Toggle, useStore } from "@thekrystalship/krystal";
import { choices, choose } from "../choices.js";
import { Got, Loading, lower, size } from "./Models.jsx";
import { Reach } from "./Reach.jsx";

/** @typedef {import("./Settings.jsx").Store} Store */
/** @typedef {import("./appSettings.js").Models} Models */
/** @typedef {import("./appSettings.js").OnlineAgent} OnlineAgent */
/**
 * @typedef {object} Provider whoever may answer, as one entry of the list: this computer, another one, or another company's agent
 * @property {string} id
 * @property {string} name
 * @property {React.ReactNode} mark
 * @property {string} goes where the person's words go, in the line under the name
 * @property {OnlineAgent["state"] | "unset" | "unfit"} state `unset` is still to be set up, `unfit` cannot answer on this computer
 * @property {number} bytes what is to be got before it can answer
 * @property {number} got
 * @property {string | null} trouble why it did not start, or cannot answer
 * @property {string} [model] the model it answers with, by its name
 * @property {boolean} [signIn] nobody is signed in to it
 * @property {"Install" | "Update"} [get] what the person has to do with its maker's program before it can be used
 * @property {boolean} [broken] that program is not there, or cannot be used
 * @property {React.ReactNode} rows what it reports, a row each; null while there is nothing
 * @property {() => void} use
 */

const OWN_FILE = "own file";
const ICONS = { model: "box", thought_level: "gauge", speed: "zap" };
const USED = { PT5H: { icon: "timer", title: "Used in 5 hours" }, P7D: { icon: "calendar", title: "Used this week" }, "free-requests": { icon: "ticket", title: "Free requests today" } };
// A longer list of choices is searched.
const PLAIN = 12;
const UNFIT = { blind: "cannot see the screen", "no-tools": "cannot use the computer", mute: "does not write", later: "answers hours later" };

const rgb = (/** @type {number[]} */ [r, g, b]) => `rgb(${r} ${g} ${b})`;

/** The bubble while this one answers, as small as an icon: its colour, and who sits in it. @param {{ look?: OnlineAgent["look"] }} props */
const Mark = ({ look }) => (
  <svg className="answers__mark" viewBox="-36 -36 72 72" aria-hidden="true">
    <circle r="36" fill={look ? rgb(look.colour) : "currentColor"} />
    {look?.rows?.flatMap((row, y) => [...row.matchAll(/#+/g)].map((m) => (
      <rect key={`${y} ${m.index}`} x={(m.index - row.length / 2) * look.width} y={(y - look.rows.length / 2) * look.height} width={m[0].length * look.width} height={look.height} fill={rgb(look.ink)} />
    )))}
  </svg>
);

/** The hour, or the day for what is not within the next one. @param {string} at */
const when = (at) => {
  const then = new Date(at);
  return then.getTime() - Date.now() < 24 * 60 * 60 * 1000 ? then.toLocaleTimeString("en", { hour: "2-digit", minute: "2-digit", hourCycle: "h23" }) : then.toLocaleDateString("en", { weekday: "long" });
};

/** Why it cannot answer; null when it can. @param {import("./appSettings.js").Standing | null} standing @param {string} [model] the model that answers, by its name */
const cannot = (standing, model) => {
  switch (standing?.state) {
    case "signed-out": return "Not signed in";
    case "spent": return standing.lacks === "credits" ? "No credits left"
      : `${standing.lacks === "free-requests" ? "No free requests left" : "Nothing left to use"}${standing.until ? ` until ${when(standing.until)}` : ""}`;
    // What stands before the colon is its maker.
    case "busy": return `${model ? model.split(": ").at(-1) : "The model"} is overloaded`;
    case "no-models": return "Your account has no models";
    case "unreachable": return "Cannot be reached";
    case "down": return "Its program does not start";
    case "refused": return "Does not work, the logs say more";
    default: return null;
  }
};

/** @param {{ app: Store, models: Models, provider: Provider, changing: boolean, open: boolean, onOpenChange: (open: boolean) => void }} props */
function Entry({ app, models, provider, changing, open, onOpenChange }) {
  const { id, name, mark, goes, state, bytes, got, trouble, model, signIn, get, broken, rows, use } = provider;
  const { running, problem } = models.download;
  const stopped = state === "getting" && !running;
  // What is got is unpacked beside itself first.
  const full = state === "absent" && models.free !== null && models.free < 3 * bytes;
  let sub = <>{state === "missing" && "Not installed. "}{state === "absent" && bytes > 0 && `${size(bytes)}. `}{full && `${size(models.free)} free. `}{goes}</>;
  if (state === "getting") sub = <Got got={got} bytes={bytes} more={stopped && problem ? `, ${lower(problem)}` : ""} />;
  else if (state === "signing") sub = <>Waiting for the sign-in in your browser</>;
  else if (trouble) sub = <>{trouble}</>;
  const ask = (/** @type {string} */ kind) => () => app.ask(kind, { id });
  return (
    <SettingsRow mark={mark} title={name} sub={sub} tone={trouble || (stopped && problem) ? "danger" : undefined} value={open ? undefined : model}
      rows={rows} open={open} onOpenChange={onOpenChange}>
      {state === "used" && !signIn && !broken && <span className="answers__used">In use</span>}
      {get && (state === "missing" || state === "used") && <Button variant="secondary" size="sm" icon="external-link" aria-label={`${get} ${name}`} onClick={ask("install")}>{get}</Button>}
      {state === "used" && signIn && !broken && <Button variant="secondary" size="sm" icon="log-in" onClick={ask("signIn")}>Sign in</Button>}
      {state === "unset" && !open && <Button variant="secondary" size="sm" aria-label={`Set up ${name}`} onClick={() => onOpenChange(true)}>Set up</Button>}
      {(state === "unfit" || (state === "unset" && open)) && <Button variant="secondary" size="sm" aria-label={`Use ${name}`} disabled>Use</Button>}
      {(state === "here" || state === "absent") && <Button variant="secondary" size="sm" aria-label={`Use ${name}`} disabled={changing || full} onClick={use}>Use</Button>}
      {state === "loading" && <Loading />}
      {state === "signing" && <Button variant="secondary" size="sm" icon="external-link" onClick={ask("signIn")}>Open again</Button>}
      {stopped && <Button variant="secondary" size="sm" icon="rotate-cw" onClick={() => app.ask("resume")}>Try again</Button>}
      {(state === "getting" || state === "signing") && <IconButton icon="x" size="sm" label={state === "getting" ? `Stop downloading ${name}` : "Stop signing in"} onClick={ask("stopGetting")} />}
    </SettingsRow>
  );
}

// ---- this computer ---------------------------------------------------------------------------------

/** The model of this computer: those that are there, and those that can be got. @param {{ app: Store, models: Models, changing: boolean }} props */
function LocalModel({ app, models, changing }) {
  const { list, free, download } = models;
  const coming = list.find((m) => m.state === "getting");
  if (coming) {
    const stopped = !download.running;
    return (
      <SettingsRow icon="box" title="Model" tone={stopped && download.problem ? "danger" : undefined}
        sub={<Got got={coming.got} bytes={coming.bytes} more={`, ${coming.name}${stopped && download.problem ? `, ${lower(download.problem)}` : ""}`} />}>
        {stopped && <Button variant="secondary" size="sm" icon="rotate-cw" onClick={() => app.ask("resume")}>Try again</Button>}
        <IconButton icon="x" size="sm" label={`Stop downloading ${coming.name}`} onClick={() => app.ask("stopGetting", { id: coming.id })} />
      </SettingsRow>
    );
  }
  const option = (/** @type {import("./appSettings.js").Model} */ m) => {
    const full = m.state === "absent" && free !== null && free < m.bytes;
    const why = m.unfit ? lower(m.unfit) : full && `${size(free)} free`;
    return <option key={m.id} value={m.id} disabled={!!why && m.id !== models.model}>{[m.name, m.state === "absent" && size(m.bytes), why].filter(Boolean).join(", ")}</option>;
  };
  const absent = list.filter((m) => m.state === "absent");
  return (
    <SettingsRow icon="box" title="Model">
      <Select className="answers__model" variant="inline" size="sm" aria-label="Model of this computer" value={models.model} disabled={changing}
        onChange={(e) => (e.target.value === OWN_FILE ? app.ask("ownModel") : app.ask("model", { id: e.target.value }))}>
        <optgroup label="On the disk">{list.filter((m) => m.state !== "absent").map(option)}</optgroup>
        {absent.length > 0 && <optgroup label="To download">{absent.map(option)}</optgroup>}
        <option value={OWN_FILE}>Use a file</option>
      </Select>
    </SettingsRow>
  );
}

/** What the app got of the models, and the way to be rid of one. @param {{ app: Store, models: Models, answers: boolean, changing: boolean }} props */
function LocalDisk({ app, models, answers, changing }) {
  const here = models.list.filter((m) => !m.own && (m.state === "used" || m.state === "here" || m.state === "loading"));
  if (here.length === 0) return null;
  const inUse = (/** @type {{ id: string }} */ m) => answers && m.id === models.model;
  return (
    <SettingsRow icon="hard-drive" title="On the disk" sub={here.map((m) => m.name).join(", ")} value={size(here.reduce((all, m) => all + m.bytes, 0))}>
      {here.some((m) => !inUse(m)) && (
        <Menu label="Delete a model" placement="bottom-end" trigger={<Button variant="secondary" size="sm" disabled={changing}>Delete</Button>}>
          {here.map((m) => <MenuItem key={m.id} disabled={inUse(m)} sub={inUse(m) ? "In use" : size(m.bytes)} onSelect={() => app.ask("delete", { id: m.id })}>{m.name}</MenuItem>)}
        </Menu>
      )}
    </SettingsRow>
  );
}

/** @returns {Provider} */
const thisComputer = (/** @type {Store} */ app, /** @type {Models} */ models, /** @type {boolean} */ think, /** @type {boolean} */ changing) => {
  const { list, online, card, remote } = models;
  if (!card || card.problem) {
    return { id: "", name: "This computer", mark: <Mark />, goes: card?.problem || "Needs an NVIDIA card", state: "unfit", bytes: 0, got: 0, trouble: null, rows: null, use: () => {} };
  }
  const chosen = list.find((m) => m.id === models.model);
  const failed = list.find((m) => m.failed);
  const loads = list.some((m) => m.state === "loading");
  const answers = online.every((a) => a.state !== "used") && remote.state !== "used";
  // Another of its models that comes is told in its own row: this one answers meanwhile.
  const state = loads ? "loading" : list.some((m) => m.state === "used") ? "used" : !chosen || chosen.state === "absent" ? "absent" : chosen.state === "getting" ? "getting" : "here";
  return {
    id: chosen?.id ?? "", name: "This computer", mark: <Mark />, goes: "Your words and screenshots stay here", state, bytes: chosen?.bytes ?? 0, got: chosen?.got ?? 0, model: chosen?.name,
    trouble: failed ? (failed === chosen ? failed.failed : `${failed.name}: ${lower(failed.failed)}`) : null,
    use: () => app.ask("local"),
    rows: (
      <>
        {state !== "getting" && <LocalModel app={app} models={models} changing={changing} />}
        <SettingsRow icon="lightbulb" title="Think before answering">
          <Toggle on={think} label="Think before answering" onChange={(on) => choose({ think: on })} />
        </SettingsRow>
        <LocalDisk app={app} models={models} answers={answers} changing={changing} />
      </>
    ),
  };
};

// ---- another computer ------------------------------------------------------------------------------

/** @returns {Provider} */
const anotherComputer = (/** @type {Store} */ app, /** @type {import("./appSettings.js").RemoteModel} */ remote, /** @type {boolean} */ think, /** @type {boolean} */ changing, /** @type {string} */ sent) => {
  const { host, state, model, away, failed, asking, addressProblem, keyProblem, modelProblem } = remote;
  const wrong = asking || !!addressProblem || !!keyProblem || !!modelProblem;
  const ready = state === "used" || state === "loading" || (state === "here" && !wrong);
  return {
    id: "remote", name: "Another computer", mark: <Mark />, state: ready ? state : "unset", bytes: 0, got: 0, model: ready ? model : undefined,
    goes: host ? `${sent} go to ${host}` : "A model that runs on a computer of yours",
    trouble: away ? `${host} cannot be reached` : failed,
    use: () => app.ask("answers", { id: "remote" }),
    rows: (
      <>
        <Reach app={app} remote={remote} changing={changing} />
        {ready && (
          <SettingsRow icon="lightbulb" title="Think before answering">
            <Toggle on={think} label="Think before answering" onChange={(on) => choose({ think: on })} />
          </SettingsRow>
        )}
      </>
    ),
  };
};

// ---- another company's agent -----------------------------------------------------------------------

const dollars = (/** @type {number} */ price) => `$${price < 0.1 ? price.toFixed(3).replace(/0$/, "") : price.toFixed(2)}`;

/** What stands beside a choice: why it cannot be made, or what it costs for a million tokens. @param {import("./appSettings.js").Choice} choice */
const beside = ({ unfit, priceIn, priceOut }) => {
  if (unfit) return UNFIT[unfit] || "cannot be used here";
  if (typeof priceIn !== "number" || typeof priceOut !== "number") return undefined;
  return priceIn === 0 && priceOut === 0 ? "Free" : `${dollars(priceIn)} in, ${dollars(priceOut)} out`;
};

/** What an agent lets be set, drawn by what it is: a choice as a list, a switch as one. */
function Option({ app, agent, option, changing }) {
  const { id, name, category, value, choices: offered } = option;
  const set = (/** @type {string} */ to) => app.ask("option", { id: agent.id, option: id, value: to });
  const label = `${name} of ${agent.name}`;
  return (
    <SettingsRow icon={ICONS[category] || "sliders-horizontal"} title={name}>
      {offered?.length > PLAIN ? (
        <Combobox className="answers__search" size="sm" aria-label={label} value={value} disabled={changing} empty="No such one" onFocus={(e) => e.target.select()} onChange={(to) => to && to !== value && set(to)}
          options={offered.map((c) => ({ value: c.id, label: c.name, detail: beside(c), disabled: !!c.unfit }))} />
      ) : offered?.length ? (
        <Select variant="inline" size="sm" aria-label={label} value={value} disabled={changing} onChange={(e) => set(e.target.value)} options={offered.map((c) => ({ value: c.id, label: c.name }))} />
      ) : <Toggle on={value === "true"} label={label} disabled={changing} onChange={(on) => set(String(on))} />}
    </SettingsRow>
  );
}

/** @returns {Provider} */
const agentOf = (/** @type {Store} */ app, /** @type {OnlineAgent} */ agent, /** @type {boolean} */ changing, /** @type {string} */ sent) => {
  const { id, name, goes, bytes, state, got, failed, standing, options, disk, look, problem, installed, page = true } = agent;
  const model = options.find((o) => o.category === "model");
  const answers = model?.choices?.find((c) => c.id === model.value)?.name;
  const account = [standing?.account, standing?.email].filter(Boolean).join(", ");
  const ready = state === "used" || state === "here" || state === "loading";
  return {
    id, name, mark: <Mark look={look} />, goes: `${sent} go to ${goes}`, state, bytes, got,
    trouble: (problem && (installed || state === "used") ? problem : null) || failed || (state === "used" ? cannot(standing, answers) : null),
    signIn: standing?.state === "signed-out",
    get: problem && page ? (installed ? "Update" : "Install") : undefined, broken: !!problem,
    model: answers,
    use: () => app.ask("answers", { id }),
    rows: ready && (options.length > 0 || disk > 0) ? (
      <>
        {options.map((o) => <Option key={o.id} app={app} agent={agent} option={o} changing={changing} />)}
        {(standing?.used || []).map((u) => ({ ...u, as: USED[u.what || u.window] })).filter((u) => u.as).map((u) => (
          <SettingsRow key={u.as.title} icon={u.as.icon} title={u.as.title}>
            <span className="answers__part">
              <Meter value={u.percent} max={100} label={u.as.title} />
              <span className="settings__quiet">{typeof u.count === "number" ? `${u.count} of ${u.most}` : `${Math.round(u.percent)}%`}{u.until && `, until ${when(u.until)}`}</span>
            </span>
          </SettingsRow>
        ))}
        {typeof standing?.credits === "number" && <SettingsRow icon="wallet" title="Credits" value={standing.credits > 0 ? `$${standing.credits.toFixed(2)}` : "None"} />}
        {account && <SettingsRow icon="user" title="Account" value={account} />}
        {disk > 0 && (
          <SettingsRow icon="hard-drive" title="On the disk" value={size(disk)}>
            {state === "here" && <Button variant="secondary" size="sm" aria-label={`Delete ${name}`} disabled={changing} onClick={() => app.ask("delete", { id })}>Delete</Button>}
          </SettingsRow>
        )}
      </>
    ) : null,
  };
};

/**
 * Who answers: this computer, another one and every agent that may take its place, each an entry of the same kind with what it reports under it.
 * The one in use, or on its way to be, stands open until the person opens another.
 * @param {{ app: Store, models: Models, files?: boolean, notices?: boolean }} props `files`: the assistant searches folders of the person's, and pieces of what is in them go where the words go;
 *   `notices`: the same of the notifications it may see
 */
export function Answers({ app, models, files = false, notices = false }) {
  const goes = ["screenshots", files && "pieces of your files", notices && "the notifications it looks up"].filter(Boolean);
  const sent = `Your words${goes.length > 1 ? ", " : ""}${goes.slice(0, -1).join(", ")} and ${goes.at(-1)}`;
  const think = useStore(choices, (s) => s.think);
  const changing = [...models.list, ...models.online, models.remote].some((m) => m.state === "loading");
  const providers = [thisComputer(app, models, think, changing), anotherComputer(app, models.remote, think, changing, sent), ...models.online.map((a) => agentOf(app, a, changing, sent))];
  const inUse = (providers.find((p) => p.state === "loading") || providers.find((p) => p.state === "used"))?.name;
  const [opened, setOpened] = React.useState(/** @type {string | null | undefined} */ (undefined));
  React.useEffect(() => { if (inUse) setOpened(undefined); }, [inUse]);
  const open = opened === undefined ? inUse : opened;
  return (
    <div className="settings__column">
      <SettingsSection icon="message-circle" title="Who answers">
        {providers.map((p) => (
          <Entry key={p.name} app={app} models={models} provider={p} changing={changing} open={open === p.name} onOpenChange={(on) => setOpened(on ? p.name : null)} />
        ))}
      </SettingsSection>
    </div>
  );
}
