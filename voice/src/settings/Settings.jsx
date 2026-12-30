import React from "react";
import {
  Button, IconButton, Input, Menu, MenuItem, MenuSeparator, Meter, Select, SettingsRow, Slider, SettingsSection, Tab, TabList, TabPanel, Tabs, THEME_OPTS, ThemePicker, Toggle, useResolvedTheme, useStore,
} from "@thekrystalship/krystal";
import { AssistantMemory, chatAudio } from "@thekrystalship/krystal-chat";
import { COMMANDS, plain, problemOf, wordFor } from "../spokenWords.js";
import { choices, choose } from "../choices.js";
import { First } from "./First.jsx";
import { Answers } from "./Answers.jsx";
import { Waiting } from "./Waiting.jsx";
import { Files } from "./Files.jsx";
import { Notifications } from "./Notifications.jsx";
import { Got, SpeechModels, size } from "./Models.jsx";
import { useDevices, useMicrophoneLevel } from "./useDevices.js";
import "./settings.css";

/** @typedef {ReturnType<typeof import("./appSettings.js").createAppSettings>} Store */

// A web view that plays only where the system does has no speaker to choose.
const picksSpeaker = "setSinkId" in HTMLMediaElement.prototype || "sinkId" in HTMLMediaElement.prototype;

function Voice({ app, system }) {
  const { microphone, speaker } = useStore(choices, (s) => s);
  const { state, level } = useMicrophoneLevel(microphone);
  const { microphones, speakers } = useDevices(state === "open", system);
  return (
    <SettingsSection icon="mic" title="Voice">
      {state === "denied" ? (
        <SettingsRow icon="mic-off" title="Microphone" tone="danger" sub={`${system} does not let the assistant hear`}>
          <Button variant="secondary" size="sm" icon="external-link" onClick={() => app.ask("openMicrophone")}>{system === "Windows" ? "Open Windows settings" : "Open sound settings"}</Button>
        </SettingsRow>
      ) : (
        <SettingsRow icon="mic" title="Microphone" tone={state === "missing" ? "danger" : undefined}
          sub={state === "missing" ? "None is connected" : <span className="settings__level"><Meter value={level * 100} max={100} label="What the microphone hears" /></span>}>
          <Select variant="inline" size="sm" aria-label="Microphone" value={microphone} options={microphones} onChange={(e) => choose({ microphone: e.target.value })} />
        </SettingsRow>
      )}
      {picksSpeaker && (
        <SettingsRow icon="volume-2" title="Speaker">
          <Select variant="inline" size="sm" aria-label="Speaker" value={speaker} options={speakers} onChange={(e) => choose({ speaker: e.target.value })} />
        </SettingsRow>
      )}
    </SettingsSection>
  );
}

function General({ app, told }) {
  const words = useStore(choices, (s) => s.words);
  return (
    <div className="settings__column">
      <Voice app={app} system={told.system} />
      <SettingsSection icon="monitor" title="On the screen">
        <SettingsRow icon="monitor" title="Monitor">
          <Select variant="inline" size="sm" aria-label="Monitor" value={told.monitor} onChange={(e) => app.ask("monitor", { number: Number(e.target.value) })}
            options={told.monitors.map((m) => ({ value: m.number, label: `${m.number}, ${m.width} x ${m.height}` }))} />
        </SettingsRow>
        <SettingsRow icon="captions" title="Words beside the bubble">
          <Toggle on={words} label="Words beside the bubble" onChange={(on) => choose({ words: on })} />
        </SettingsRow>
      </SettingsSection>
      {told.startsAtSignIn !== null && (
        <SettingsSection icon="power" title="Start">
          <SettingsRow icon="power" title={`Start with ${told.system}`}>
            <Toggle on={told.startsAtSignIn} label={`Start with ${told.system}`} onChange={(on) => app.ask("startAtSignIn", { on })} />
          </SettingsRow>
        </SettingsSection>
      )}
    </div>
  );
}

const THREADS = [1, 2, 4, 6, 8];
const SAMPLE = "This is how fast I speak.";
const seconds = (/** @type {number} */ ms) => `${ms / 1000} s`;

