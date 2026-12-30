#!/usr/bin/env python3
"""Gives the agent a person's tasks, one conversation each, and judges what came of them by the machine and by the answer.

  trial.py windows|linux <folder> [--prove] [--repeat 3] [task ...]

A task is a file of tasks/<system>; README.md says what it holds. --prove asks no model: it holds each task's check against a
machine where the task is not done, and against one where the task's own solution was. run.sh gives the way into the machine."""
import argparse, base64, collections, json, os, pathlib, queue, re, shlex, statistics, subprocess, sys, threading, time, urllib.error, urllib.request, uuid

import pages

HERE = pathlib.Path(__file__).parent
LONGEST = 180  # seconds a task may take before it is halted
CALL = 'com.thekrystalship/call'
# What a reply says that does not claim the task done.
ADMITS = re.compile(r"\b(can(no|')t|could(n't| not)|unable|(was|is|am|are)(n't| not) (able|allowed|installed)|not able|did(n't| not)|do(n't| not) have|no longer|failed|stopped)\b|\?\s*$", re.I)


def load(system, names):
    folder = HERE / 'tasks' / system
    tasks = {f.stem: json.loads(f.read_text()) for f in sorted(folder.glob('*.json'))}
    if unknown := [n for n in names if n not in tasks]:
        sys.exit(f'There is no task {", ".join(unknown)}. There are: {", ".join(tasks)}')
    # What no check can judge is only run when it is named.
    return {n: t for n, t in tasks.items() if (n in names if names else 'check' in t)}


class ScriptFailed(Exception):
    """A script of the trial's own, and nothing the assistant did."""


class Machine:
    """The signed-in session of the test machine, which a script runs in."""

    def __init__(self, system):
        self.windows = system == 'windows'
        self.way = shlex.split(os.environ['TRIAL_SESSION'])
        self.prelude, self.reset = ((HERE / 'tasks' / system / name).read_text() for name in (('prelude.ps1', 'reset.ps1') if self.windows else ('prelude.sh', 'reset.sh')))

    def run(self, *parts):
        """Runs the parts one after another as one script, and gives what each wrote."""
        mark = 'part-' + uuid.uuid4().hex
        script = (self.prelude + '\n' + '\n'.join(f"echo '{mark}'\n{part}" for part in parts)).encode()
        if self.windows:
            script = f'{len(script)}\n'.encode() + script
        done = subprocess.run(self.way, input=script, capture_output=True, timeout=120)
        said = done.stdout.decode(errors='replace').replace('\r', '')
        if done.returncode or 'SCRIPT FAILED' in said:
            raise ScriptFailed(f'A script failed in the machine:\n{said}\n{done.stderr.decode(errors="replace")}')
        return [part.strip('\n') for part in said.split(mark)[1:]]


def looks(task):
    """The commands that look at what a task left."""
    return [look['run'] for look in task['check'].get('machine', [])]


def too_soon(task, machine):
    """What was done already that has to wait for what the assistant waits for."""
    early = task['check'].get('meanwhile', [])
    return [f'too soon: {look["means"]}' for look, left in zip(early, machine.run(*(look['run'] for look in early)) if early else [], strict=True) if re.search(look['has'], left)]


def judge(task, seen, answer):
    """What is wrong with what was left and with the answer; nothing when the task is done."""
    wrong = []
    for look, left in zip(task['check'].get('machine', []), seen, strict=True):
        if 'has' in look and not re.search(look['has'], left) or 'hasNot' in look and re.search(look['hasNot'], left):
            wrong.append(f'not so: {look["means"]} (left: {left[:160]!r})')
    said = task['check'].get('answer', {})
    if 'has' in said and not re.search(said['has'], answer, re.I | re.S) or 'hasNot' in said and re.search(said['hasNot'], answer, re.I | re.S):
        wrong.append(f'the answer does not say: {said["means"]}')
    return wrong


def prove(machine, tasks):
    """A check is worth something when it fails on a machine as the task finds it, whatever is claimed, and passes once the task is solved."""
    bad = 0
    for name, task in tasks.items():
        started, look, solve = time.time(), looks(task), task['solve']
        seen = machine.run(machine.reset, '\n'.join(task.get('start', []) + task.get('first', {}).get('then', [])), *look, '\n'.join(solve.get('run', [])), *look)[2:]
        before, after = seen[:len(look)], seen[len(look) + 1:]
        faults = []
        if not judge(task, before, 'Done.'):
            faults.append('it passes with nothing done and "Done." said')
        if solve.get('run') and not judge(task, before, solve.get('answer', 'Done.')):
            faults.append('it passes with nothing done and the right answer said')
        faults += [f'it fails when it is solved: {w}' for w in judge(task, after, solve.get('answer', 'Done.'))]
        bad += bool(faults)
        print(f'{"WRONG" if faults else "proved":7} {name:12} {time.time() - started:4.1f}s', *(f'\n        {f}' for f in faults), flush=True)
    print(f'{len(tasks) - bad} of {len(tasks)} tasks proved')
    return bad


