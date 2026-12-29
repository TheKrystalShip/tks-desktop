import React from "react";
import { Button, ConfirmDialog, IconButton, Menu, MenuItem, MenuSeparator, Meter, SettingsRow, SettingsSection, Slider, Spinner } from "@thekrystalship/krystal";
import { Job, lower } from "./Models.jsx";

/** @typedef {import("./Settings.jsx").Store} Store */
/** @typedef {import("./appSettings.js").Files} FilesTold */
/** @typedef {import("./appSettings.js").Index} IndexTold */
/** @typedef {import("./appSettings.js").Models} Models */

const number = (/** @type {number} */ n) => n.toLocaleString("en");
const count = (/** @type {number} */ n, one = "file") => `${number(n)} ${n === 1 ? one : one + "s"}`;
const Bar = ({ value, max, label }) => <span className="settings__got"><Meter value={value} max={max || 1} label={label} /></span>;

/** What there is to do before the folders are searched whole, or what is being done. @param {{ app: Store, index: IndexTold, models: Models }} props */
function State({ app, index, models }) {
  const { state, files, done, minutes, download, got, stops, problem } = index;
  const stopped = models.download.problem;
  switch (state) {
    case "reading":
      return <SettingsRow icon="file-text" title="Reading the files" sub={files > 0 && <>{number(done)} of {count(files)}<Bar value={done} max={files} label="Read" /></>} />;
    case "getting":
      return (
        <SettingsRow icon="download" title="Downloading" tone={stopped ? "danger" : undefined} sub={<>{got} of {download} MB{stopped && `, ${lower(stopped)}`}<Bar value={got} max={download} label="Downloaded" /></>}>
          {stopped && <Button variant="secondary" size="sm" icon="rotate-cw" onClick={() => app.ask("resume")}>Try again</Button>}
          <IconButton icon="x" size="sm" label="Stop downloading" onClick={() => app.ask("stopGetting", { id: models.finding.find((m) => m.state === "used" || m.state === "getting")?.id })} />
        </SettingsRow>
      );
    case "running":
      return (
        <SettingsRow icon="search" title="Indexing" sub={<>{files > 0 ? `${number(done)} of ${count(files)}, about` : "About"} {minutes} min left<Bar value={done} max={files} label="Indexed" /></>}>
          <Button variant="secondary" size="sm" icon="square" onClick={() => app.ask("stopIndexing")}>Stop</Button>
        </SettingsRow>
      );
    case "few":
      return <SettingsRow icon="search" title={`Indexing ${count(files, "new file")}`}><Spinner size={14} /></SettingsRow>;
    case "waiting":
      return (
        <SettingsRow icon="search" title={`${count(files)} to index`} tone={problem ? "danger" : undefined}
          sub={problem || `About ${minutes} min${download ? `, ${download} MB to download first` : ""}${stops ? ". The assistant is off meanwhile" : ""}`}>
          <Button variant="primary" size="sm" icon={problem ? "rotate-cw" : "play"} onClick={() => app.ask("index")}>{problem ? "Try again" : "Start indexing"}</Button>
        </SettingsRow>
      );
    default:
      return <SettingsRow icon="check" title={`${count(files)} indexed`} sub={index.byName > 0 && `${number(index.byName)} more by name only`} />;
  }
}

/** @param {{ app: Store, index: IndexTold, models: Models }} props */
function Index({ app, index, models }) {
  const [open, setOpen] = React.useState(false);
  // What is chosen while the index of another model would go with it.
  const [changing, setChanging] = React.useState(/** @type {{ go: () => void } | null} */ (null));
  const { unread, match, matchAtFirst } = index;
  // Where the slider was moved to, until the app says the same.
  const [moved, setMoved] = React.useState(/** @type {number | null} */ (null));
  React.useEffect(() => { setMoved((n) => (n === match ? null : n)); }, [match]);
  const indexed = ["done", "few"].includes(index.state) && index.files > 0;
  const running = index.state === "running";
  return (
    <SettingsSection icon="search" title="Index">
      <State app={app} index={index} models={models} />
      {unread.length > 0 && index.state !== "reading" && (
        <SettingsRow icon="file-x" title={`${count(unread.length)} could not be read`} open={open} onOpenChange={setOpen}
          rows={unread.map((f, i) => <SettingsRow key={i} icon="file" title={f.name} sub={f.why} />)} />
      )}
      <Job app={app} models={models} icon="box" title="Model" list={models.finding} kind="finding" own="ownFinding" disabled={running}
        onChoose={(go) => { const chosen = () => { setMoved(null); go(); }; if (indexed) setChanging({ go: chosen }); else chosen(); }} />
      <SettingsRow icon="gauge" title="Use files that match at least">
        {match !== matchAtFirst && <IconButton icon="rotate-ccw" size="sm" label={`${matchAtFirst}% again`} onClick={() => { setMoved(null); app.ask("filesMatch", { number: matchAtFirst }); }} />}
        <span className="settings__slider">
          <Slider label="Use files that match at least" min={20} max={95} step={1} value={moved ?? match} onChange={setMoved} format={(n) => `${n}%`} showValue
            onChangeEnd={(n) => { if (n !== match) app.ask("filesMatch", { number: n }); }} />
        </span>
      </SettingsRow>
      {changing && (
        <ConfirmDialog title="Change the model?" confirm="Change" onClose={() => setChanging(null)} onConfirm={async () => { changing.go(); }}>
          Each model has an index of its own. {count(index.files)} will have to be indexed again.
        </ConfirmDialog>
      )}
    </SettingsSection>
  );
}

/** The folders the assistant searches, and the button that has them indexed. @param {{ app: Store, files: FilesTold, models: Models }} props */
export function Files({ app, files, models }) {
  const { folders, near, index } = files;
  const [removing, setRemoving] = React.useState(/** @type {FilesTold["folders"][0] | null} */ (null));
  return (
    <div className="settings__column">
      {index && <Index app={app} index={index} models={models} />}
      <SettingsSection icon="folder" title="Folders the assistant searches" action={(
        <Menu label="Add a folder" placement="bottom-end" trigger={<Button variant="secondary" size="sm" icon="plus">Add a folder</Button>}>
          {near.map((name) => <MenuItem key={name} icon="folder" onSelect={() => app.ask("addFolder", { id: name })}>{name}</MenuItem>)}
          {near.length > 0 && <MenuSeparator />}
          <MenuItem icon="folder-open" onSelect={() => app.ask("addFolder")}>Browse</MenuItem>
        </Menu>
      )}>
        {folders.length === 0 && <SettingsRow icon="folder" title={<span className="settings__quiet">No folders yet</span>} />}
        {folders.map((f) => (
          <SettingsRow key={f.id} icon="folder" title={f.name} tone={f.problem ? "danger" : undefined} value={f.files > 0 && !f.problem ? count(f.files) : undefined}
            sub={f.problem || `${f.path}${f.online > 0 ? `, ${number(f.online)} more only in the cloud` : ""}`}>
            <IconButton icon="x" size="sm" label={`Remove ${f.name}`} disabled={index?.state === "running"} onClick={() => setRemoving(f)} />
          </SettingsRow>
        ))}
      </SettingsSection>
      {removing && (
        <ConfirmDialog title={`Remove ${removing.name}?`} confirm="Remove" tone="danger" onClose={() => setRemoving(null)}
          onConfirm={async () => { app.ask("removeFolder", { id: removing.id }); }}>
          The assistant forgets {count(removing.files)}. The files stay where they are.
        </ConfirmDialog>
      )}
    </div>
  );
}
