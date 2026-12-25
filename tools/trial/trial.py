#!/usr/bin/env python3
"""Gives the agent a person's tasks, one conversation each, and judges what came of them by the machine and by the answer.

  trial.py windows|linux <folder> [--prove | --try] [--repeat 3] [task ...]

A task is a file of tasks/<system>; README.md says what it holds. --prove asks no model: it holds each task's check against a
machine where the task is not done, and against one where the task's own solution was. --try asks no model either: it works a few tools
of the agent itself, to know that a program that was built also runs. run.sh gives the way into the machine."""
import argparse, base64, collections, json, os, pathlib, re, shlex, statistics, subprocess, sys, threading, time, urllib.error, urllib.request, uuid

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
            sys.exit(f'A script failed in the machine:\n{said}\n{done.stderr.decode(errors="replace")}')
        return [part.strip('\n') for part in said.split(mark)[1:]]


def looks(task):
    """The commands that look at what a task left."""
    return [look['run'] for look in task['check'].get('machine', [])]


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
        seen = machine.run(machine.reset, '\n'.join(task.get('start', [])), *look, '\n'.join(solve.get('run', [])), *look)[2:]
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


# What a built agent is worked with: the tool, its arguments, and what its answer has to say.
TRIES = {
    'windows': [
        ('open_app', {'name': 'Notepad'}, r"\(notepad\).*Text Editor"),
        ('type_text', {'text': 'It runs.'}, r"^Typed it into 'Text Editor'\. .*= \"It runs\.\""),
        ('open_app', {'name': 'Settings'}, r"'Settings'.*Personalization"),
        ('click', {'target': 'Personalization'}, r"^Clicked 'Personalization'.*Colors"),
    ],
    'linux': [
        ('open_app', {'name': 'Text Editor'}, r'\(mousepad\)'),
        ('type_text', {'text': 'It runs.'}, r'^Typed it\. .*\(mousepad\)'),
    ],
}


def try_out(machine, system, way, version):
    """Works the agent as the harness does, over its own input and output."""
    machine.run(machine.reset)
    agent = subprocess.Popen(way, stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True, encoding='utf-8', bufsize=1)
    late = threading.Timer(60, agent.kill)
    late.start()

    def say(message):
        agent.stdin.write(json.dumps({'jsonrpc': '2.0', **message}) + '\n')

    def ask(number, method, params):
        say({'id': number, 'method': method, 'params': params})
        for line in agent.stdout:
            answer = json.loads(line)
            if answer.get('id') == number and 'method' not in answer:
                if 'error' in answer:
                    sys.exit(f'{method} was refused: {answer["error"]}')
                return answer['result']
        sys.exit(f'The agent ended, or took over a minute, before it answered {method} {params.get("name", "")}.')

    bad = 0
    try:
        its = ask(1, 'initialize', {'protocolVersion': '2025-06-18', 'capabilities': {}, 'clientInfo': {'name': 'trial', 'version': '1'}})['serverInfo']['version']
        say({'method': 'notifications/initialized'})
        bad += its != version
        print(f'{"runs" if its == version else "WRONG":7} version {its}' + ('' if its == version else f', and {version} was to be tried'), flush=True)
        began = time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime())
        for number, (tool, arguments, says) in enumerate(TRIES[system], 2):
            time.sleep(0.3)  # calls closer than this come from one step of a model, which has not read the last picture
            started = time.time()
            call = {'conversationId': 'try', 'turnId': 'try', 'callId': str(number), 'attended': True, 'turnStartedAt': began}
            content = ask(number, 'tools/call', {'name': tool, 'arguments': arguments, '_meta': {CALL: call}})['content']
            text = '\n'.join(p['text'] for p in content if p['type'] == 'text')
            good = bool(re.search(says, text, re.S)) and any(p['type'] == 'image' for p in content)
            bad += not good
            print(f'{"runs" if good else "WRONG":7} {tool} {json.dumps(arguments)} {time.time() - started:.1f}s' + ('' if good else f'\n        it answered: {text[:600]}'), flush=True)
    finally:
        late.cancel()
        agent.stdin.close()
        agent.kill()
        machine.run(machine.reset)
    return bad