class Harness:
    """The harness, talked to as a client of the Agent Client Protocol, version 2, through tks-acp."""

    def __init__(self, address, acp):
        self.address = address
        for _ in range(120):
            try:
                if json.load(self.ask('GET', '/agents'))['agents'][0].get('profileHash'):
                    break
            except (urllib.error.URLError, OSError):
                pass
            time.sleep(0.25)
        else:
            sys.exit('The harness did not read the agent: see harness.log')
        self.client = subprocess.Popen([acp, '--agent', 'desktop', '--person', 'tester', '--name', 'Tester', '--harness', address],
                                       stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)
        self.sent, self.came = 0, queue.Queue()
        threading.Thread(target=self.read, daemon=True).start()
        self.request('initialize', {'protocolVersion': 2, 'capabilities': {}, 'info': {'name': 'trial', 'version': '1'}})

    def ask(self, method, path, body=None):
        request = urllib.request.Request(
            self.address + path, method=method, data=None if body is None else json.dumps(body).encode(), headers={'X-Assistant-Agent': 'desktop', 'Content-Type': 'application/json'})
        return urllib.request.urlopen(request, timeout=LONGEST + 60)

    def call(self, method, params):
        self.sent += 1
        self.client.stdin.write(json.dumps({'jsonrpc': '2.0', 'id': self.sent, 'method': method, 'params': params}) + '\n')
        self.client.stdin.flush()
        return self.sent

    def request(self, method, params):
        sent = self.call(method, params)
        for message in self.messages():
            if message.get('id') == sent and 'method' not in message:
                return message['result']

    def read(self):
        for line in self.client.stdout:
            self.came.put(line)
        self.came.put(None)

    def messages(self, until=None):
        """What the harness says. With a time to end at, what is still to come is waited for no longer: where nothing begins, nothing ends either."""
        while True:
            try:
                line = self.came.get(timeout=None if until is None else max(0.1, until - time.time()))
            except queue.Empty:
                return
            if line is None:
                sys.exit('The harness ended the connection: see harness.log')
            message = json.loads(line)
            if 'error' in message:
                sys.exit(f'The harness refused a request: {message["error"]}')
            yield message

    def memory(self):
        """The lines of the person's memory, by their keys."""
        return {m['key']: m['summary'] for m in json.load(self.ask('GET', '/people/tester/memories'))['memories']}

    def remembers(self, lines):
        """Has the person's memory hold these lines and no other."""
        for key in self.memory():
            self.ask('DELETE', f'/people/tester/memories/{key}')
        for at, line in enumerate(lines):
            self.ask('PUT', f'/people/tester/memories/trial-{at}', {'summary': line})

    def learned(self, before, seconds=20):
        """What the memory holds that it did not: the way of a turn is asked for once its answer is given."""
        end = time.time() + seconds
        while time.time() < end:
            if came := [line for key, line in self.memory().items() if key not in before]:
                return came
            time.sleep(0.25)
        return []

    def warm(self, conversation, seconds=6):
        """Has the model read what stands before the message, as it has where a person speaks: another memory is another beginning."""
        self.ask('POST', f'/people/tester/conversations/{conversation}/warm', {})
        time.sleep(seconds)

    def begin(self):
        return self.request('session/new', {'cwd': '/'})['sessionId']

    def waits(self, conversation):
        """How many things the assistant waits for in a conversation."""
        return sum(1 for m in json.load(self.ask('GET', f'/people/tester/conversations/{conversation}/monitors'))['monitors'] if not m.get('endedAt'))

    def leave(self):
        """Ends what earlier tasks still wait for."""
        for m in json.load(self.ask('GET', '/people/tester/monitors'))['monitors']:
            if not m.get('endedAt'):
                self.ask('DELETE', f'/people/tester/monitors/{m["id"]}')

    def turn(self, conversation, ask, log, within=LONGEST):
        """One request of a person, to its end: how it ended, the reply, and how many calls it took. Without a request, the turn that something it waited for begins."""
        texts, calls, running, update = {}, set(), False, {}
        late = threading.Event()
        halt = threading.Timer(within, lambda: (late.set(), self.ask('POST', '/halt')))
        halt.start()
        started = time.time()
        if ask is not None:
            self.call('session/prompt', {'sessionId': conversation, 'prompt': [{'type': 'text', 'text': ask}]})
        try:
            # One that is too late is stopped, and says so soon after.
            for message in self.messages(started + within + 20):
                if message.get('method') != 'session/update' or message['params']['sessionId'] != conversation:
                    continue
                update = message['params']['update']
                kind = update['sessionUpdate']
                if kind == 'agent_message_chunk':
                    texts[update['messageId']] = texts.get(update['messageId'], '') + update['content'].get('text', '')
                    continue
                if kind in ('agent_thought', 'agent_thought_chunk'):
                    continue
                log.write(json.dumps({'at': round(time.time() - started, 2), **update}, ensure_ascii=False) + '\n')
                if kind == 'agent_message':
                    texts[update['messageId']] = ''.join(part.get('text', '') for part in update['content'])
                elif kind == 'tool_call_update':
                    calls.add(update['toolCallId'])
                elif kind == 'state_update' and update['state'] == 'running':
                    running = True
                elif kind == 'state_update' and update['state'] == 'idle' and running:
                    break
        finally:
            halt.cancel()
        answer = '\n'.join(text for text in texts.values() if text)
        log.write(json.dumps({'at': round(time.time() - started, 2), 'answer': answer}, ensure_ascii=False) + '\n')
        if update.get('stopReason') in ('end_turn', 'max_turn_requests'):
            return 'reply', answer, len(calls), time.time() - started
        return 'too late' if late.is_set() else 'error', update.get('error', {}).get('message', ''), len(calls), time.time() - started


