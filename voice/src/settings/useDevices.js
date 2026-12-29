import React from "react";
import { openMicrophone } from "@thekrystalship/krystal-chat";

const plain = (/** @type {string} */ label) => label.replace(/^\w+ - /, "").replace(/ \([0-9a-f]{4}:[0-9a-f]{4}\)$/i, "");

const asIn = (/** @type {string} */ system) => (system === "Windows" ? "As in Windows" : "As in the system");

const read = async (/** @type {string} */ system) => {
  const all = await navigator.mediaDevices.enumerateDevices();
  const of = (kind) => {
    const these = all.filter((d) => d.kind === kind);
    // The system's own choice stands in the list a second time, under a name that begins with "Default".
    const own = these.find((d) => d.deviceId === "default");
    return [
      { value: "", label: own?.label ? `${asIn(system)} (${plain(own.label)})` : asIn(system) },
      ...these.filter((d) => d.deviceId && d.deviceId !== "default" && d.deviceId !== "communications").map((d) => ({ value: d.deviceId, label: plain(d.label) })),
    ];
  };
  return { microphones: of("audioinput"), speakers: of("audiooutput") };
};

/** The microphones and speakers there are, read again as one comes or goes. `ready` changes once their names may be told. */
export function useDevices(ready, system) {
  const [devices, setDevices] = React.useState(() => ({ microphones: [{ value: "", label: asIn(system) }], speakers: [{ value: "", label: asIn(system) }] }));
  React.useEffect(() => {
    let gone = false;
    const again = () => read(system).then((next) => { if (!gone) setDevices(next); }, () => {});
    again();
    navigator.mediaDevices.addEventListener("devicechange", again);
    return () => { gone = true; navigator.mediaDevices.removeEventListener("devicechange", again); };
  }, [ready, system]);
  return devices;
}

const LOOK_MS = 60;

/** What a microphone hears now, 0..1, while it is asked for: `state` is "opening", "open", "denied" or "missing". */
export function useMicrophoneLevel(microphone) {
  const [state, setState] = React.useState("opening");
  const [level, setLevel] = React.useState(0);
  React.useEffect(() => {
    let gone = false;
    let close = () => {};
    let timer = 0;
    setState("opening");
    openMicrophone(() => {}, (meter) => { timer = window.setInterval(() => setLevel(Math.round(meter() * 20) / 20), LOOK_MS); }, undefined, microphone || undefined).then(
      (end) => { if (gone) end(); else { close = end; setState("open"); } },
      (e) => { if (!gone) setState(e?.name === "NotAllowedError" ? "denied" : "missing"); });
    return () => { gone = true; window.clearInterval(timer); close(); };
  }, [microphone]);
  return { state, level };
}