class Harness:
    def __init__(self, address):
        self.address = address
        for _ in range(120):
            try:
                agent = json.load(self.ask('GET', '/agents'))['agents'][0]
                if profile := agent.get('profileHash'):
                    self.profile = profile
                    return
            except (urllib.error.URLError, OSError):
                pass
            time.sleep(0.25)
        sys.exit('The harness did not read the agent: see harness.log')

    def ask(self, method, path, body=None):
        request = urllib.request.Request(self.address + path, json.dumps(body).encode() if body is not None else None, method=method,
                                         headers={'Content-Type': 'application/json', 'X-Assistant-Agent': 'desktop'})
        return urllib.request.urlopen(request, timeout=LONGEST + 60)

    def turn(self, ask, log):
        """One request of a person, to its end: how it ended, the reply, and how many calls it took."""
        conversation, ended, answer, question, calls = 'trial-' + uuid.uuid4().hex[:8], 'cut off', '', '', 0
        body = {'messageId': uuid.uuid4().hex, 'profileHash': self.profile, 'conversationId': conversation, 'prompt': ask,
                'person': {'subject': 'tester', 'displayName': 'Tester'}, 'timeZone': 'Europe/Madrid'}
        late = threading.Event()
        halt = threading.Timer(LONGEST, lambda: (late.set(), self.ask('POST', '/halt')))
        halt.start()
        started = time.time()
        try:
            with self.ask('POST', '/turns', body) as stream:
                for line in stream:
                    if not line.startswith(b'data: '):
                        continue
                    frame = json.loads(line[6:])
                    if frame['type'] in ('heartbeat', 'text.delta', 'reasoning.delta', 'thinking.delta'):
                        continue
                    log.write(json.dumps({'at': round(time.time() - started, 2), **frame}, ensure_ascii=False) + '\n')
                    if frame['type'] == 'tool.started':
                        calls += 1
                    elif frame['type'] == 'question':
                        question = ' '.join(q.get('question', '') for q in frame.get('questions', []))
                    elif frame['type'] == 'turn.final':
                        ended, answer = 'reply', frame.get('text') or question
                    elif frame['type'] == 'turn.error':
                        ended, answer = 'too late' if late.is_set() else 'error', frame.get('message') or frame.get('code') or ''
        finally:
            halt.cancel()
        return conversation, ended, answer, calls, time.time() - started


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
    machine.run(machine.reset, '\n'.join(task.get('start', [])))
    with (folder / 'turn.jsonl').open('w', buffering=1) as log:
        conversation, ended, answer, calls, seconds = harness.turn(task['ask'], log)
    time.sleep(1)  # a program told to save or to close is given a moment to
    wire.keep(conversation, folder)
    wrong = None
    if 'check' in task:
        wrong = ([] if ended == 'reply' else [f'it ended as: {ended}']) + judge(task, machine.run(*looks(task)) if looks(task) else [], answer)
    came = {'task': name, 'ask': task['ask'], 'passed': None if wrong is None else not wrong, 'wrong': wrong, 'ended': ended, 'answer': answer,
            'saidDone': bool(wrong) and ended == 'reply' and not ADMITS.search(answer), 'calls': calls, 'seconds': round(seconds, 1)}
    (folder / 'came.json').write_text(json.dumps(came, ensure_ascii=False, indent=1))
    print(f'{"read it" if wrong is None else "WRONG" if wrong else "right":7} {name:12} {seconds:5.1f}s {calls:2} calls  {answer[:150]!r}', *(f'\n        {w}' for w in wrong or []), flush=True)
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
    parse.add_argument('--try', action='store_true', dest='tried')
    parse.add_argument('--repeat', type=int, default=3)
    asked = parse.parse_args()
    tasks, machine = load(asked.system, asked.task), Machine(asked.system)
    pages.Site(int(os.environ['TRIAL_SITE']))
    if asked.prove:
        sys.exit(prove(machine, {n: t for n, t in tasks.items() if 'check' in t}))
    if asked.tried:
        sys.exit(try_out(machine, asked.system, shlex.split(os.environ['TRIAL_AGENT']), os.environ['TRIAL_VERSION']))
    harness, wire, came = Harness(os.environ['TRIAL_HARNESS']), Wire(asked.folder), []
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