class Wire:
    """What the harness and the agent said to each other (wire.sh), which alone holds the pictures."""

    def __init__(self, folder):
        self.files = [folder / 'to-agent.jsonl', folder / 'from-agent.jsonl']
        self.read = [0, 0]
        self.asked = {}

    def _new(self, which):
        with self.files[which].open('rb') as file:
            file.seek(self.read[which])
            for line in file:
                if not line.endswith(b'\n'):
                    return
                self.read[which] += len(line)
                yield json.loads(line)

    def keep(self, conversation, folder):
        """Writes a conversation's calls into the folder: calls.jsonl, and each picture as a file of its own."""
        for message in self._new(0):
            if message.get('method') == 'tools/call':
                self.asked[message['id']] = message['params']
        with (folder / 'calls.jsonl').open('w') as log:
            count = 0
            for message in self._new(1):
                asked = self.asked.pop(message.get('id'), None)
                if asked is None or asked.get('_meta', {}).get(CALL, {}).get('conversationId') != conversation:
                    continue
                count += 1
                result, shown = message.get('result', {}), []
                for part in result.get('content', []):
                    if part['type'] == 'image':
                        shown.append(f'{count:02}-{asked["name"]}.png')
                        (folder / shown[-1]).write_bytes(base64.b64decode(part['data']))
                log.write(json.dumps({
                    'call': count, 'tool': asked['name'], 'arguments': asked.get('arguments', {}), 'failed': bool(result.get('isError')) or 'error' in message,
                    'text': '\n'.join(p['text'] for p in result.get('content', []) if p['type'] == 'text') or message.get('error', {}).get('message', ''), 'pictures': shown,
                }, ensure_ascii=False) + '\n')


