import React from "react";
import { useStore } from "@thekrystalship/krystal";
import {
  applyMessage, armAudio, chatAudio, chatUid, createSpokenReply, soundOf, usePersonEvents, useHandsFree, useTalkOver, useVoiceSession,
} from "@thekrystalship/krystal-chat";
import { choices, choose, withPause } from "./choices.js";
import { createExchange } from "./exchange.js";
import { Sides } from "./Sides.jsx";
import { phrasesOf } from "./spokenWords.js";
import { createWaits } from "./waits.js";

// How often the loudness of the assistant's voice is told while it plays, and how long after a failure to open the session
// it is tried again, in milliseconds.
const LEVEL_MS = 33;
const RETRY_MS = 2000;

const NO_PARTS = [];
const FAILED = "Sorry, something went wrong with that. Please ask me again.";

// A question is a turn's last word, put to the person with choices a screen would show: here they are read out.
const spokenQuestion = (questions) => (questions || [])
  .map((q) => [q.question, (q.options || []).map((o) => o.label).filter(Boolean).join(", or ")].filter(Boolean).join(" "))
  .join(" ");

// The call that writes the assistant's own list, which is shown as the parts of the job and not as a step of it.
const LIST = "todowrite";

/** What the assistant does now, from a turn as the chat reads it: the call that has not ended. */
const stepOf = (answer, at) => {
  const row = (answer?.tools || []).at(-1);
  return row && row.state === "pending" && row.tool !== LIST ? { label: row.label, at } : null;
};

/** The window a call that begins is for, by its own argument; null for any other message. */
const windowOf = (message) => {
  const update = message.method === "session/update" ? message.params.update : null;
  return update?.sessionUpdate === "tool_call_update" && update.rawInput ? String(update.rawInput.window || "") : null;
};

/**
 * The hands-free voice session of the desktop app, on a conversation of its own: the sites' microphone, talk-over and
 * playback (krystal-chat). What the person sees of it is the app's bubble, which `app` is told of, and the words beside it (`Sides`).
 * @param {{ client: import("@thekrystalship/krystal-chat").AssistantClient, app: ReturnType<typeof import("./appLink.js").appLink> }} props
 */
