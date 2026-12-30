import { Button, OptionList, SettingsRow, SettingsSection } from "@thekrystalship/krystal";
import { Got, SpeechModels, lower, size } from "./Models.jsx";
import { Reach } from "./Reach.jsx";

/** @typedef {import("./Settings.jsx").Store} Store */
/** @typedef {import("./appSettings.js").Models} Models */

const ICONS = { engine: "server", speech: "audio-lines", "speech-card": "server", voice: "volume-2", "smart-turn": "timer" };
const iconOf = (/** @type {string} */ id) => ICONS[id] || (id.startsWith("whisper") ? "ear" : "box");

/** @param {{ app: Store, models: Models }} props */
function Downloading({ app, models }) {
  const { parts, running, problem } = models.download;
  const now = parts.find((p) => !p.done);
  return (
    <>
      <div className="first__body">
        <SettingsSection icon="download" title="Downloading">
          {parts.map((p) => (
            <SettingsRow key={p.id} icon={p.done ? "check" : iconOf(p.id)} title={p.name} tone={p === now && problem ? "danger" : undefined} value={p === now ? undefined : size(p.bytes)}
              sub={p === now ? <Got got={p.got} bytes={p.bytes} more={problem ? `, ${lower(problem)}` : ""} /> : undefined} />
          ))}
        </SettingsSection>
      </div>
      <div className="first__foot">
        <span />
        {running && <Button variant="secondary" icon="pause" onClick={() => app.ask("pause")}>Pause</Button>}
        {!running && <Button variant="primary" icon={problem ? "rotate-cw" : "play"} onClick={() => app.ask("resume")}>{problem ? "Try again" : "Resume"}</Button>}
      </div>
    </>
  );
}

/** @param {{ app: Store, models: Models }} props */
function Choosing({ app, models }) {
  const { card, folder, free, needed, list } = models;
  const unfit = !card || !!card.problem;
  const { remote } = models;
  const found = remote.state !== "absent" && !remote.asking && !remote.addressProblem && !remote.keyProblem && !remote.modelProblem;
  const blocked = remote.chosen ? !found : unfit;
  const full = free !== null && free < needed;
  return (
    <>
      <div className="first__body">
        <SettingsSection icon="cpu" title={unfit ? "Model" : `Model for ${card.name}, ${card.gigabytes} GB`}>
          {unfit && <SettingsRow icon="cpu" title={card ? card.problem : "No NVIDIA card was found"} sub="The model has to run on another computer" />}
          {!unfit && (
            <OptionList label="Model" value={remote.chosen ? "remote" : list.find((m) => m.state === "used")?.id} onChange={(id) => app.ask("model", { id })}
              options={[
                ...list.map((m) => ({ value: m.id, label: m.name, detail: m.unfit || (m.recommended ? "Recommended" : undefined), aside: size(m.bytes), disabled: !!m.unfit })),
                { value: "remote", label: "On another computer", detail: "With its address and key" },
              ]} />
          )}
          {remote.chosen && <Reach app={app} remote={remote} />}
        </SettingsSection>
        <SpeechModels app={app} models={models} />
        <SettingsSection icon="hard-drive" title="Where to keep them">
          <SettingsRow icon="folder" title={folder} tone={full ? "danger" : undefined} sub={free === null ? undefined : `${size(free)} free${full ? `, ${size(needed)} needed` : ""}`}>
            <Button variant="secondary" size="sm" icon="folder-open" onClick={() => app.ask("folder")}>Change</Button>
          </SettingsRow>
        </SettingsSection>
      </div>
      <div className="first__foot">
        <span className="settings__quiet">{needed > 0 ? `${size(needed)} in all` : "Everything is there"}</span>
        <Button variant="primary" icon={needed > 0 ? "download" : "play"} disabled={blocked || full} onClick={() => app.ask("download")}>{needed > 0 ? "Download" : "Start"}</Button>
      </div>
    </>
  );
}

/**
 * The first start: the model for this computer, and the wait until it is there. The app closes the window when it has all it needs.
 * @param {{ app: Store, models: Models }} props
 */
export const First = ({ app, models }) => (
  <div className="first">{models.download.parts.length > 0 ? <Downloading app={app} models={models} /> : <Choosing app={app} models={models} />}</div>
);
