// What the pages find of the app in a web view of WebKit's: the messages as Edge's view has them, and the microphone.
//
// WebKit says that it takes the echo out of a microphone, and does not. The app's own ear (`ear.conf`) does, and stands among the microphones under a name of
// its own, which is the one that is opened. Where it does not run the page is told that the echo stays, and does not listen while the assistant speaks.
(() => {
  const EAR = "TKS Assistant";
  const heard = new Set();
  window.chrome = { ...window.chrome, webview: {
    postMessage: (message) => window.webkit.messageHandlers.app.postMessage(JSON.stringify(message)),
    addEventListener: (_kind, listener) => heard.add(listener),
    removeEventListener: (_kind, listener) => heard.delete(listener),
  } };
  Object.defineProperty(window, "tksTell", { value: (data) => { for (const listener of [...heard]) listener({ data }); } });

  const devices = navigator.mediaDevices;
  if (!devices) return;
  const list = devices.enumerateDevices.bind(devices), open = devices.getUserMedia.bind(devices);
  const ear = async () => (await list()).find((d) => d.kind === "audioinput" && d.label === EAR);
  const plain = (deviceId) => ({ audio: { channelCount: 1, echoCancellation: false, noiseSuppression: false, autoGainControl: false, ...(deviceId ? { deviceId: { exact: deviceId } } : {}) } });
  devices.getUserMedia = async (asked) => {
    if (!asked || !asked.audio) return open(asked);
    let stream = null;
    // The names of the microphones are told once one was opened.
    let own = await ear();
    if (!own) {
      stream = await open(plain());
      own = await ear();
    }
    if (own && (!stream || stream.getAudioTracks()[0].label !== EAR)) {
      if (stream) for (const track of stream.getTracks()) track.stop();
      stream = await open(plain(own.deviceId));
    }
    for (const track of stream.getAudioTracks()) {
      const settings = track.getSettings.bind(track);
      track.getSettings = () => ({ ...settings(), echoCancellation: track.label === EAR });
    }
    return stream;
  };
  // Which microphone it hears with is the system's choice, so that one alone is told, by its name where there is no other.
  devices.enumerateDevices = async () => {
    const all = await list();
    const real = all.filter((d) => d.kind === "audioinput" && d.label !== EAR);
    return [...all.filter((d) => d.kind !== "audioinput"), ...(real.length ? [{ kind: "audioinput", deviceId: "default", groupId: "", label: real.length === 1 ? real[0].label : "" }] : [])];
  };
})();