export function Voice({ client, app }) {
  const [conversationId] = React.useState(chatUid);
  const [exchange] = React.useState(createExchange);
  const [waits] = React.useState(() => createWaits({ client, app, conversationId }));
  const { microphone, speaker, words, pause, think, quiet, said, aloud } = useStore(choices, (s) => s);
  const [saying, setSaying] = React.useState(false);
  const [talking, setTalking] = React.useState(false);
  const [retry, setRetry] = React.useState(0);
  const spoken = React.useRef(/** @type {ReturnType<typeof createSpokenReply> | null} */ (null));
  const answer = React.useRef("");
  const following = React.useRef(/** @type {AbortController | null} */ (null));
  const talk = useTalkOver();
  // Silent, the assistant writes and says nothing; what it has written of the running turn, for the moment that is asked.
  const silent = React.useRef(quiet);
  silent.current = quiet;
  const tells = React.useRef(aloud);
  tells.current = aloud;
  const written = React.useRef("");
  // The press on Mute, for what is written above the session that holds it.
  const muteRef = React.useRef((/** @type {boolean} */ _on) => {});

  const { working, cannot } = useStore(exchange, (s) => s);

  const log = (text) => app.tell({ kind: "log", text });
  // The turn at work is over for the person, whatever it still says of itself.
  const stopped = React.useCallback(() => {
    if (following.current) following.current.abort();
    exchange.stopped();
  }, [exchange]);
  const hush = () => {
    if (spoken.current) spoken.current.stop();
    chatAudio.stop();
    setSaying(false);
  };
  const say = async (text) => {
    if (!text) return;
    if (silent.current) { exchange.writes(text); exchange.wrote(); return; }
    try {
      const sound = await client.say(text, { markdown: true });
      setSaying(true);
      exchange.says(text);
      await chatAudio.playClip(sound);
    } catch (e) {
      log("A line could not be said: " + e.message);
    } finally {
      setSaying(false);
      exchange.said();
    }
  };

  const sayRef = React.useRef(say);
  sayRef.current = say;

  const voice = useVoiceSession({
    client,
    conversationId,
    prepare: async () => conversationId,
    onOutcome: (outcome) => {
      talk.outcome(outcome.became);
      if (outcome.became === "stop") { hush(); stopped(); }
      switch (outcome.became) {
        case "pending": case "unclear": case "answer": case "command": case "quiet": case "speak": exchange.heard(outcome.heard, outcome.became === "pending"); break;
        case "turn": case "question": exchange.heard(outcome.heard, !!outcome.provisional, "anew"); break;
        case "steer": exchange.heard(outcome.heard, !!outcome.provisional, "more"); break;
        case "settled": exchange.settled(); break;
        case "mute": case "close": exchange.unheard(); break;
        case "empty": exchange.hearing(""); break;
      }
      // "Stop listening" closes the microphone, as a click on the bubble does, and a click brings it back.
      if (outcome.became === "close") muteRef.current(true);
      if (outcome.became === "quiet" || outcome.became === "speak") choose({ quiet: outcome.became === "quiet" });
      if (outcome.became === "repeat") { hush(); say(answer.current); }
      if (outcome.say) say(outcome.say);
    },
    onFailed: (e) => { exchange.hearing(""); log("What was said could not be sent: " + e.message); },
    onOnset: () => { talk.onset(); setTalking(true); },
    onSpeechEnd: () => { talk.speechEnd(); setTalking(false); },
  });

  // "Mute" said aloud leaves the microphone open for "unmute" alone; a click closes it. The bubble shows both the same.
  muteRef.current = voice.mute;
  const muted = voice.muted !== null;
  const closed = voice.muted === "press";

  // Each turn of the conversation is followed as it begins, and its answer spoken as it is written. One that nobody started tells of what was
  // waited for, and is only written where the person chose that.
  const follow = async (turnId, waited) => {
    const hushed = () => silent.current || (!!waited && !tells.current);
    if (following.current) following.current.abort();
    const mine = new AbortController();
    following.current = mine;
    if (spoken.current) spoken.current.stop();
    // The voice of this turn: another one when it was taken away and came back in the middle.
    const voiceOf = () => {
      const reply = createSpokenReply({
        onIdle: () => { if (spoken.current === reply) { setSaying(false); exchange.said(); } },
        onSentence: exchange.says,
      });
      return reply;
    };
    spoken.current = null;
    written.current = "";
    exchange.begins(waited);
    let heard = false;
    let at = "";
    // The turn as the chat reads one: its answer, and what it asks beside it.
    let messages = /** @type {any[]} */ ([{ role: "assistant", content: "" }]);
    try {
      await client.follow(turnId, {
        signal: mine.signal,
        onMessage: (message) => {
          const sound = soundOf(message);
          if (sound) {
            heard = true;
            if (hushed()) return;
            spoken.current ??= voiceOf();
            setSaying(true);
            spoken.current.push(sound);
          }
          else {
            messages = applyMessage(messages, message);
            at = windowOf(message) ?? at;
            const answer = messages.findLast((m) => m.role === "assistant");
            const wrote = answer?.content || "";
            exchange.does(stepOf(answer, at), answer?.todos || NO_PARTS, wrote, answer?.thinking);
            if (wrote !== written.current && hushed()) exchange.writes(wrote);
            written.current = wrote;
          }
        },
      });
      if (mine.signal.aborted) return;
      const said = messages.find((m) => m.role === "assistant");
      if (said.error || said.ended === "cutoff") { log("A turn failed: " + said.errorText); exchange.ends(""); app.tell({ kind: "failed" }); return; }
      const question = spokenQuestion(messages.filter((m) => m.role === "question").flatMap((m) => m.questions));
      answer.current = said.content || question;
      exchange.ends(answer.current);
      if (hushed()) exchange.wrote();
      if (!heard && question) say(question);
    } catch (e) {
      if (mine.signal.aborted) return;
      log("A turn could not be followed: " + e.message);
      exchange.ends("");
    }
  };

  // Taken away, the voice ends in the middle of a word, and what is written stands in its place. It comes back with the next sentence.
  React.useEffect(() => {
    if (!quiet) return;
    const reply = spoken.current;
    spoken.current = null;
    if (reply) reply.stop();
    chatAudio.stop();
    setSaying(false);
    const { working: runs, say: saidLast } = exchange.getState();
    if (runs && written.current) exchange.writes(written.current);
    else if (saidLast && answer.current) { exchange.writes(answer.current); exchange.wrote(); }
  }, [exchange, quiet]);

  usePersonEvents({
    client,
    clientKey: "local",
    enabled: true,
    onEvent: (e) => {
      if (voice.handleEvent(e)) return;
      if (waits.handles(e)) return;
      if (e.type === "turn.started" && e.conversationId === conversationId) follow(e.turnId, e.unattended ? e.source?.title || "Something is over" : undefined);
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
      if (gone || (await voice.open({ speak: true, words: phrasesOf(said) })) || gone) return;
      timer = setTimeout(() => setRetry((n) => n + 1), RETRY_MS);
    })();
    return () => { gone = true; clearTimeout(timer); };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `voice.open` is asked once for each time the session is missing
  }, [offered, mine, closed, retry]);

  // A session has the words it was opened with: with others it is closed, and opened again above.
  const opened = React.useRef(said);
  React.useEffect(() => {
    if (opened.current === said) return;
    const same = JSON.stringify(phrasesOf(opened.current)) === JSON.stringify(phrasesOf(said));
    opened.current = said;
    if (!same && mine) voice.close();
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `voice.close` is asked once for each change of the words
  }, [said]);

  // Whether it thinks first belongs to the conversation, which begins without. One the assistant does not know yet is told as well.
  const thinks = React.useRef(false);
  React.useEffect(() => {
    if (!mine || thinks.current === think) return;
    client.setSetting(conversationId, "think", think).then(() => { thinks.current = think; }, (e) => app.tell({ kind: "log", text: "Thinking could not be set: " + e.message }));
  }, [app, client, conversationId, mine, think]);

  const { mic } = voice;
  const session = React.useMemo(() => withPause(mic, pause), [mic, pause]);
  const { state, echoCancelled } = useHandsFree({ client: mine ? client : null, enabled: mine && !closed, playing: saying, session, microphone, onWords: words ? exchange.hearing : undefined });
  React.useEffect(() => { if (muted) exchange.unheard(); }, [exchange, muted]);
  React.useEffect(() => chatAudio.speaker(speaker), [speaker]);

  React.useEffect(() => app.listen((message) => {
    if (message.kind === "hush") { hush(); stopped(); }
    if (message.kind === "busy") exchange.busy(message.words ? { words: message.words, acts: message.acts || [] } : null);
    if (message.kind === "away") waits.away(!!message.on);
    if (message.kind === "gets") waits.gets(message.things || []);
    if (message.kind === "records") exchange.records(!!message.on);
    if (message.kind === "captured") exchange.captured({ name: message.words, still: message.still, detail: message.detail, plays: !!message.on });
    if (message.kind === "cannot") {
      exchange.cannot(message.words ? { words: message.words, acts: message.acts } : null);
      if (message.words) sayRef.current(message.words);
      else if (message.failed) { exchange.ends("", FAILED); sayRef.current(FAILED); }
    }
    if (message.kind === "mute") {
      if (message.muted) setTalking(false);
      muteRef.current(message.muted);
    }
  }), [app, exchange, stopped, waits]);
  React.useEffect(() => { waits.begin(); }, [waits]);

  React.useEffect(() => { app.tell({ kind: "state", state, muted, talking: talking && !muted, working, saying, stuck: !!cannot }); }, [app, state, muted, talking, working, saying, cannot]);
  const detects = !!voice.mic.activity;
  React.useEffect(() => {
    if (state === "listening") app.tell({ kind: "log", text: `Listening: echo cancelled ${echoCancelled}, voice detector ${detects}` });
  }, [app, state, echoCancelled, detects]);

  React.useEffect(() => {
    if (!saying) { app.tell({ kind: "level", level: 0 }); return undefined; }
    const timer = setInterval(() => app.tell({ kind: "level", level: chatAudio.level() }), LEVEL_MS);
    return () => clearInterval(timer);
  }, [app, saying]);

  React.useEffect(() => () => exchange.close(), [exchange]);

  return <Sides exchange={exchange} app={app} waits={waits} muted={muted} hidden={!words} saying={saying} quiet={quiet} onQuiet={() => choose({ quiet: !silent.current })} />;
}