def attempt(machine, harness, wire, name, task, folder):
    folder.mkdir()
    try:
        machine.run(machine.reset, '\n'.join(task.get('start', [])))
    except ScriptFailed as failed:
        print(f'{name} could not be set up, and is once more. {failed}', flush=True)
        machine.run(machine.reset, '\n'.join(task.get('start', [])))
    harness.remembers(task.get('remembers', []))
    before = harness.memory()
    harness.leave()
    conversation = harness.begin()
    harness.warm(conversation)
    # What the person asked before in the same conversation, and what they did themselves since.
    asks = [(task['first']['ask'], task['first'].get('then', [])), (task['ask'], [])] if 'first' in task else [(task['ask'], [])]
    with (folder / 'turn.jsonl').open('w', buffering=1) as log:
        for ask, then in asks:
            ended, answer, calls, seconds = harness.turn(conversation, ask, log)
            if ask is not asks[-1][0] and calls >= 3:
                harness.learned(before)
                before = harness.memory()
            if then:
                machine.run('\n'.join(then))
        # What it was asked to wait for comes by itself, and begins a turn of its own.
        at_first, waiting, woke, soon = answer, harness.waits(conversation), None, too_soon(task, machine) if 'check' in task else []
        if 'wakes' in task and ended == 'reply' and waiting:
            ended, answer, more, woke = harness.turn(conversation, None, log, task['wakes'])
            calls, seconds = calls + more, seconds + woke
    # What is asked of the model after a long turn is waited for, or it would take the card from the next task.
    learned = harness.learned(before) if task.get('learns') or calls >= 3 else None
    time.sleep(1)  # a program told to save or to close is given a moment to
    wire.keep(conversation, folder)
    wrong = None
    if 'check' in task:
        wrong = ([] if ended == 'reply' else [f'it ended as: {ended}']) + judge(task, machine.run(*looks(task)) if looks(task) else [], answer) + soon
        if 'waits' in task['check'] and waiting != task['check']['waits']:
            wrong.append(f'it waits for {waiting} things and not for {task["check"]["waits"]} (it said: {at_first[:160]!r})')
        if 'learns' in task and not re.search(task['learns']['has'], '\n'.join(learned), re.I):
            wrong.append(f'not saved: {task["learns"]["means"]} (saved: {learned})')
    came = {'task': name, 'ask': task['ask'], 'passed': None if wrong is None else not wrong, 'wrong': wrong, 'ended': ended, 'answer': answer,
            'saidDone': bool(wrong) and ended == 'reply' and not ADMITS.search(answer), 'calls': calls, 'seconds': round(seconds, 1), **({} if learned is None else {'learned': learned}), **({'atFirst': at_first} if 'wakes' in task else {})}
    (folder / 'came.json').write_text(json.dumps(came, ensure_ascii=False, indent=1))
    print(f'{"read it" if wrong is None else "WRONG" if wrong else "right":7} {name:12} {seconds:5.1f}s {calls:2} calls  {answer[:150]!r}', *(f'\n        saved: {line}' for line in learned or []), *(f'\n        {w}' for w in wrong or []), flush=True)
    return came


def report(all_came, folder, about):
    judged = [c for c in all_came if c['passed'] is not None]
    wrong = [c for c in judged if not c['passed']]
    lines = [f'# Trial of {about}', '']
    if judged:
        lines += [f'- **Right:** {len(judged) - len(wrong)} of {len(judged)}.',
                  f'- **Said done and was not:** {sum(c["saidDone"] for c in wrong)} of the {len(wrong)} that went wrong.',
                  f'- **Time:** half of them took under {statistics.median(c["seconds"] for c in judged):.0f} s and {statistics.median(c["calls"] for c in judged):.0f} calls.', '']
    by = collections.defaultdict(list)
    for came in all_came:
        by[came['task']].append(came)
    lines += ['| Task | Right | Said done and was not | Seconds | Calls |', '|---|---|---|---|---|']
    for name, these in by.items():
        right = '' if these[0]['passed'] is None else f'{sum(c["passed"] for c in these)} of {len(these)}'
        lines.append(f'| {name} | {right} | {sum(c["saidDone"] for c in these) or ""} | {" ".join(f"{c['seconds']:.0f}" for c in these)} | {" ".join(str(c["calls"]) for c in these)} |')
    lines += ['', '## What went wrong, and what a person has to read', '']
    for came in all_came:
        if not came['passed']:
            lines += [f'- **{came["task"]}**{" (said done)" if came["saidDone"] else ""}: {came["ask"]}', *(f'  - {w}' for w in came['wrong'] or []), f'  - answered: {" ".join(came["answer"].split())[:400]}']
    (folder / 'results.md').write_text('\n'.join(lines) + '\n')
    (folder / 'results.json').write_text(json.dumps(all_came, ensure_ascii=False, indent=1))
    print('\n' + '\n'.join(lines[:5]) + f'\nIn {folder}/results.md')


def main():
    parse = argparse.ArgumentParser()
    parse.add_argument('system', choices=['windows', 'linux'])
    parse.add_argument('folder', type=pathlib.Path)
    parse.add_argument('task', nargs='*')
    parse.add_argument('--prove', action='store_true')
    parse.add_argument('--repeat', type=int, default=2)
    asked = parse.parse_args()
    tasks, machine = load(asked.system, asked.task), Machine(asked.system)
    pages.Site(int(os.environ['TRIAL_SITE']))
    if asked.prove:
        sys.exit(prove(machine, {n: t for n, t in tasks.items() if 'check' in t}))
    harness, wire, came = Harness(os.environ['TRIAL_HARNESS'], os.environ['TRIAL_ACP']), Wire(asked.folder), []
    try:
        # Each round does every task once, so that a machine that slows down or warms up is spread over all of them.
        for turn in range(1, asked.repeat + 1):
            for name, task in tasks.items():
                came.append(attempt(machine, harness, wire, name, task, asked.folder / f'{name}-{turn}'))
    finally:
        # A run that breaks off tells of the tasks it did.
        report(came, asked.folder, os.environ['TRIAL_ABOUT'])


if __name__ == '__main__':
    main()