/** Says a line at the speed the assistant has now. The speech daemon starts again as the speed changes, so it is asked until it is back. */
function Sample({ client }) {
  const [busy, setBusy] = React.useState(false);
  const speaker = useStore(choices, (s) => s.speaker);
  const play = async () => {
    setBusy(true);
    try {
      chatAudio.speaker(speaker);
      await chatAudio.arm();
      let sound = null;
      for (let tries = 0; !sound && tries < 12; tries++) {
        try { sound = await client.say(SAMPLE); } catch { await new Promise((again) => setTimeout(again, 500)); }
      }
      if (sound) await chatAudio.playClip(sound);
    } finally {
      setBusy(false);
    }
  };
  return <IconButton icon="play" size="sm" label="Hear it" disabled={busy} onClick={play} />;
}

/** What the person says for a command: kept once it can be one, and until then the word before holds. */
function SpokenWord({ command, others }) {
  const { id, word, does, icon } = command;
  const said = useStore(choices, (s) => s.said);
  const now = wordFor(said, id);
  const [text, setText] = React.useState(now);
  const [problem, setProblem] = React.useState(/** @type {string | null} */ (null));
  React.useEffect(() => { setText(now); setProblem(null); }, [now]);
  const keep = (/** @type {string} */ next) => {
    const own = next.trim();
    const why = own && plain(own) !== plain(word) ? problemOf(id, own, said, others) : null;
    setProblem(why);
    if (why) return;
    const { [id]: _was, ...rest } = said;
    choose({ said: own && plain(own) !== plain(word) ? { ...rest, [id]: own } : rest });
    if (!own || plain(own) === plain(word)) setText(word);
  };
  return (
    <SettingsRow icon={icon} title={does} sub={problem || undefined} tone={problem ? "danger" : undefined}>
      {(said[id] || problem) && <IconButton icon="rotate-ccw" size="sm" label={`${word} again`} onClick={() => { setText(word); keep(word); }} />}
      <Input className="settings__word" size="sm" aria-label={does} value={text} maxLength={40} invalid={!!problem}
        onChange={(e) => setText(e.target.value)} onBlur={() => keep(text)} onKeyDown={(e) => { if (e.key === "Enter") keep(text); }} />
    </SettingsRow>
  );
}

function SpokenWords({ client }) {
  // What else the assistant takes for a command is its session's to say, which the voice page holds.
  const [others, setOthers] = React.useState([]);
  React.useEffect(() => {
    let gone = false;
    Promise.resolve(client.voice?.()).then((session) => { if (!gone && session?.commands) setOthers(session.commands); }, () => {});
    return () => { gone = true; };
  }, [client]);
  return (
    <SettingsSection icon="quote" title="Words you say">
      {COMMANDS.map((c) => <SpokenWord key={c.id} command={c} others={others} />)}
    </SettingsSection>
  );
}

function Speech({ app, told, client }) {
  const pause = useStore(choices, (s) => s.pause);
  const { keepMemory, threads, rate } = told.speech;
  const counts = [...new Set([...THREADS, threads])].sort((a, b) => a - b);
  return (
    <div className="settings__column">
      <SettingsSection icon="ear" title="Listening">
        <SettingsRow icon="timer" title="Wait when I pause">
          <span className="settings__slider"><Slider label="Wait when I pause" min={500} max={5000} step={250} value={pause} format={seconds} showValue onChange={(ms) => choose({ pause: ms })} /></span>
        </SettingsRow>
        <SettingsRow icon="cpu" title="Processor threads" sub="For hearing that I have finished">
          <Select variant="inline" size="sm" aria-label="Processor threads" value={threads} onChange={(e) => app.ask("speechThreads", { number: Number(e.target.value) })}
            options={counts.map((n) => ({ value: n, label: String(n) }))} />
        </SettingsRow>
        {told.models.card && !told.models.card.problem && (
          <SettingsRow icon="memory-stick" title="Keep memory ready" sub="Uses 250 MB of graphics memory, saves 10 ms">
            <Toggle on={keepMemory} label="Keep memory ready" onChange={(on) => app.ask("speechMemory", { on })} />
          </SettingsRow>
        )}
      </SettingsSection>
      <SettingsSection icon="volume-2" title="Speaking">
        <SettingsRow icon="gauge" title="Speed">
          <span className="settings__slider">
            <Slider key={rate} label="Speed" min={70} max={160} step={5} defaultValue={rate} format={(n) => `${n}%`} showValue onChangeEnd={(n) => { if (n !== rate) app.ask("speechRate", { number: n }); }} />
          </span>
          <Sample client={client} />
        </SettingsRow>
      </SettingsSection>
      <SpokenWords client={client} />
      <SpeechModels app={app} models={told.models} />
    </div>
  );
}

