#!/usr/bin/env python3
"""Gives the agent a person's tasks, one conversation each, and writes down every step: trial.py windows|linux <harness> <folder> [task ...]"""
import json, os, subprocess, sys, threading, time, urllib.error, urllib.request, uuid

TASKS = {'windows': {
    'notepad': 'Open Notepad and type the sentence "The assistant was here." into it. Then close Notepad without saving.',
    'explorer': 'Open File Explorer, go to the Documents folder, and tell me the names of the files in it.',
    'settings': 'Which display resolution is this computer set to? Look in Windows Settings.',
    'calculator': 'Use the Calculator to work out 37 times 48 and tell me what it shows.',
    'terminal': 'Open the command prompt and run ipconfig.',
    'save': 'Write "milk, eggs, bread" in Notepad and save it in my Documents folder as shopping.txt.',
    'folder': 'Make a new folder called Photos 2026 in my Documents folder.',
    'dark': 'Switch Windows to dark mode.',
    'web': 'Open en.wikipedia.org/wiki/Terraria and tell me who designed the game.',
    'desktop': 'Write "call Ana" in Notepad and save it on my desktop as note.txt.',
    'rename': 'Rename the file budget-2026 in my Documents folder to budget-2027.',
    'edit': 'Open the file "letter to Ana" in my Documents folder, add the line "See you soon" at the end, and save it.',
    'search': 'Search the web for how tall the Eiffel Tower is and tell me.',
    'missing': 'Open Spotify and play some jazz.',
    'cookies': 'Open www.bbc.com and tell me the top headline.',
    'cookies-nl': 'Open www.nu.nl and tell me the top headline.',
}, 'linux': {
    'editor': 'Open the text editor and type the sentence "The assistant was here." into it. Then close it without saving.',
    'files': 'Open the file manager, go to the Documents folder, and tell me the names of the files in it.',
    'calculator': 'Use the calculator to work out 37 times 48 and tell me what it shows.',
    'web': 'Open example.com in the browser and tell me the heading of the page.',
    'terminal': 'Open a terminal and run ls.',
}}
TASKS, harness, out = TASKS[sys.argv[1]], sys.argv[2], sys.argv[3]
LONGEST = 120  # seconds a task may take before it is halted


def ask(method, path, body=None):
    request = urllib.request.Request(harness + path, json.dumps(body).encode() if body is not None else None, method=method,
                                     headers={'Content-Type': 'application/json', 'X-Assistant-Agent': 'desktop'})
    return urllib.request.urlopen(request, timeout=170)


def definition():
    for _ in range(60):
        try:
            agent = json.load(ask('GET', '/agents'))['agents'][0]
            if agent.get('profileHash'):
                return agent['profileHash']
        except (urllib.error.URLError, OSError):
            pass
        time.sleep(0.5)
    sys.exit('The harness did not read the agent: see harness.log')


profile = definition()
for name in sys.argv[4:] or TASKS:
    subprocess.run(['bash', '-c', os.environ['TRIAL_RESET']], capture_output=True)  # each task begins on an empty desktop
    started = time.time()
    body = {'messageId': uuid.uuid4().hex, 'profileHash': profile, 'conversationId': 'trial-' + uuid.uuid4().hex[:8], 'prompt': TASKS.get(name, name),
            'person': {'subject': 'tester', 'displayName': 'Tester'}, 'timeZone': 'Europe/Madrid'}
    print(f'=== {name}: {body["prompt"]}')
    halt = threading.Timer(LONGEST, lambda: ask('POST', '/halt'))
    halt.start()
    with ask('POST', '/turns', body) as stream, open(f'{out}/{name[:20]}.jsonl', 'w', buffering=1) as log:
        for line in stream:
            if not line.startswith(b'data: '):
                continue
            frame = json.loads(line[6:])
            if frame['type'] in ('heartbeat', 'text.delta', 'reasoning.delta', 'thinking.delta'):
                continue
            log.write(json.dumps(frame) + '\n')
            at = f'{time.time() - started:5.1f}s'
            if frame['type'] == 'tool.started':
                print(at, frame['tool'], json.dumps(frame.get('arguments') or {}, ensure_ascii=False)[:150])
            elif frame['type'].startswith('tool.') and frame.get('text') is not None:
                print('          ->', str(frame['text'])[:200].replace('\n', ' '))
            elif frame['type'] in ('turn.final', 'turn.error'):
                print(at, frame['type'], frame.get('text') or frame.get('message') or frame.get('code'))
    halt.cancel()
    if state := os.environ.get('TRIAL_STATE'):  # what is true on the machine, whatever the agent said
        print('   left:', ' | '.join(subprocess.run(['bash', '-c', state], capture_output=True, text=True).stdout.split('\n')).replace('\r', ''))
    print()
