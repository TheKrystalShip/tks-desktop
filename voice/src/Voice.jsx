import React from "react";
import {
  applyMessage, armAudio, chatAudio, chatUid, createSpokenReply, soundOf, useConversationStream, useHandsFree, useTalkOver, useVoiceSession,
} from "@thekrystalship/krystal-chat";

// How often the loudness of the assistant's voice is told while it plays, and how long after a failure to open the session
// it is tried again, in milliseconds.
const LEVEL_MS = 33;
const RETRY_MS = 2000;

const FAILED = "Sorry, something went wrong with that. Please ask me again.";

// A question is a turn's last word, put to the person with choices a screen would show: here they are read out.
const spokenQuestion = (questions) => (questions || [])
  .map((q) => [q.question, (q.options || []).map((o) => o.label).filter(Boolean).join(", or ")].filter(Boolean).join(" "))
  .join(" ");

/**
 * The hands-free voice session of the desktop app, on a conversation of its own: the sites' microphone, talk-over and
 * playback (krystal-chat), with nothing drawn. What the person sees of it is the app's bubble, which `app` is told of.
 * @param {{ client: import("@thekrystalship/krystal-chat").AssistantClient, app: ReturnType<typeof import("./appLink.js").appLink> }} props
 */
export function Voice({ client, app }) {
  const [conversationId] = React.useState(chatUid);
  const [saying, setSaying] = React.useState(false);
  const [talking, setTalking] = React.useState(false);
  const [retry, setRetry] = React.useState(0);
  const spoken = React.useRef(/** @type {ReturnType<typeof createSpokenReply> | null} */ (null));
  const answer = React.useRef("");
  const following = React.useRef(/** @type {AbortController | null} */ (null));
  const talk = useTalkOver();
  // The press on Mute, for what is written above the session that holds it.
  const muteRef = React.useRef((/** @type {boolean} */ _on) => {});

  const log = (text) => app.tell({ kind: "log", text });
  const hush = () => {
    if (spoken.current) spoken.current.stop();
    chatAudio.stop();
    setSaying(false);
  };
  const say = async (text) => {
    if (!text) return;
    try {
      const sound = await client.say(text, { markdown: true });
      setSaying(true);
      await chatAudio.playClip(sound);
    } catch (e) {
      log("A line could not be said: " + e.message);
    } finally {
      setSaying(false);
    }
  };

  const voice = useVoiceSession({
    client,
    conversationId,
    prepare: async () => conversationId,
    onOutcome: (outcome) => {
      talk.outcome(outcome.became);
      if (outcome.became === "stop") hush();
      // "Stop listening" closes the microphone, as a click on the bubble does, and a click brings it back.
      if (outcome.became === "close") muteRef.current(true);
      if (outcome.became === "repeat") { hush(); say(answer.current); }
      if (outcome.say) say(outcome.say);
    },
    onFailed: (e) => log("What was said could not be sent: " + e.message),
    onOnset: () => { talk.onset(); setTalking(true); },
    onSpeechEnd: () => { talk.speechEnd(); setTalking(false); },
  });

  // "Mute" said aloud leaves the microphone open for "unmute" alone; a click closes it. The bubble shows both the same.
  muteRef.current = voice.mute;
  const muted = voice.muted !== null;
  const closed = voice.muted === "press";

  // Each turn of the conversation is followed as it begins, and its answer spoken as it is written.
  const follow = async (turnId) => {
    if (following.current) following.current.abort();
    const mine = new AbortController();
    following.current = mine;
    if (spoken.current) spoken.current.stop();
    const reply = createSpokenReply({ onIdle: () => { if (spoken.current === reply) setSaying(false); } });
    spoken.current = reply;
    let heard = false;
    // The turn as the chat reads one: its answer, and what it asks beside it.
    let messages = /** @type {any[]} */ ([{ role: "assistant", content: "" }]);
    try {
      await client.follow(turnId, {
        signal: mine.signal,
        onMessage: (message) => {
          const sound = soundOf(message);
          if (sound) { heard = true; setSaying(true); reply.push(sound); }
          else messages = applyMessage(messages, message);
        },
      });
      const said = messages.find((m) => m.role === "assistant");
      if (said.error || said.ended === "cutoff") { log("A turn failed: " + said.errorText); say(FAILED); return; }
      const question = spokenQuestion(messages.filter((m) => m.role === "question").flatMap((m) => m.questions));
      answer.current = said.content || question;
      if (!heard && question) say(question);
    } catch (e) {
      if (!mine.signal.aborted) log("A turn could not be followed: " + e.message);
    }
  };

  useConversationStream({
    client,
    clientKey: "local",
    enabled: true,
    onEvent: (e) => {
      if (voice.handleEvent(e)) return;
      if (e.type === "turn.started" && e.conversationId === conversationId) follow(e.turnId);
    },
    // The assistant may have started again meanwhile, and then the session is gone.
    onResync: voice.refresh,
  });

  // The session stands from the start and for as long as the app does: one that ended (the assistant started again) is
  // opened again, unless the microphone is closed. It stays as muted as it was.
  const { offered, mine } = voice;
  React.useEffect(() => {
    if (!offered || mine || closed) return undefined;
    let gone = false;
    let timer = 0;
    (async () => {
      await armAudio();
      if (gone || (await voice.open({ speak: true })) || gone) return;
      timer = setTimeout(() => setRetry((n) => n + 1), RETRY_MS);
    })();
    return () => { gone = true; clearTimeout(timer); };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `voice.open` is asked once for each time the session is missing
  }, [offered, mine, closed, retry]);

  const { state, echoCancelled } = useHandsFree({ client: mine ? client : null, enabled: mine && !closed, playing: saying, session: voice.mic });

  React.useEffect(() => app.listen((message) => {
    if (message.kind === "hush") hush();
    if (message.kind === "mute") {
      if (message.muted) setTalking(false);
      muteRef.current(message.muted);
    }
  }), [app]);

  React.useEffect(() => { app.tell({ kind: "state", state, muted, talking: talking && !muted }); }, [app, state, muted, talking]);
  const detects = !!voice.mic.activity;
  React.useEffect(() => {
    if (state === "listening") app.tell({ kind: "log", text: `Listening: echo cancelled ${echoCancelled}, voice detector ${detects}` });
  }, [app, state, echoCancelled, detects]);

  React.useEffect(() => {
    if (!saying) { app.tell({ kind: "level", level: 0 }); return undefined; }
    const timer = setInterval(() => app.tell({ kind: "level", level: chatAudio.level() }), LEVEL_MS);
    return () => clearInterval(timer);
  }, [app, saying]);

  return null;
}
