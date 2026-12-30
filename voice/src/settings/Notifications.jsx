import React from "react";
import { Button, Input, SettingsRow, SettingsSection, Toggle } from "@thekrystalship/krystal";

/** @typedef {import("./appSettings.js").NoticeProgram} NoticeProgram */

const clock = (/** @type {string} */ at) => new Date(at).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
const byName = (/** @type {NoticeProgram} */ a, /** @type {NoticeProgram} */ b) => Number(b.on) - Number(a.on) || a.name.localeCompare(b.name);

/**
 * Whose notifications the assistant may see, over all programs the system lists: those that are on, those the system knows to send some, and the rest folded.
 * @param {{ app: import("./Settings.jsx").Store, notices: import("./appSettings.js").Notices, system: string }} props
 */
export function Notifications({ app, notices, system }) {
  const [find, setFind] = React.useState("");
  const [open, setOpen] = React.useState(false);
  const { shown, goes, programs } = notices;
  const wanted = find.trim().toLowerCase();
  const kept = programs.reduce((n, p) => n + p.kept, 0);
  const near = programs.filter((p) => (wanted ? p.name.toLowerCase().includes(wanted) : p.on || p.sends)).sort(byName);
  const rest = wanted ? [] : programs.filter((p) => !p.on && !p.sends).sort(byName);
  const row = (/** @type {NoticeProgram} */ p) => (
    <SettingsRow key={p.id} icon="app-window" title={p.name} sub={p.on ? (p.kept ? `${p.kept} today, the last at ${clock(p.last)}` : "None today") : undefined}>
      <Toggle on={p.on} label={`The assistant may see the notifications of ${p.name}`} onChange={(on) => app.ask("notices", { id: p.id, on })} />
    </SettingsRow>
  );
  return (
    <SettingsSection icon="bell" title="Notifications the assistant may see" action={(
      <span className="settings__find">
        <Input size="sm" type="search" aria-label="Find a program" placeholder="Find a program" value={find} onChange={(e) => setFind(e.target.value)} />
        {kept > 0 && <Button variant="secondary" size="sm" icon="trash-2" onClick={() => app.ask("forgetNotices")}>Erase {kept}</Button>}
      </span>
    )}>
      {!shown && (
        <SettingsRow icon="bell-off" title="Notifications" tone="danger" sub={`Switched off in ${system}`}>
          <Button variant="secondary" size="sm" icon="external-link" onClick={() => app.ask("openNotices")}>Open {system} settings</Button>
        </SettingsRow>
      )}
      {goes && <SettingsRow icon="cloud-upload" title={`What it looks up goes to ${goes}`} />}
      {near.map(row)}
      {wanted && near.length === 0 && <SettingsRow icon="search" title={<span className="settings__quiet">No program of that name</span>} />}
      {rest.length > 0 && <SettingsRow icon="layout-grid" title={`${rest.length} more ${rest.length === 1 ? "program" : "programs"}`} open={open} onOpenChange={setOpen} rows={rest.map(row)} />}
    </SettingsSection>
  );
}
