import React from "react";
import {
  Button, IconButton, Menu, MenuItem, MenuSeparator, Meter, Select, SettingsRow, SettingsSection, Tab, TabList, TabPanel, Tabs, THEME_OPTS, ThemePicker, Toggle, useResolvedTheme, useStore,
} from "@thekrystalship/krystal";
import { AssistantMemory } from "@thekrystalship/krystal-chat";
import { choices, choose } from "../choices.js";
import { useDevices, useMicrophoneLevel } from "./useDevices.js";
import "./settings.css";

/** @typedef {ReturnType<typeof import("./appSettings.js").createAppSettings>} Store */

function Voice({ app }) {
  const { microphone, speaker } = useStore(choices, (s) => s);
  const { state, level } = useMicrophoneLevel(microphone);
  const { microphones, speakers } = useDevices(state === "open");
  return (
    <SettingsSection icon="mic" title="Voice">
      {state === "denied" ? (
        <SettingsRow icon="mic-off" title="Microphone" tone="danger" sub="Windows blocks it for desktop apps">
          <Button variant="secondary" size="sm" icon="external-link" onClick={() => app.ask("openMicrophone")}>Open Windows settings</Button>
        </SettingsRow>
      ) : (
        <SettingsRow icon="mic" title="Microphone" tone={state === "missing" ? "danger" : undefined}
          sub={state === "missing" ? "None is connected" : <span className="settings__level"><Meter value={level * 100} max={100} label="What the microphone hears" /></span>}>
          <Select variant="inline" size="sm" aria-label="Microphone" value={microphone} options={microphones} onChange={(e) => choose({ microphone: e.target.value })} />
        </SettingsRow>
      )}
      <SettingsRow icon="volume-2" title="Speaker">
        <Select variant="inline" size="sm" aria-label="Speaker" value={speaker} options={speakers} onChange={(e) => choose({ speaker: e.target.value })} />
      </SettingsRow>
    </SettingsSection>
  );
}

function General({ app, told }) {
  const words = useStore(choices, (s) => s.words);
  return (
    <div className="settings__column">
      <Voice app={app} />
      <SettingsSection icon="monitor" title="On the screen">
        <SettingsRow icon="monitor" title="Monitor">
          <Select variant="inline" size="sm" aria-label="Monitor" value={told.monitor} onChange={(e) => app.ask("monitor", { number: Number(e.target.value) })}
            options={told.monitors.map((m) => ({ value: m.number, label: `${m.number}, ${m.width} x ${m.height}` }))} />
        </SettingsRow>
        <SettingsRow icon="captions" title="Words beside the bubble">
          <Toggle on={words} label="Words beside the bubble" onChange={(on) => choose({ words: on })} />
        </SettingsRow>
      </SettingsSection>
      <SettingsSection icon="power" title="Start">
        <SettingsRow icon="power" title="Start with Windows">
          <Toggle on={told.startsWithWindows} label="Start with Windows" onChange={(on) => app.ask("startWithWindows", { on })} />
        </SettingsRow>
      </SettingsSection>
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
          <SettingsRow icon="square-terminal" title="Terminals" sub="Command Prompt, PowerShell, Windows Terminal and others">
            <Toggle on={told.terminals} label="Keep the assistant out of terminals" onChange={(on) => app.ask("terminals", { on })} />
          </SettingsRow>
        )}
        {told.programs.map((p) => (
          <SettingsRow key={p.program} icon="app-window" title={p.name} sub={`${p.program}.exe`}>
            <IconButton icon="x" size="sm" label={`Take ${p.name} off the list`} onClick={() => app.ask("removeProgram", { program: p.program })} />
          </SettingsRow>
        ))}
      </SettingsSection>
    </div>
  );
}

function About({ app, told }) {
  return (
    <div className="settings__column">
      <SettingsSection icon="info" title="TKS Assistant">
        <SettingsRow icon="package" title="Version" value={told.version} mono />
        <SettingsRow icon="cpu" title="Model" value={told.model} mono />
        <SettingsRow icon="scroll-text" title="Logs"><Button variant="secondary" size="sm" icon="folder-open" onClick={() => app.ask("openLogs")}>Open folder</Button></SettingsRow>
        <SettingsRow icon="rotate-cw" title="Restart the assistant">
          <Button variant="secondary" size="sm" icon="rotate-cw" busy={told.restarting} onClick={() => app.ask("restart")}>{told.restarting ? "Restarting" : "Restart"}</Button>
        </SettingsRow>
      </SettingsSection>
    </div>
  );
}

/**
 * The settings of the desktop app, in a window of its own. What is changed holds at once.
 * @param {{ app: Store, client: import("@thekrystalship/krystal-chat").AssistantClient }} props
 */
export function Settings({ app, client }) {
  const told = useStore(app, (s) => s.told);
  const theme = useResolvedTheme();
  const [editing, setEditing] = React.useState(/** @type {any} */ (null));
  React.useEffect(() => { app.ask("open"); }, [app]);
  React.useEffect(() => { app.ask("dark", { on: THEME_OPTS.find((o) => o.id === theme)?.mode !== "light" }); }, [app, theme]);
  if (!told) return null;
  return (
    <Tabs defaultValue="general" className="settings">
      <TabList label="Settings">
        <Tab value="general" icon="sliders-horizontal">General</Tab>
        <Tab value="theme" icon="palette">Theme</Tab>
        <Tab value="programs" icon="app-window">Programs</Tab>
        <Tab value="memory" icon="brain">Memory</Tab>
        <Tab value="about" icon="info">About</Tab>
      </TabList>
      <TabPanel value="general"><General app={app} told={told} /></TabPanel>
      <TabPanel value="theme"><ThemePicker /></TabPanel>
      <TabPanel value="programs"><Programs app={app} told={told} /></TabPanel>
      <TabPanel value="memory"><AssistantMemory client={client} editing={editing} onEdit={setEditing} /></TabPanel>
      <TabPanel value="about"><About app={app} told={told} /></TabPanel>
    </Tabs>
  );
}