function Programs({ app, told }) {
  return (
    <div className="settings__column">
      <SettingsSection icon="shield" title="Never used by the assistant" action={(
        <Menu label="Add a program" placement="bottom-end" trigger={<Button variant="secondary" size="sm" icon="plus">Add a program</Button>}>
          {told.open.map((p) => <MenuItem key={p.program} icon="app-window" onSelect={() => app.ask("addProgram", { program: p.program })}>{p.name}</MenuItem>)}
          {told.open.length > 0 && <MenuSeparator />}
          <MenuItem icon="folder-open" onSelect={() => app.ask("addProgram")}>Browse</MenuItem>
        </Menu>
      )}>
        {told.terminals !== null && (
          <SettingsRow icon="square-terminal" title="Terminals" sub={told.system === "Windows" ? "Command Prompt, PowerShell, Windows Terminal and others" : "Alacritty, Konsole, xterm and others"}>
            <Toggle on={told.terminals} label="Keep the assistant out of terminals" onChange={(on) => app.ask("terminals", { on })} />
          </SettingsRow>
        )}
        {told.programs.map((p) => (
          <SettingsRow key={p.program} icon="app-window" title={p.name} sub={`${p.program}.exe`}>
            <IconButton icon="x" size="sm" label={`Take ${p.name} off the list`} onClick={() => app.ask("removeProgram", { program: p.program })} />
          </SettingsRow>
        ))}
      </SettingsSection>
      {told.notices && <Notifications app={app} notices={told.notices} system={told.system} />}
    </div>
  );
}

const timeOf = (/** @type {string} */ time) => new Date(time).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });

