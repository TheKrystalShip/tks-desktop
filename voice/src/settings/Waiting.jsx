import React from "react";
import { Button, IconButton, Meter, Notice, Select, SettingsRow, SettingsSection, useStore } from "@thekrystalship/krystal";
import { monitorStanding, usePersonEvents } from "@thekrystalship/krystal-chat";
import { choices, choose } from "../choices.js";
import { rowOf } from "../waits.js";

const TELLS = [{ value: "aloud", label: "Aloud" }, { value: "screen", label: "On the screen" }];

/** What the row says, and how much of it is done where that is known. */
const How = ({ row }) => (
  <>{row.how}{row.then && row.state === "" && ` · Then: ${row.then}`}{row.state !== "over" && row.percent !== undefined && <span className="settings__got"><Meter value={row.percent} max={100} label={row.name} /></span>}</>
);

/**
 * What the assistant waits for and what ended today, and how it tells of it. The voice page has the same rows below the bubble.
 * @param {{ app: ReturnType<typeof import("./appSettings.js").createAppSettings>, client: import("@thekrystalship/krystal-chat").AssistantClient }} props
 */
export function Waiting({ app, client }) {
  const [list, setList] = React.useState(/** @type {any[]} */ ([]));
  const [failed, setFailed] = React.useState("");
  const aloud = useStore(choices, (s) => s.aloud);
  const read = React.useCallback(() => { client.monitors?.().then((all) => { setList(all); setFailed(""); }, (e) => setFailed(e.userMessage || "What is waited for could not be read")); }, [client]);
  React.useEffect(read, [read]);
  usePersonEvents({ client, clientKey: "settings", enabled: !!client.monitors, onEvent: (e) => { if (e.type === "monitors.updated") read(); }, onResync: read });
  const does = (/** @type {Promise<unknown>} */ what) => what.then(read, (e) => setFailed(e.userMessage || "That did not work"));

  const standing = list.filter(monitorStanding).map(rowOf);
  const ended = list.filter((m) => !monitorStanding(m)).map(rowOf);
  return (
    <div className="settings__column">
      {failed && <Notice tone="danger">{failed}</Notice>}
      <SettingsSection icon="hourglass" title="Waiting for">
        {standing.length === 0 && <SettingsRow icon="hourglass" title="Nothing" sub="“Tell me when this download is finished”" />}
        {standing.map((row) => (
          <SettingsRow key={row.id} icon={row.icon} title={row.name} sub={<How row={row} />}>
            <IconButton icon="x" size="sm" variant="ghost" label={`Stop waiting for ${row.name}`} onClick={() => does(client.stopMonitor(row.id))} />
          </SettingsRow>
        ))}
      </SettingsSection>
      {ended.length > 0 && (
        <SettingsSection icon="history" title="Ended today">
          {ended.map((row) => (
            <SettingsRow key={row.id} icon={row.icon} title={row.name} sub={row.how}>
              {row.act?.kind === "again" || row.state === "stopped" ? <Button variant="secondary" size="sm" onClick={() => does(client.resumeMonitor(row.id))}>Wait again</Button>
                : row.act && <Button variant="secondary" size="sm" onClick={() => app.ask(row.act.kind === "play" ? "playGame" : "showFile", { value: row.act.place })}>{row.act.label}</Button>}
            </SettingsRow>
          ))}
        </SettingsSection>
      )}
      <SettingsSection icon="check" title="When something is over">
        <SettingsRow icon="volume-2" title="Tell me">
          <Select variant="inline" size="sm" aria-label="Tell me" value={aloud ? "aloud" : "screen"} options={TELLS} onChange={(e) => choose({ aloud: e.target.value === "aloud" })} />
        </SettingsRow>
      </SettingsSection>
    </div>
  );
}
