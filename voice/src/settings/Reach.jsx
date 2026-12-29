import React from "react";
import { Input, Select, SettingsRow, Spinner } from "@thekrystalship/krystal";

/** @typedef {import("./Settings.jsx").Store} Store */
/** @typedef {import("./appSettings.js").RemoteModel} RemoteModel */

// Stands for a key that is there: the app never tells the page the key itself.
const KEPT = "................";
// A key that was typed and not left is tried once nothing more comes.
const SETTLED = 800;

/**
 * A line the person types or pastes, told once they are done with it: as they leave it, press Enter or paste. With `settles` also after a while without a key.
 * @param {{ label: string, value: string, invalid: boolean, disabled: boolean, placeholder: string, secret?: boolean, settles?: boolean, onDone: (text: string) => void }} props
 */
function Line({ label, value, invalid, disabled, placeholder, secret = false, settles = false, onDone }) {
  const [text, setText] = React.useState(value);
  const told = React.useRef(value);
  const pasted = React.useRef(false);
  React.useEffect(() => { told.current = value; setText(value); }, [value]);
  const done = (/** @type {string} */ now) => {
    if (now === told.current) return;
    told.current = now;
    onDone(now);
  };
  React.useEffect(() => {
    if (!settles || text === told.current) return undefined;
    const waits = setTimeout(() => done(text), SETTLED);
    return () => clearTimeout(waits);
  });
  return (
    <Input className="reach__field" size="sm" mono type={secret ? "password" : "text"} autoComplete="off" spellCheck={false} aria-label={label} value={text} placeholder={placeholder} invalid={invalid} disabled={disabled}
      onFocus={(e) => { if (secret) e.target.select(); }} onPaste={() => { pasted.current = true; }}
      onChange={(e) => { setText(e.target.value); if (pasted.current) { pasted.current = false; done(e.target.value); } }}
      onBlur={() => done(text)} onKeyDown={(e) => { if (e.key === "Enter") done(text); }} />
  );
}

/**
 * Where a model runs that is not on this computer: its address and its key, and what was found there. What is typed is tried by itself.
 * @param {{ app: Store, remote: RemoteModel, changing?: boolean }} props
 */
export function Reach({ app, remote, changing = false }) {
  const { address, keyed, state, model, models, asking, plain, addressProblem, keyProblem, modelProblem } = remote;
  const reached = !addressProblem && !keyProblem && (asking || !!modelProblem || state !== "absent");
  const several = !asking && models.length > 1;
  return (
    <>
      <SettingsRow icon="link" title="Address" tone={addressProblem ? "danger" : undefined} sub={addressProblem || (plain ? "Not encrypted" : undefined)}>
        <Line label="Address" value={address} placeholder="http://192.168.1.20:8080" invalid={!!addressProblem} disabled={changing} onDone={(value) => app.ask("address", { value })} />
      </SettingsRow>
      <SettingsRow icon="key-round" title="Key" tone={keyProblem ? "danger" : undefined} sub={keyProblem || undefined}>
        <Line label="Key" value={keyed ? KEPT : ""} placeholder="If it asks for one" secret settles invalid={!!keyProblem} disabled={changing} onDone={(value) => app.ask("key", { value })} />
      </SettingsRow>
      {reached && (
        <SettingsRow icon="box" title="Model" tone={modelProblem ? "danger" : undefined} sub={modelProblem || undefined} value={asking || several ? undefined : model} mono>
          {asking && <Spinner size={14} label="Looking" />}
          {several && (
            <Select variant="inline" size="sm" aria-label="Model of the other computer" value={model} disabled={changing} onChange={(e) => app.ask("remoteModel", { id: e.target.value })}
              options={models.map((m) => ({ value: m.id, label: m.loaded ? `${m.id}, loaded` : m.id }))} />
          )}
        </SettingsRow>
      )}
    </>
  );
}