/** A newer version of the app: looked for, got, and taken with a restart. @param {{ app: Store, update: import("./appSettings.js").Update }} props */
function Updates({ app, update }) {
  const { state, version, bytes, got, checked, problem, waits, alone } = update;
  const asks = state === "current" || state === "checking";
  const ends = waits > 0 && `A restart ends ${waits} ${waits === 1 ? "wait" : "waits"}`;
  const sub = {
    current: checked && `Checked at ${timeOf(checked)}`, checking: "Checking", available: size(bytes), getting: <Got got={got} bytes={bytes} />, ready: ends ? `Ready. ${ends}` : "Ready",
  }[state];
  const icon = problem ? "triangle-alert" : state === "current" ? "circle-check" : state === "checking" ? "refresh-cw" : "package";
  return (
    <SettingsSection icon="download" title="Updates">
      <SettingsRow icon={icon} title={!asks ? `Version ${version}` : problem || state === "checking" || !checked ? "Updates" : "Up to date"} tone={problem ? "danger" : undefined}
        sub={problem ? `${problem}${state === "ready" && ends ? `. ${ends}` : ""}` : sub || undefined}>
        {!asks && <Button variant="ghost" size="sm" icon="external-link" onClick={() => app.ask("whatsNew")}>What's new</Button>}
        {asks && <Button variant="secondary" size="sm" icon="refresh-cw" busy={state === "checking"} onClick={() => app.ask("checkUpdate")}>{problem ? "Try again" : "Check for updates"}</Button>}
        {state === "available" && <Button variant="primary" size="sm" icon="download" onClick={() => app.ask("update")}>{problem ? "Try again" : "Update"}</Button>}
        {state === "getting" && <IconButton icon="x" size="sm" label="Stop the update" onClick={() => app.ask("stopUpdate")} />}
        {state === "ready" && <Button variant="primary" size="sm" icon="rotate-cw" onClick={() => app.ask("restartUpdate")}>Restart</Button>}
      </SettingsRow>
      <SettingsRow icon="clock" title="Check by itself">
        <Toggle on={alone} label="Check by itself" onChange={(on) => app.ask("checksUpdates", { on })} />
      </SettingsRow>
    </SettingsSection>
  );
}

function About({ app, told }) {
  return (
    <div className="settings__column">
      {told.update && <Updates app={app} update={told.update} />}
      <SettingsSection icon="info" title="TKS Desktop">
        <SettingsRow icon="package" title="Version" value={told.version} mono />
        <SettingsRow icon="cpu" title="Model" value={told.model} mono />
        <SettingsRow icon="scroll-text" title="Logs"><Button variant="secondary" size="sm" icon="folder-open" onClick={() => app.ask("openLogs")}>Open folder</Button></SettingsRow>
        {/* One Restart at a time: the update's starts all of it again too. */}
        {told.update?.state !== "ready" && (
          <SettingsRow icon="rotate-cw" title="Restart the assistant">
            <Button variant="secondary" size="sm" icon="rotate-cw" busy={told.restarting} onClick={() => app.ask("restart")}>{told.restarting ? "Restarting" : "Restart"}</Button>
          </SettingsRow>
        )}
      </SettingsSection>
    </div>
  );
}

/**
 * The settings of the desktop app, in a window of its own. What is changed holds at once. Until the app has all it needs, the window is its first start.
 * @param {{ app: Store, client: import("@thekrystalship/krystal-chat").AssistantClient }} props
 */
export function Settings({ app, client }) {
  const told = useStore(app, (s) => s.told);
  const theme = useResolvedTheme();
  const [editing, setEditing] = React.useState(/** @type {any} */ (null));
  React.useEffect(() => { app.ask("open"); }, [app]);
  React.useEffect(() => { app.ask("dark", { on: THEME_OPTS.find((o) => o.id === theme)?.mode !== "light" }); }, [app, theme]);
  if (!told) return null;
  if (told.models.first) return <First app={app} models={told.models} />;
  return (
    <Tabs defaultValue={window.location.hash.slice(1) || "general"} className="settings">
      <TabList label="Settings">
        <Tab value="general" icon="sliders-horizontal">General</Tab>
        <Tab value="model" icon="cpu">Model</Tab>
        <Tab value="speech" icon="audio-lines">Speech</Tab>
        <Tab value="theme" icon="palette">Theme</Tab>
        <Tab value="programs" icon="app-window">Programs</Tab>
        <Tab value="files" icon="folder">Files</Tab>
        <Tab value="waiting" icon="hourglass">Waiting</Tab>
        <Tab value="memory" icon="brain">Memory</Tab>
        <Tab value="about" icon="info" count={["available", "ready"].includes(told.update?.state || "") ? 1 : 0} countTone="accent">About</Tab>
      </TabList>
      <TabPanel value="general"><General app={app} told={told} /></TabPanel>
      <TabPanel value="model"><Answers app={app} models={told.models} files={told.files.folders.length > 0} notices={!!told.notices?.programs.some((p) => p.on)} /></TabPanel>
      <TabPanel value="speech"><Speech app={app} told={told} client={client} /></TabPanel>
      <TabPanel value="theme"><ThemePicker /></TabPanel>
      <TabPanel value="programs"><Programs app={app} told={told} /></TabPanel>
      <TabPanel value="files"><Files app={app} files={told.files} models={told.models} /></TabPanel>
      <TabPanel value="waiting"><Waiting app={app} client={client} /></TabPanel>
      <TabPanel value="memory"><AssistantMemory client={client} editing={editing} onEdit={setEditing} /></TabPanel>
      <TabPanel value="about"><About app={app} told={told} /></TabPanel>
    </Tabs>
  );
}
